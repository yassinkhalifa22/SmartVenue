using Microsoft.EntityFrameworkCore;
using SmartVenue.Business.DTOs.Reviews;
using SmartVenue.Business.Entities.Reviews;
using SmartVenue.Business.Enums;
using SmartVenue.Business.Interfaces;
using SmartVenue.Business.Interfaces.Reviews;
using SmartVenue.Business.Interfaces.Venues;
using System;
using System.Collections.Generic;
using System.Text;

namespace SmartVenue.Business.Services.Reviews
{
    public class ReviewService : IReviewService
    {
        // TODO: read ReviewEditWindowDays from PlatformSetting (Member 5).
        private const int EditWindowDays = 7;

        private readonly IAppDbContext _context;
        private readonly ICurrentUserService _currentUser;
        private readonly IVenueManagementService _venueManagementService;

        public ReviewService(
            IAppDbContext context,
            ICurrentUserService currentUser),
            IVenueManagementService venueManagementService)
        {
            _context = context;
            _currentUser = currentUser;
            _venueManagementService = venueManagementService;
        }

        public async Task<ReviewDto> CreateReviewAsync(CreateReviewDto dto)
        {
            var userId = RequireUserId();
            ValidateReview(dto.Rating, dto.Comment);

            var venueExists = await _context.Venues
                .AnyAsync(v => v.Id == dto.VenueId);

            if (!venueExists)
                throw new Exception("Venue not found.");

            var venuePolicy = await _venueManagementService.GetVenuePolicyAsync(dto.VenueId);

            if (venuePolicy == null || !venuePolicy.AllowReviews)
                throw new Exception("Reviews are disabled for this venue.");

            // TODO(Member 3): replace with IVisitService.HasCompletedVisitAsync
            // once it is merged. Reading Visits directly keeps the build green.
            if (!await IsCompletedVisitOfCustomerAsync(
                    userId, dto.VenueId, dto.VisitId))
                throw new Exception(
                    "You can only review a venue after a completed visit.");

            var alreadyReviewed = await _context.Reviews.AnyAsync(r =>
                r.CustomerId == userId &&
                r.VenueId == dto.VenueId &&
                r.Status != ReviewStatus.Removed);

            if (alreadyReviewed)
                throw new Exception("You have already reviewed this venue.");

            var visitUsed = await _context.Reviews
                .AnyAsync(r => r.VisitId == dto.VisitId);

            if (visitUsed)
                throw new Exception("This visit has already been reviewed.");

            var review = new Review
            {
                VenueId = dto.VenueId,
                CustomerId = userId,
                VisitId = dto.VisitId,
                Rating = dto.Rating,
                Comment = dto.Comment?.Trim(),
                Status = ReviewStatus.Published
            };

            await _context.Reviews.AddAsync(review);
            await _context.SaveChangesAsync();
            await _venueManagementService.UpdateVenueRatingAsync(dto.VenueId);
            return await MapAsync(review);
        }

        public async Task<ReviewDto> UpdateReviewAsync(UpdateReviewDto dto)
        {
            var userId = RequireUserId();
            ValidateReview(dto.Rating, dto.Comment);

            var review = await _context.Reviews
                .FirstOrDefaultAsync(r => r.Id == dto.ReviewId);

            if (review == null)
                throw new Exception("Review not found.");

            if (review.CustomerId != userId)
                throw new UnauthorizedAccessException(
                    "You can only edit your own review.");

            if (review.Status != ReviewStatus.Published)
                throw new Exception("This review can no longer be edited.");

            if (DateTime.UtcNow > review.CreatedAt.AddDays(EditWindowDays))
                throw new Exception("The edit window for this review has ended.");

            review.Rating = dto.Rating;
            review.Comment = dto.Comment?.Trim();
            review.UpdatedAt = DateTime.UtcNow;

            await _context.SaveChangesAsync();
            await _venueManagementService.UpdateVenueRatingAsync(review.VenueId);
            return await MapAsync(review);
        }

