using System;
using System.Collections.Generic;
using SmartVenue.Business.DTOs.Venue;

namespace SmartVenue.Web.ViewModels.Venue
{
    public class OwnerDashboardViewModel
    {
        public string ActiveTab { get; set; } = "Dashboard";
        public VenueDetailsDto? Venue { get; set; }
        public List<VenueOfferingDto> Offerings { get; set; } = new();
        public List<VenueSessionDto> Sessions { get; set; } = new();
        public List<SessionOccurrenceDto> UpcomingSessions { get; set; } = new();

        public int VisitorsToday { get; set; } = 84;
        public int InsideNow { get; set; } = 18;
        public int Capacity { get; set; } = 60;
        public int BookingsToday { get; set; } = 32;
        public decimal RevenueToday { get; set; } = 4850m;
        public int OccupancyPercentage => Capacity > 0 ? (int)Math.Round((double)InsideNow / Capacity * 100) : 0;

        public CreateVenueSessionDto NewSessionInput { get; set; } = new();
    }
}
