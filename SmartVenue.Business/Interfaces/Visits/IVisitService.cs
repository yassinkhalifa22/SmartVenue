using System;
using System.Collections.Generic;
using System.Text;

using SmartVenue.Business.DTOs.Ticketing;

namespace SmartVenue.Business.Interfaces.Visits
{
    public interface IVisitService
    {
        Task<VisitDto> CheckInAsync(CheckInDto dto);

        Task<VisitDto> CheckOutAsync(CheckOutDto dto);

        Task<VisitDto?> GetVisitByIdAsync(int visitId);

        Task<IReadOnlyList<VisitDto>> GetActiveVisitsByVenueAsync(int venueId);

        Task<int> GetCurrentOccupancyAsync(int venueId);
        Task<int> GetVenueCapacityAsync(int venueId);
    }
}
