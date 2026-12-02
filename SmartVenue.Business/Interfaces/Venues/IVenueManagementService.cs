using System.Collections.Generic;
using System.Threading.Tasks;
using SmartVenue.Business.DTOs.Venue;

namespace SmartVenue.Business.Interfaces.Venues
{
    public interface IVenueManagementService
    {
        Task<VenueDto> CreateVenueAsync(CreateVenueDto dto);
        Task<VenueDto?> UpdateVenueAsync(int venueId, UpdateVenueDto dto);
        Task<bool> DeleteVenueAsync(int venueId);
        Task<VenueDetailsDto?> GetVenueByIdAsync(int venueId);
        Task<VenueImageDto> AddVenueImageAsync(int venueId, VenueImageDto dto);
        Task<bool> RemoveVenueImageAsync(int imageId);
        Task<VenuePolicyDto?> GetVenuePolicyAsync(int venueId);
        Task<VenuePolicyDto> UpdateVenuePolicyAsync(int venueId, VenuePolicyDto dto);

        Task<List<VenueDto>> GetVenuesByOwnerAsync(int ownerId);
        Task<bool> PublishVenueAsync(int venueId, int ownerId);
        Task<VenueDashboardStatsDto> GetVenueDashboardStatsAsync(int venueId);
    }
}
