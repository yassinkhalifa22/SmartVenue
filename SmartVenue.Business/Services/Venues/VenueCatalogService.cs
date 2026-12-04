using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using SmartVenue.Business.DTOs.Venue;
using SmartVenue.Business.Entities.Venues;
using SmartVenue.Business.Interfaces;
using SmartVenue.Business.Interfaces.Venues;

namespace SmartVenue.Business.Services.Venues
{
    public class VenueCatalogService : IVenueCatalogService
    {
        private readonly IAppDbContext _context;
        private readonly ICurrentUserService _currentUser;

        public VenueCatalogService(IAppDbContext context, ICurrentUserService currentUser)
        {
            _context = context;
            _currentUser = currentUser;
        }

        public async Task<VenueOfferingDto> AddVenueOfferingAsync(CreateVenueOfferingDto dto)
        {
            var venueExists = await _context.Venues.AnyAsync(v => v.Id == dto.VenueId);
            if (!venueExists)
                throw new InvalidOperationException($"Venue with ID {dto.VenueId} does not exist.");

            var offering = new VenueOffering
            {
                VenueId = dto.VenueId,
                Name = dto.Name.Trim(),
                Description = dto.Description?.Trim(),
                BasePrice = dto.BasePrice,
                IsActive = dto.IsActive,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = _currentUser.UserId
            };

            await _context.VenueOfferings.AddAsync(offering);
            await _context.SaveChangesAsync();

            return MapToDto(offering);
        }

        public async Task<VenueOfferingDto?> UpdateVenueOfferingAsync(int offeringId, UpdateVenueOfferingDto dto)
        {
            var offering = await _context.VenueOfferings
                .FirstOrDefaultAsync(o => o.Id == offeringId);

            if (offering == null)
                return null;

            offering.Name = dto.Name.Trim();
            offering.Description = dto.Description?.Trim();
            offering.BasePrice = dto.BasePrice;
            offering.IsActive = dto.IsActive;
            offering.UpdatedAt = DateTime.UtcNow;
            offering.UpdatedBy = _currentUser.UserId;

            await _context.SaveChangesAsync();
            return MapToDto(offering);
        }

        public async Task<bool> DeleteVenueOfferingAsync(int offeringId)
        {
            var offering = await _context.VenueOfferings
                .FirstOrDefaultAsync(o => o.Id == offeringId);

            if (offering == null)
                return false;

            _context.VenueOfferings.Remove(offering);
            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<List<VenueOfferingDto>> GetVenueOfferingsAsync(int venueId)
        {
            return await _context.VenueOfferings
                .Where(o => o.VenueId == venueId)
                .OrderBy(o => o.Name)
                .Select(o => new VenueOfferingDto
                {
                    Id = o.Id,
                    VenueId = o.VenueId,
                    Name = o.Name,
                    Description = o.Description,
                    BasePrice = o.BasePrice,
                    IsActive = o.IsActive
                })
                .ToListAsync();
        }

        public async Task<bool> UpdateVenueRatingAsync(int venueId, decimal averageRating, int reviewCount)
        {
            var venue = await _context.Venues
                .FirstOrDefaultAsync(v => v.Id == venueId);

            if (venue == null)
                return false;

            venue.AverageRating = Math.Clamp(Math.Round(averageRating, 2), 0m, 5m);
            venue.ReviewCount = Math.Max(0, reviewCount);
            venue.UpdatedAt = DateTime.UtcNow;
            venue.UpdatedBy = _currentUser.UserId;

            await _context.SaveChangesAsync();
            return true;
        }

        private static VenueOfferingDto MapToDto(VenueOffering offering)
        {
            return new VenueOfferingDto
            {
                Id = offering.Id,
                VenueId = offering.VenueId,
                Name = offering.Name,
                Description = offering.Description,
                BasePrice = offering.BasePrice,
                IsActive = offering.IsActive
            };
        }
    }
}
