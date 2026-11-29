using System.Collections.Generic;
using System.Threading.Tasks;
using SmartVenue.Business.DTOs.Venue;

namespace SmartVenue.Business.Interfaces.Services
{
    public interface IVenueDiscoveryService
    {
        Task<List<VenueListItemDto>> GetAllVenuesAsync();
        Task<List<VenueListItemDto>> SearchVenuesAsync(VenueSearchDto searchDto);
        Task<VenueDetailsDto?> GetVenueDetailsAsync(int venueId);
    }
}
