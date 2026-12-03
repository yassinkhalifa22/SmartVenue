using System.Collections.Generic;
using SmartVenue.Business.Enums;

namespace SmartVenue.Business.DTOs.Venue
{
    public class VenueDetailsDto
    {
        public int Id { get; set; }
        public int? OwnerId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        public VenueType VenueType { get; set; }
        public string Address { get; set; } = string.Empty;
        public string City { get; set; } = string.Empty;
        public int TotalCapacity { get; set; }
        public VenueStatus Status { get; set; }
        public bool IsContracted { get; set; }
        public string? PrimaryImageUrl { get; set; }
        public double Rating { get; set; } = 4.8;
        public int InsideNow { get; set; }
        public int OccupancyPercentage => TotalCapacity > 0 ? (int)System.Math.Round((double)InsideNow / TotalCapacity * 100) : 0;

        public VenuePolicyDto? Policy { get; set; }
        public List<VenueImageDto> Images { get; set; } = new();
        public List<VenueOfferingDto> Offerings { get; set; } = new();
        public List<VenueSessionDto> Sessions { get; set; } = new();
    }
}
