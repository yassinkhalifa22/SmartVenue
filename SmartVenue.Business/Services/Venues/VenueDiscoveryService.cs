using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using SmartVenue.Business.DTOs.Venue;
using SmartVenue.Business.Enums;
using SmartVenue.Business.Interfaces;
using SmartVenue.Business.Interfaces.Services;

namespace SmartVenue.Business.Services.Venues
{
    public class VenueDiscoveryService : IVenueDiscoveryService
    {
        private readonly IAppDbContext _context;

        public VenueDiscoveryService(IAppDbContext context)
        {
            _context = context;
        }

        public async Task<List<VenueListItemDto>> GetAllVenuesAsync()
        {
            var venues = await _context.Venues
                .Where(v => v.Status == VenueStatus.Published && v.IsContracted)
                .Include(v => v.Images)
                .Include(v => v.Offerings)
                .OrderByDescending(v => v.Id)
                .ToListAsync();

            return venues.Select(v => new VenueListItemDto
            {
                Id = v.Id,
                Name = v.Name,
                Description = v.Description,
                VenueType = v.VenueType,
                Address = v.Address,
                City = v.City,
                TotalCapacity = v.TotalCapacity,
                PrimaryImageUrl = v.Images.FirstOrDefault(i => i.IsPrimary)?.Url 
                    ?? v.Images.FirstOrDefault()?.Url 
                    ?? "https://images.unsplash.com/photo-1571902943202-507ec2618e8f?auto=format&fit=crop&w=900&q=80",
                MinPrice = v.Offerings.Where(o => o.IsActive).Select(o => o.BasePrice).DefaultIfEmpty(150m).Min(),
                InsideNow = (int)(v.TotalCapacity * 0.3), // Simulated realistic live occupancy
                Rating = 4.8
            }).ToList();
        }

        public async Task<List<VenueListItemDto>> SearchVenuesAsync(VenueSearchDto searchDto)
        {
            var query = _context.Venues
                .Where(v => v.Status == VenueStatus.Published && v.IsContracted)
                .Include(v => v.Images)
                .Include(v => v.Offerings)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(searchDto.SearchTerm))
            {
                var term = searchDto.SearchTerm.Trim().ToLower();
                query = query.Where(v =>
                    v.Name.ToLower().Contains(term) ||
                    (v.Description != null && v.Description.ToLower().Contains(term)) ||
                    v.Address.ToLower().Contains(term) ||
                    v.City.ToLower().Contains(term));
            }

            if (!string.IsNullOrWhiteSpace(searchDto.City))
            {
                var city = searchDto.City.Trim().ToLower();
                query = query.Where(v => v.City.ToLower().Contains(city));
            }

            if (searchDto.VenueType.HasValue)
            {
                query = query.Where(v => v.VenueType == searchDto.VenueType.Value);
            }

            if (searchDto.MaxPrice.HasValue)
            {
                var max = searchDto.MaxPrice.Value;
                query = query.Where(v => v.Offerings.Any(o => o.IsActive && o.BasePrice <= max));
            }

            var pageNumber = searchDto.PageNumber > 0 ? searchDto.PageNumber : 1;
            var pageSize = searchDto.PageSize > 0 ? searchDto.PageSize : 12;

            var venues = await query
                .OrderByDescending(v => v.Id)
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            return venues.Select(v => new VenueListItemDto
            {
                Id = v.Id,
                Name = v.Name,
                Description = v.Description,
                VenueType = v.VenueType,
                Address = v.Address,
                City = v.City,
                TotalCapacity = v.TotalCapacity,
                PrimaryImageUrl = v.Images.FirstOrDefault(i => i.IsPrimary)?.Url 
                    ?? v.Images.FirstOrDefault()?.Url 
                    ?? "https://images.unsplash.com/photo-1571902943202-507ec2618e8f?auto=format&fit=crop&w=900&q=80",
                MinPrice = v.Offerings.Where(o => o.IsActive).Select(o => o.BasePrice).DefaultIfEmpty(150m).Min(),
                InsideNow = (int)(v.TotalCapacity * 0.3),
                Rating = 4.8
            }).ToList();
        }

        public async Task<VenueDetailsDto?> GetVenueDetailsAsync(int venueId)
        {
            var venue = await _context.Venues
                .Where(v => v.Id == venueId && v.Status == VenueStatus.Published && v.IsContracted)
                .Include(v => v.Policy)
                .Include(v => v.Images)
                .Include(v => v.Offerings.Where(o => o.IsActive))
                .Include(v => v.Sessions.Where(s => s.IsActive))
                    .ThenInclude(s => s.TicketTypes.Where(t => t.IsActive))
                .FirstOrDefaultAsync();

            if (venue == null)
                return null;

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
                InsideNow = (int)(venue.TotalCapacity * 0.3),
                Policy = venue.Policy == null ? null : new VenuePolicyDto
                {
                    VenueId = venue.Policy.VenueId,
                    CancellationCutoffMinutes = venue.Policy.CancellationCutoffMinutes,
                    MaxPartySize = venue.Policy.MaxPartySize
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
    }
}
