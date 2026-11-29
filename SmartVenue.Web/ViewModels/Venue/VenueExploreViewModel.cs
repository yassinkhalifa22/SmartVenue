using System.Collections.Generic;
using SmartVenue.Business.DTOs.Venue;

namespace SmartVenue.Web.ViewModels.Venue
{
    public class VenueExploreViewModel
    {
        public List<VenueListItemDto> Venues { get; set; } = new();
        public string? SearchWhat { get; set; }
        public string? SearchWhere { get; set; }
        public string? CategoryFilter { get; set; }
        public int TotalCount => Venues.Count;
    }
}
