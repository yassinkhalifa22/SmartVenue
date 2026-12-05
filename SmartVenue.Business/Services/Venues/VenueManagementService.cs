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
                .Include(v => v.Images)
                .Include(v => v.Offerings)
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
                PrimaryImageUrl = primaryImg,
                Rating = 4.8,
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
                }).ToList()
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
                TotalCapacity = venue.TotalCapacity,
                Status = venue.Status,
                IsContracted = venue.IsContracted,
                PrimaryImageUrl = primaryImageUrl,
                CreatedAt = venue.CreatedAt
            };
        }
    }
}
