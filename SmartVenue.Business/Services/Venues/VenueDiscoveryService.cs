using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using SmartVenue.Business.Constants;
using SmartVenue.Business.DTOs.Venue;
using SmartVenue.Business.Entities.Venues;
using SmartVenue.Business.Enums;
using SmartVenue.Business.Interfaces;
using SmartVenue.Business.Interfaces.Administration;
using SmartVenue.Business.Interfaces.Venues;
using SmartVenue.Business.Interfaces.Visits;

namespace SmartVenue.Business.Services.Venues
{
    public class VenueDiscoveryService : IVenueDiscoveryService
    {
        private const string DefaultVenueImageUrl =
            "https://images.unsplash.com/photo-1571902943202-507ec2618e8f?auto=format&fit=crop&w=900&q=80";

        private readonly IAppDbContext _context;
        private readonly IOccupancyService _occupancy;
        private readonly IPlatformSettingsReader _settings;

        public VenueDiscoveryService(
            IAppDbContext context,
            IOccupancyService occupancy,
            IPlatformSettingsReader settings)
        {
            _context = context;
            _occupancy = occupancy;
            _settings = settings;
        }

        public async Task<List<VenueListItemDto>> GetAllVenuesAsync()
        {
            var venues = await BasePublicDiscoveryQuery()
                .OrderByDescending(v => v.IsContracted)
                .ThenByDescending(v => v.Id)
                .ToListAsync();

            var (crowdedPct, fullPct) = await GetThresholdSettingsAsync();
            var occupancyLookup = await _occupancy.GetOccupancyForVenuesAsync(venues.Select(v => v.Id).ToList());

            return venues
                .Select(v => MapListItem(v, occupancyLookup.GetValueOrDefault(v.Id, 0), crowdedPct, fullPct))
                .ToList();
        }

        public Task<List<VenueListItemDto>> SearchVenuesAsync(VenueSearchDto searchDto)
        {
            return SearchVenuesAsync(new VenueSearchFilterDto
            {
                SearchTerm = searchDto.SearchTerm,
                City = searchDto.City,
                VenueType = searchDto.VenueType,
                MaxPrice = searchDto.MaxPrice,
                PageNumber = searchDto.PageNumber,
                PageSize = searchDto.PageSize
            });
        }

        public async Task<List<VenueListItemDto>> SearchVenuesAsync(VenueSearchFilterDto filterDto)
        {
            var query = BasePublicDiscoveryQuery();

            if (!string.IsNullOrWhiteSpace(filterDto.SearchTerm))
            {
                var term = filterDto.SearchTerm.Trim().ToLower();
                query = query.Where(v =>
                    v.Name.ToLower().Contains(term) ||
                    (v.Description != null && v.Description.ToLower().Contains(term)) ||
                    v.Address.ToLower().Contains(term) ||
                    v.City.ToLower().Contains(term));
            }

            if (!string.IsNullOrWhiteSpace(filterDto.City))
            {
                var city = filterDto.City.Trim().ToLower();
                query = query.Where(v => v.City.ToLower().Contains(city));
            }

            if (filterDto.VenueType.HasValue)
            {
                query = query.Where(v => v.VenueType == filterDto.VenueType.Value);
            }

            if (filterDto.MinRating.HasValue)
            {
                var minRating = filterDto.MinRating.Value;
                query = query.Where(v => v.AverageRating >= minRating);
            }

            if (filterDto.IsContracted.HasValue)
            {
                query = query.Where(v => v.IsContracted == filterDto.IsContracted.Value);
            }

            if (filterDto.PartnershipStatus.HasValue)
            {
                var status = filterDto.PartnershipStatus.Value;
                query = query.Where(v => v.Partnership != null && v.Partnership.Status == status);
            }

            if (filterDto.MaxPrice.HasValue)
            {
                var max = filterDto.MaxPrice.Value;
                query = query.Where(v => v.Offerings.Any(o => o.IsActive && o.BasePrice <= max));
            }

            var pageNumber = filterDto.PageNumber > 0 ? filterDto.PageNumber : 1;
            var pageSize = filterDto.PageSize > 0 ? filterDto.PageSize : 12;

            var orderedQuery = query
                .OrderByDescending(v => v.IsContracted)
                .ThenByDescending(v => v.Id);

            var (crowdedPct, fullPct) = await GetThresholdSettingsAsync();

            if (!string.IsNullOrWhiteSpace(filterDto.CrowdLevel))
            {
                var candidates = await orderedQuery.ToListAsync();
                var candidateOccupancy = await _occupancy.GetOccupancyForVenuesAsync(candidates.Select(v => v.Id).ToList());
                var desiredCrowd = NormalizeCrowdFilter(filterDto.CrowdLevel);

                return candidates
                    .Select(v => MapListItem(v, candidateOccupancy.GetValueOrDefault(v.Id, 0), crowdedPct, fullPct))
                    .Where(item => string.Equals(
                        ClassifyCrowdLevel(item.OccupancyPercentage, item.CrowdModerateThresholdPct, item.CrowdBusyThresholdPct),
                        desiredCrowd,
                        StringComparison.OrdinalIgnoreCase))
                    .Skip((pageNumber - 1) * pageSize)
                    .Take(pageSize)
                    .ToList();
            }

            var venues = await orderedQuery
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            var occupancyLookup = await _occupancy.GetOccupancyForVenuesAsync(venues.Select(v => v.Id).ToList());
            return venues
                .Select(v => MapListItem(v, occupancyLookup.GetValueOrDefault(v.Id, 0), crowdedPct, fullPct))
                .ToList();
        }

