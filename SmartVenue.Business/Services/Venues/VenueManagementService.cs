using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using SmartVenue.Business.DTOs.Venue;
using SmartVenue.Business.Entities.Venues;
using SmartVenue.Business.Enums;
using SmartVenue.Business.Interfaces;
using SmartVenue.Business.Interfaces.Venues;

namespace SmartVenue.Business.Services.Venues
{
    public class VenueManagementService : IVenueManagementService
    {
        private readonly IAppDbContext _context;
        private readonly ICurrentUserService _currentUser;

        public VenueManagementService(IAppDbContext context, ICurrentUserService currentUser)
        {
            _context = context;
            _currentUser = currentUser;
        }

        public async Task<VenueDto> CreateVenueAsync(CreateVenueDto dto)
        {
            var ownerId = dto.OwnerId > 0
                ? dto.OwnerId
                : (_currentUser.UserId ?? throw new UnauthorizedAccessException("User must be authenticated to create a venue."));

            var venue = new Venue
            {
                OwnerId = ownerId,
                Name = dto.Name.Trim(),
                Description = dto.Description?.Trim(),
                VenueType = dto.VenueType,
                Address = dto.Address.Trim(),
                City = dto.City.Trim(),
                TotalCapacity = dto.TotalCapacity,
                Status = VenueStatus.Draft,
                IsContracted = true,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = _currentUser.UserId
            };

            await _context.Venues.AddAsync(venue);
            await _context.SaveChangesAsync();

            // Create default policy for new venue
            var policy = new VenuePolicy
            {
                VenueId = venue.Id,
                CancellationCutoffMinutes = 60,
                MaxPartySize = 10,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = _currentUser.UserId
            };
            await _context.VenuePolicies.AddAsync(policy);
            await _context.SaveChangesAsync();

            return MapToDto(venue);
        }

        public async Task<VenueDto?> UpdateVenueAsync(int venueId, UpdateVenueDto dto)
        {
            var venue = await _context.Venues
                .FirstOrDefaultAsync(v => v.Id == venueId);

            if (venue == null)
                return null;

            venue.Name = dto.Name.Trim();
            venue.Description = dto.Description?.Trim();
            venue.VenueType = dto.VenueType;
            venue.Address = dto.Address.Trim();
            venue.City = dto.City.Trim();
            venue.TotalCapacity = dto.TotalCapacity;
            venue.Status = dto.Status;
            venue.IsContracted = dto.IsContracted;
            venue.UpdatedAt = DateTime.UtcNow;
            venue.UpdatedBy = _currentUser.UserId;

            await _context.SaveChangesAsync();
            return MapToDto(venue);
        }