        public async Task<List<ReviewDto>> GetVenueReviewsAsync(int venueId)
        {
            var rows = await (
                from r in _context.Reviews.AsNoTracking()
                join u in _context.ApplicationUsers.AsNoTracking()
                    on r.CustomerId equals u.Id
                where r.VenueId == venueId &&
                      r.Status == ReviewStatus.Published
                orderby r.CreatedAt descending
                select new { Review = r, u.FullName })
                .ToListAsync();

            return rows.Select(x => MapReview(x.Review, x.FullName)).ToList();
        }

        public async Task<ReviewReportDto> ReportReviewAsync(ReviewReportDto dto)
        {
            var userId = RequireUserId();

            if (string.IsNullOrWhiteSpace(dto.Reason))
                throw new Exception("Reason is required.");

            var review = await _context.Reviews
                .AsNoTracking()
                .FirstOrDefaultAsync(r => r.Id == dto.ReviewId);

            if (review == null || review.Status != ReviewStatus.Published)
                throw new Exception("Review not found.");

            if (review.CustomerId == userId)
                throw new Exception("You cannot report your own review.");

            var alreadyReported = await _context.ReviewReports.AnyAsync(r =>
                r.ReviewId == dto.ReviewId && r.ReporterId == userId);

            if (alreadyReported)
                throw new Exception("You have already reported this review.");

            var report = new ReviewReport
            {
                ReviewId = dto.ReviewId,
                ReporterId = userId,
                Reason = dto.Reason.Trim(),
                Details = dto.Details?.Trim(),
                Status = ReportStatus.Open
            };

            await _context.ReviewReports.AddAsync(report);
            await _context.SaveChangesAsync();

            return new ReviewReportDto
            {
                Id = report.Id,
                ReviewId = report.ReviewId,
                ReporterId = report.ReporterId,
                Reason = report.Reason,
                Details = report.Details,
                Status = report.Status.ToString(),
                CreatedAt = report.CreatedAt
            };
        }

        // Hidden and removed reviews are not part of the average.
        public async Task<ReviewRatingSummaryDto> GetVenueRatingSummaryAsync(
            int venueId)
        {
            var ratings = await _context.Reviews
                .AsNoTracking()
                .Where(r => r.VenueId == venueId &&
                            r.Status == ReviewStatus.Published)
                .Select(r => r.Rating)
                .ToListAsync();

            return new ReviewRatingSummaryDto
            {
                VenueId = venueId,
                ReviewCount = ratings.Count,
                AverageRating = ratings.Count == 0
                    ? 0
                    : Math.Round(ratings.Average(x => (double)x), 1),
                StarCounts = Enumerable.Range(1, 5)
                    .ToDictionary(s => s, s => ratings.Count(x => x == s))
            };
        }

        // ---------------- helpers ----------------

        private int RequireUserId()
        {
            var userId = _currentUser.UserId;
            if (userId == null)
                throw new UnauthorizedAccessException("You must be logged in.");
            return userId.Value;
        }

        private static void ValidateReview(int rating, string? comment)
        {
            if (rating < 1 || rating > 5)
                throw new Exception("Rating must be between 1 and 5.");

            if (comment != null && comment.Length > 1000)
                throw new Exception("Comment is too long (max 1000 characters).");
        }

        private async Task<bool> IsCompletedVisitOfCustomerAsync(
            int customerId, int venueId, int visitId)
        {
            return await _context.Visits
                .AsNoTracking()
                .AnyAsync(v =>
                    v.Id == visitId &&
                    v.VenueId == venueId &&
                    v.Status == VisitStatus.Completed &&
                    v.Booking != null &&
                    v.Booking.CustomerId == customerId);
        }

        private async Task<ReviewDto> MapAsync(Review review)
        {
            var name = await _context.ApplicationUsers
                .AsNoTracking()
                .Where(u => u.Id == review.CustomerId)
                .Select(u => u.FullName)
                .FirstOrDefaultAsync() ?? string.Empty;

            return MapReview(review, name);
        }

        private static ReviewDto MapReview(Review r, string customerName)
        {
            return new ReviewDto
            {
                Id = r.Id,
                VenueId = r.VenueId,
                CustomerId = r.CustomerId,
                CustomerName = customerName,
                Rating = r.Rating,
                Comment = r.Comment,
                Status = r.Status.ToString(),
                CreatedAt = r.CreatedAt,
                UpdatedAt = r.UpdatedAt
            };
        }
    }
}