        public async Task<VenueDetailsDto?> GetVenueDetailsAsync(int venueId)
        {
            var venue = await _context.Venues
                .AsNoTracking()
                .Where(v => v.Id == venueId && v.Status == VenueStatus.Published)
                .Include(v => v.Policy)
                .Include(v => v.Partnership)
                .Include(v => v.Images)
                .Include(v => v.OperatingHours)
                .Include(v => v.ExternalBookingLinks.Where(l => l.IsActive))
                .Include(v => v.Offerings.Where(o => o.IsActive))
                .Include(v => v.Sessions.Where(s => s.IsActive))
                    .ThenInclude(s => s.VenueOffering)
                .Include(v => v.Sessions.Where(s => s.IsActive))
                    .ThenInclude(s => s.TicketTypes.Where(t => t.IsActive))
                .FirstOrDefaultAsync();

            if (venue == null)
                return null;

            var (crowdedPct, fullPct) = await GetThresholdSettingsAsync();
            var showOccupancy = venue.IsContracted || (venue.Policy?.ShowPublicOccupancy ?? false);
            var insideNow = showOccupancy ? await _occupancy.GetCurrentOccupancyAsync(venueId) : 0;

            var primaryImg = venue.Images.FirstOrDefault(i => i.IsPrimary)?.Url
                ?? venue.Images.FirstOrDefault()?.Url
                ?? DefaultVenueImageUrl;

            return new VenueDetailsDto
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
                PrimaryImageUrl = primaryImg,
                Rating = venue.ReviewCount > 0 ? (double)venue.AverageRating : 4.8,
                AverageRating = venue.AverageRating,
                ReviewCount = venue.ReviewCount,
                InsideNow = insideNow,
                CrowdedThresholdPct = crowdedPct,
                FullThresholdPct = fullPct,
                Policy = venue.Policy == null ? null : new VenuePolicyDto
                {
                    VenueId = venue.Policy.VenueId,
                    CancellationCutoffMinutes = venue.Policy.CancellationCutoffMinutes,
                    MaxPartySize = venue.Policy.MaxPartySize,
                    RequiresPayment = venue.Policy.RequiresPayment,
                    HoldMinutes = venue.Policy.HoldMinutes,
                    WaitingListOfferMinutes = venue.Policy.WaitingListOfferMinutes,
                    AllowReviews = venue.Policy.AllowReviews,
                    ShowPublicOccupancy = venue.Policy.ShowPublicOccupancy
                },
                Partnership = venue.Partnership == null ? null : new VenuePartnershipDto
                {
                    Id = venue.Partnership.Id,
                    VenueId = venue.Partnership.VenueId,
                    Status = venue.Partnership.Status,
                    CommissionPercent = venue.Partnership.CommissionPercent,
                    ServiceFee = venue.Partnership.ServiceFee,
                    AgreementStartDate = venue.Partnership.AgreementStartDate,
                    AgreementEndDate = venue.Partnership.AgreementEndDate,
                    Notes = venue.Partnership.Notes,
                    ManagedByUserId = venue.Partnership.ManagedByUserId
                },
                Images = venue.Images.OrderBy(i => i.SortOrder).Select(i => new VenueImageDto
                {
                    Id = i.Id,
                    VenueId = i.VenueId,
                    Url = i.Url,
                    IsPrimary = i.IsPrimary,
                    SortOrder = i.SortOrder
                }).ToList(),
                OperatingHours = venue.OperatingHours
                    .OrderBy(h => h.DayOfWeek)
                    .Select(h => new VenueOperatingHourDto
                    {
                        Id = h.Id,
                        VenueId = h.VenueId,
                        DayOfWeek = h.DayOfWeek,
                        OpenTime = h.OpenTime,
                        CloseTime = h.CloseTime,
                        IsClosed = h.IsClosed
                    }).ToList(),
                ExternalBookingLinks = venue.ExternalBookingLinks
                    .OrderByDescending(l => l.IsVerified)
                    .ThenBy(l => l.Id)
                    .Select(l => new ExternalBookingLinkDto
                    {
                        Id = l.Id,
                        VenueId = l.VenueId,
                        Url = l.Url,
                        Label = l.Label,
                        IsVerified = l.IsVerified,
                        VerifiedByUserId = l.VerifiedByUserId,
                        VerifiedAt = l.VerifiedAt,
                        IsActive = l.IsActive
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

        private IQueryable<Venue> BasePublicDiscoveryQuery()
        {
            return _context.Venues
                .AsNoTracking()
                .Where(v => v.Status == VenueStatus.Published)
                .Include(v => v.Policy)
                .Include(v => v.Partnership)
                .Include(v => v.Images)
                .Include(v => v.Offerings)
                .Include(v => v.ExternalBookingLinks);
        }

        private async Task<(int CrowdedPct, int FullPct)> GetThresholdSettingsAsync()
        {
            var crowdedPct = await _settings.GetIntAsync(PlatformSettingKeys.CrowdedThresholdPercent, 70);
            var fullPct = await _settings.GetIntAsync(PlatformSettingKeys.FullThresholdPercent, 90);
            return (crowdedPct, fullPct);
        }

        private static string NormalizeCrowdFilter(string raw)
        {
            var trimmed = raw.Trim();
            if (trimmed.Equals("Available", StringComparison.OrdinalIgnoreCase)) return "Low";
            if (trimmed.Equals("Crowded", StringComparison.OrdinalIgnoreCase)) return "Moderate";
            if (trimmed.Equals("Full", StringComparison.OrdinalIgnoreCase)) return "Busy";
            return trimmed;
        }

        private static string ClassifyCrowdLevel(int occupancyPct, int moderateThresholdPct, int busyThresholdPct)
        {
            if (occupancyPct >= busyThresholdPct)
                return "Busy";
            if (occupancyPct >= moderateThresholdPct)
                return "Moderate";
            return "Low";
        }

        private static VenueListItemDto MapListItem(Venue v, int insideNow, int crowdedPct, int fullPct)
        {
            var verifiedLink = v.ExternalBookingLinks
                .Where(l => l.IsActive && l.IsVerified)
                .OrderBy(l => l.Id)
                .FirstOrDefault();

            var showOccupancy = v.IsContracted || (v.Policy?.ShowPublicOccupancy ?? false);

            return new VenueListItemDto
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
                    ?? DefaultVenueImageUrl,
                MinPrice = v.Offerings.Where(o => o.IsActive).Select(o => o.BasePrice).DefaultIfEmpty(0m).Min(),
                InsideNow = showOccupancy ? insideNow : 0,
                Rating = v.ReviewCount > 0 ? (double)v.AverageRating : 4.8,
                AverageRating = v.AverageRating,
                ReviewCount = v.ReviewCount,
                IsContracted = v.IsContracted,
                PartnershipStatus = v.Partnership?.Status,
                ShowPublicOccupancy = showOccupancy,
                CrowdModerateThresholdPct = crowdedPct,
                CrowdBusyThresholdPct = fullPct,
                PrimaryExternalBookingUrl = verifiedLink?.Url,
                PrimaryExternalBookingLabel = verifiedLink?.Label
            };
        }
    }
}