        public async Task<bool> DeleteVenueAsync(int venueId)
        {
            var venue = await _context.Venues
                .FirstOrDefaultAsync(v => v.Id == venueId);

            if (venue == null)
                return false;

            _context.Venues.Remove(venue);
            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<VenueDetailsDto?> GetVenueByIdAsync(int venueId)
        {
            var venue = await _context.Venues
                .Include(v => v.Policy)
                .Include(v => v.Partnership)
                .Include(v => v.Images)
                .Include(v => v.Offerings)
                .Include(v => v.OperatingHours)
                .Include(v => v.ExternalBookingLinks.Where(l => l.IsActive))
                .Include(v => v.Sessions)
                    .ThenInclude(s => s.VenueOffering)
                .Include(v => v.Sessions)
                    .ThenInclude(s => s.TicketTypes)
                .FirstOrDefaultAsync(v => v.Id == venueId);

            if (venue == null)
                return null;

            var insideNow = await _context.OccupancyRecords
                .Where(o => o.VenueId == venueId)
                .OrderByDescending(o => o.RecordedAt)
                .ThenByDescending(o => o.Id)
                .Select(o => (int?)o.OccupancyCount)
                .FirstOrDefaultAsync() ?? 0;

            var primaryImg = venue.Images.FirstOrDefault(i => i.IsPrimary)?.Url
                ?? venue.Images.FirstOrDefault()?.Url
                ?? "https://images.unsplash.com/photo-1571902943202-507ec2618e8f?auto=format&fit=crop&w=900&q=80";

            return new VenueDetailsDto
            {
                Id = venue.Id,
                OwnerId = venue.OwnerId,
                Name = venue.Name,
                Description = venue.Description,
                VenueType = venue.VenueType,
                Address = venue.Address,
                City = venue.City,
                TotalCapacity = venue.TotalCapacity,
                Status = venue.Status,
                IsContracted = venue.IsContracted,
                PartnershipStatus = venue.Partnership?.Status,
                ContactPhone = venue.ContactPhone,
                WebsiteUrl = venue.WebsiteUrl,
                PrimaryImageUrl = primaryImg,
                Rating = venue.ReviewCount > 0 ? (double)venue.AverageRating : 4.8,
                AverageRating = venue.AverageRating,
                ReviewCount = venue.ReviewCount,
                InsideNow = insideNow,
                Policy = venue.Policy == null ? null : new VenuePolicyDto
                {
                    VenueId = venue.Policy.VenueId,
                    CancellationCutoffMinutes = venue.Policy.CancellationCutoffMinutes,
                    MaxPartySize = venue.Policy.MaxPartySize,
                    RequiresPayment = venue.Policy.RequiresPayment
                },
                Images = venue.Images.OrderBy(i => i.SortOrder).Select(i => new VenueImageDto
                {
                    Id = i.Id,
                    VenueId = i.VenueId,
                    Url = i.Url,
                    IsPrimary = i.IsPrimary,
                    SortOrder = i.SortOrder
                }).ToList(),
                Offerings = venue.Offerings.Select(o => new VenueOfferingDto
                {
                    Id = o.Id,
                    VenueId = o.VenueId,
                    Name = o.Name,
                    Description = o.Description,
                    BasePrice = o.BasePrice,
                    IsActive = o.IsActive
                }).ToList(),
                Sessions = venue.Sessions.Select(s => new VenueSessionDto
                {
                    Id = s.Id,
                    VenueId = s.VenueId,
                    VenueOfferingId = s.VenueOfferingId,
                    OfferingName = s.VenueOffering?.Name ?? string.Empty,
                    Name = s.Name,
                    StartTime = s.StartTime,
                    EndTime = s.EndTime,
                    DaysOfWeek = s.DaysOfWeek,
                    DefaultCapacity = s.DefaultCapacity,
                    IsActive = s.IsActive,
                    TicketTypes = s.TicketTypes.Select(t => new SessionTicketTypeDto
                    {
                        Id = t.Id,
                        VenueSessionId = t.VenueSessionId,
                        Name = t.Name,
                        Price = t.Price,
                        IsActive = t.IsActive
                    }).ToList()
                }).ToList(),
                OperatingHours = venue.OperatingHours
                    .OrderBy(h => h.DayOfWeek)
                    .Select(MapOperatingHourDto)
                    .ToList(),
                ExternalBookingLinks = venue.ExternalBookingLinks
                    .OrderByDescending(l => l.IsVerified)
                    .ThenBy(l => l.Id)
                    .Select(MapExternalLinkDto)
                    .ToList()
            };
        }

        public async Task<VenueImageDto> AddVenueImageAsync(int venueId, VenueImageDto dto)
        {
            var venueExists = await _context.Venues.AnyAsync(v => v.Id == venueId);
            if (!venueExists)
                throw new InvalidOperationException($"Venue with ID {venueId} does not exist.");

            if (dto.IsPrimary)
            {
                var existingImages = await _context.VenueImages
                    .Where(i => i.VenueId == venueId && i.IsPrimary)
                    .ToListAsync();

                foreach (var img in existingImages)
                {
                    img.IsPrimary = false;
                }
            }

            var image = new VenueImage
            {
                VenueId = venueId,
                Url = dto.Url.Trim(),
                IsPrimary = dto.IsPrimary,
                SortOrder = dto.SortOrder,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = _currentUser.UserId
            };

            await _context.VenueImages.AddAsync(image);
            await _context.SaveChangesAsync();

            dto.Id = image.Id;
            dto.VenueId = image.VenueId;
            return dto;
        }

        public async Task<bool> RemoveVenueImageAsync(int imageId)
        {
            var image = await _context.VenueImages
                .FirstOrDefaultAsync(i => i.Id == imageId);

            if (image == null)
                return false;

            _context.VenueImages.Remove(image);
            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<VenuePolicyDto?> GetVenuePolicyAsync(int venueId)
        {
            var policy = await _context.VenuePolicies
                .FirstOrDefaultAsync(p => p.VenueId == venueId);

            if (policy == null)
                return null;

            return new VenuePolicyDto
            {
                VenueId = policy.VenueId,
                CancellationCutoffMinutes = policy.CancellationCutoffMinutes,
                MaxPartySize = policy.MaxPartySize,
                RequiresPayment = policy.RequiresPayment
            };
        }

        public async Task<VenuePolicyDto> UpdateVenuePolicyAsync(int venueId, VenuePolicyDto dto)
        {
            var policy = await _context.VenuePolicies
                .FirstOrDefaultAsync(p => p.VenueId == venueId);

            if (policy == null)
            {
                policy = new VenuePolicy
                {
                    VenueId = venueId,
                    CancellationCutoffMinutes = dto.CancellationCutoffMinutes,
                    MaxPartySize = dto.MaxPartySize,
                    RequiresPayment = dto.RequiresPayment,
                    CreatedAt = DateTime.UtcNow,
                    CreatedBy = _currentUser.UserId
                };
                await _context.VenuePolicies.AddAsync(policy);
            }
            else
            {
                policy.CancellationCutoffMinutes = dto.CancellationCutoffMinutes;
                policy.MaxPartySize = dto.MaxPartySize;
                policy.RequiresPayment = dto.RequiresPayment;
                policy.HoldMinutes = dto.HoldMinutes;
                policy.WaitingListOfferMinutes = dto.WaitingListOfferMinutes;
                policy.AllowReviews = dto.AllowReviews;
                policy.ShowPublicOccupancy = dto.ShowPublicOccupancy;
                policy.UpdatedAt = DateTime.UtcNow;
                policy.UpdatedBy = _currentUser.UserId;
                policy.RequiresPayment = dto.RequiresPayment;
            }

            await _context.SaveChangesAsync();

            return new VenuePolicyDto
            {
                VenueId = policy.VenueId,
                CancellationCutoffMinutes = policy.CancellationCutoffMinutes,
                MaxPartySize = policy.MaxPartySize,
                RequiresPayment = policy.RequiresPayment
            };
        }

        public async Task<List<VenueDto>> GetVenuesByOwnerAsync(int ownerId)
        {
            var venues = await _context.Venues
                .AsNoTracking()
                .Include(v => v.Images)
                .Where(v => v.OwnerId == ownerId)
                .OrderBy(v => v.Id)
                .ToListAsync();

            return venues.Select(v => MapToDto(
                v,
                v.Images.FirstOrDefault(i => i.IsPrimary)?.Url ?? v.Images.FirstOrDefault()?.Url
            )).ToList();
        }

        public async Task<bool> PublishVenueAsync(int venueId, int ownerId)
        {
            var venue = await _context.Venues
                .FirstOrDefaultAsync(v => v.Id == venueId && v.OwnerId == ownerId);

            if (venue == null)
                return false;

            venue.Status = VenueStatus.Published;
            venue.UpdatedAt = DateTime.UtcNow;
            venue.UpdatedBy = _currentUser.UserId;

            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<VenueDashboardStatsDto> GetVenueDashboardStatsAsync(int venueId)
        {
            var todayStart = DateTime.UtcNow.Date;
            var tomorrowStart = todayStart.AddDays(1);

            var insideNow = await _context.OccupancyRecords
                .AsNoTracking()
                .Where(o => o.VenueId == venueId)
                .OrderByDescending(o => o.RecordedAt)
                .ThenByDescending(o => o.Id)
                .Select(o => (int?)o.OccupancyCount)
                .FirstOrDefaultAsync() ?? 0;

            var visitorsToday = await _context.Visits
                .AsNoTracking()
                .Where(v => v.VenueId == venueId && v.CheckInAt >= todayStart && v.CheckInAt < tomorrowStart)
                .SumAsync(v => (int?)v.PartySize) ?? 0;

            var bookingsTodayQuery = _context.Bookings
                .AsNoTracking()
                .Where(b =>
                    b.VenueId == venueId &&
                    b.Status == BookingStatus.Confirmed &&
                    b.CreatedAt >= todayStart &&
                    b.CreatedAt < tomorrowStart);

            var bookingsToday = await bookingsTodayQuery.CountAsync();
            var revenueToday = await bookingsTodayQuery.SumAsync(b => (decimal?)b.TotalAmount) ?? 0m;

            return new VenueDashboardStatsDto
            {
                InsideNow = insideNow,
                VisitorsToday = visitorsToday,
                BookingsToday = bookingsToday,
                RevenueToday = revenueToday
            };
        }

        public async Task<bool> UpdateVenueRatingAsync(int venueId)
        {
            var venue = await _context.Venues
                .FirstOrDefaultAsync(v => v.Id == venueId);

            if (venue == null)
                return false;

            var stats = await _context.Reviews
                .AsNoTracking()
                .Where(r => r.VenueId == venueId && r.Status == ReviewStatus.Published)
                .GroupBy(r => r.VenueId)
                .Select(g => new
                {
                    Count = g.Count(),
                    Avg = g.Average(r => (double)r.Rating)
                })
                .FirstOrDefaultAsync();

            venue.ReviewCount = stats?.Count ?? 0;
            venue.AverageRating = stats == null ? 0m : Math.Round((decimal)stats.Avg, 2);
            venue.UpdatedAt = DateTime.UtcNow;
            venue.UpdatedBy = _currentUser.UserId;

            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<VenueOperatingHourDto> AddOperatingHourAsync(int venueId, VenueOperatingHourDto dto)
        {
            if (!dto.IsClosed && dto.CloseTime <= dto.OpenTime)
                throw new ArgumentException("Close time must be later than open time.");

            var venueExists = await _context.Venues.AnyAsync(v => v.Id == venueId);
            if (!venueExists)
                throw new InvalidOperationException($"Venue with ID {venueId} does not exist.");

            var existing = await _context.VenueOperatingHours
                .FirstOrDefaultAsync(h => h.VenueId == venueId && h.DayOfWeek == dto.DayOfWeek);

            if (existing != null)
            {
                existing.OpenTime = dto.OpenTime;
                existing.CloseTime = dto.CloseTime;
                existing.IsClosed = dto.IsClosed;
                existing.UpdatedAt = DateTime.UtcNow;
                existing.UpdatedBy = _currentUser.UserId;
                await _context.SaveChangesAsync();
                return MapOperatingHourDto(existing);
            }

            var entity = new VenueOperatingHour
            {
                VenueId = venueId,
                DayOfWeek = dto.DayOfWeek,
                OpenTime = dto.OpenTime,
                CloseTime = dto.CloseTime,
                IsClosed = dto.IsClosed,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = _currentUser.UserId
            };

            await _context.VenueOperatingHours.AddAsync(entity);
            await _context.SaveChangesAsync();
            return MapOperatingHourDto(entity);
        }

        public async Task<VenueOperatingHourDto?> UpdateOperatingHourAsync(int operatingHourId, VenueOperatingHourDto dto)
        {
            if (!dto.IsClosed && dto.CloseTime <= dto.OpenTime)
                throw new ArgumentException("Close time must be later than open time.");

            var existing = await _context.VenueOperatingHours
                .FirstOrDefaultAsync(h => h.Id == operatingHourId);

            if (existing == null)
                return null;

            existing.DayOfWeek = dto.DayOfWeek;
            existing.OpenTime = dto.OpenTime;
            existing.CloseTime = dto.CloseTime;
            existing.IsClosed = dto.IsClosed;
            existing.UpdatedAt = DateTime.UtcNow;
            existing.UpdatedBy = _currentUser.UserId;

            await _context.SaveChangesAsync();
            return MapOperatingHourDto(existing);
        }

        public async Task<List<VenueOperatingHourDto>> GetOperatingHoursAsync(int venueId)
        {
            return await _context.VenueOperatingHours
                .AsNoTracking()
                .Where(h => h.VenueId == venueId)
                .OrderBy(h => h.DayOfWeek)
                .Select(h => new VenueOperatingHourDto
                {
                    Id = h.Id,
                    VenueId = h.VenueId,
                    DayOfWeek = h.DayOfWeek,
                    OpenTime = h.OpenTime,
                    CloseTime = h.CloseTime,
                    IsClosed = h.IsClosed
                })
                .ToListAsync();
        }

        public async Task<ExternalBookingLinkDto> AddExternalBookingLinkAsync(int venueId, ExternalBookingLinkDto dto)
        {
            var venueExists = await _context.Venues.AnyAsync(v => v.Id == venueId);
            if (!venueExists)
                throw new InvalidOperationException($"Venue with ID {venueId} does not exist.");

            var link = new VenueExternalBookingLink
            {
                VenueId = venueId,
                Url = dto.Url.Trim(),
                Label = dto.Label?.Trim(),
                IsVerified = dto.IsVerified,
                VerifiedByUserId = dto.IsVerified ? _currentUser.UserId : null,
                VerifiedAt = dto.IsVerified ? DateTime.UtcNow : null,
                IsActive = dto.IsActive,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = _currentUser.UserId
            };

            await _context.VenueExternalBookingLinks.AddAsync(link);
            await _context.SaveChangesAsync();
            return MapExternalLinkDto(link);
        }

        public async Task<ExternalBookingLinkDto?> UpdateExternalBookingLinkAsync(int linkId, ExternalBookingLinkDto dto)
        {
            var link = await _context.VenueExternalBookingLinks
                .FirstOrDefaultAsync(l => l.Id == linkId);

            if (link == null)
                return null;

            link.Url = dto.Url.Trim();
            link.Label = dto.Label?.Trim();
            link.IsActive = dto.IsActive;
            link.UpdatedAt = DateTime.UtcNow;
            link.UpdatedBy = _currentUser.UserId;

            await _context.SaveChangesAsync();
            return MapExternalLinkDto(link);
        }

        public async Task<bool> VerifyExternalBookingLinkAsync(int linkId, bool isVerified)
        {
            var link = await _context.VenueExternalBookingLinks
                .FirstOrDefaultAsync(l => l.Id == linkId);

            if (link == null)
                return false;

            link.IsVerified = isVerified;
            link.VerifiedByUserId = isVerified ? _currentUser.UserId : null;
            link.VerifiedAt = isVerified ? DateTime.UtcNow : null;
            link.UpdatedAt = DateTime.UtcNow;
            link.UpdatedBy = _currentUser.UserId;

            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<VenuePartnershipDto?> GetVenuePartnershipAsync(int venueId)
        {
            var partnership = await _context.VenuePartnerships
                .AsNoTracking()
                .FirstOrDefaultAsync(p => p.VenueId == venueId);

            return partnership == null ? null : MapPartnershipDto(partnership);
        }

        public async Task<VenuePartnershipDto> SaveVenuePartnershipAsync(int venueId, VenuePartnershipDto dto)
        {
            var venue = await _context.Venues
                .FirstOrDefaultAsync(v => v.Id == venueId);

            if (venue == null)
                throw new InvalidOperationException($"Venue with ID {venueId} does not exist.");

            var partnership = await _context.VenuePartnerships
                .FirstOrDefaultAsync(p => p.VenueId == venueId);

            if (partnership == null)
            {
                partnership = new VenuePartnership
                {
                    VenueId = venueId,
                    Status = dto.Status,
                    CommissionPercent = dto.CommissionPercent,
                    ServiceFee = dto.ServiceFee,
                    AgreementStartDate = dto.AgreementStartDate,
                    AgreementEndDate = dto.AgreementEndDate,
                    Notes = dto.Notes?.Trim(),
                    ManagedByUserId = _currentUser.UserId,
                    CreatedAt = DateTime.UtcNow,
                    CreatedBy = _currentUser.UserId
                };
                await _context.VenuePartnerships.AddAsync(partnership);
            }
            else
            {
                partnership.Status = dto.Status;
                partnership.CommissionPercent = dto.CommissionPercent;
                partnership.ServiceFee = dto.ServiceFee;
                partnership.AgreementStartDate = dto.AgreementStartDate;
                partnership.AgreementEndDate = dto.AgreementEndDate;
                partnership.Notes = dto.Notes?.Trim();
                partnership.ManagedByUserId = _currentUser.UserId;
                partnership.UpdatedAt = DateTime.UtcNow;
                partnership.UpdatedBy = _currentUser.UserId;
            }

            venue.IsContracted = dto.Status == PartnershipStatus.Active;
            venue.UpdatedAt = DateTime.UtcNow;
            venue.UpdatedBy = _currentUser.UserId;

            await _context.SaveChangesAsync();
            return MapPartnershipDto(partnership);
        }

        private static VenueDto MapToDto(Venue venue, string? primaryImageUrl = null)
        {
            return new VenueDto
            {
                Id = venue.Id,
                OwnerId = venue.OwnerId,
                Name = venue.Name,
                Description = venue.Description,
                VenueType = venue.VenueType,
                Address = venue.Address,
                City = venue.City,
                ContactPhone = venue.ContactPhone,
                WebsiteUrl = venue.WebsiteUrl,
                TotalCapacity = venue.TotalCapacity,
                Status = venue.Status,
                IsContracted = venue.IsContracted,
                PartnershipStatus = venue.Partnership?.Status,
                AverageRating = venue.AverageRating,
                ReviewCount = venue.ReviewCount,
                PrimaryImageUrl = primaryImageUrl,
                CreatedAt = venue.CreatedAt
            };
        }

        private static VenuePolicyDto MapPolicyDto(VenuePolicy policy) => new()
        {
            VenueId = policy.VenueId,
            CancellationCutoffMinutes = policy.CancellationCutoffMinutes,
            MaxPartySize = policy.MaxPartySize,
            RequiresPayment = policy.RequiresPayment,
            HoldMinutes = policy.HoldMinutes,
            WaitingListOfferMinutes = policy.WaitingListOfferMinutes,
            AllowReviews = policy.AllowReviews,
            ShowPublicOccupancy = policy.ShowPublicOccupancy
        };

        private static VenueOperatingHourDto MapOperatingHourDto(VenueOperatingHour hour) => new()
        {
            Id = hour.Id,
            VenueId = hour.VenueId,
            DayOfWeek = hour.DayOfWeek,
            OpenTime = hour.OpenTime,
            CloseTime = hour.CloseTime,
            IsClosed = hour.IsClosed
        };

        private static ExternalBookingLinkDto MapExternalLinkDto(VenueExternalBookingLink link) => new()
        {
            Id = link.Id,
            VenueId = link.VenueId,
            Url = link.Url,
            Label = link.Label,
            IsVerified = link.IsVerified,
            VerifiedByUserId = link.VerifiedByUserId,
            VerifiedAt = link.VerifiedAt,
            IsActive = link.IsActive
        };

        private static VenuePartnershipDto MapPartnershipDto(VenuePartnership partnership) => new()
        {
            Id = partnership.Id,
            VenueId = partnership.VenueId,
            Status = partnership.Status,
            CommissionPercent = partnership.CommissionPercent,
            ServiceFee = partnership.ServiceFee,
            AgreementStartDate = partnership.AgreementStartDate,
            AgreementEndDate = partnership.AgreementEndDate,
            Notes = partnership.Notes,
            ManagedByUserId = partnership.ManagedByUserId
        };
    }
}
