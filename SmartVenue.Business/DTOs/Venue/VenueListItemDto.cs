using SmartVenue.Business.Enums;

namespace SmartVenue.Business.DTOs.Venue
{
    public class VenueListItemDto
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        public VenueType VenueType { get; set; }
        public string Address { get; set; } = string.Empty;
        public string City { get; set; } = string.Empty;
        public int TotalCapacity { get; set; }
        public string? PrimaryImageUrl { get; set; }
        public decimal MinPrice { get; set; }
        public int InsideNow { get; set; }
        public double Rating { get; set; } = 4.8;
        public int OccupancyPercentage => TotalCapacity > 0 ? (int)Math.Round((double)InsideNow / TotalCapacity * 100) : 0;
    }
}
