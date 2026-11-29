using System;
using SmartVenue.Business.Enums;

namespace SmartVenue.Business.DTOs.Venue
{
    public class SessionOccurrenceDto
    {
        public int Id { get; set; }
        public int VenueId { get; set; }
        public int VenueSessionId { get; set; }
        public string SessionName { get; set; } = string.Empty;
        public DateTime StartAt { get; set; }
        public DateTime EndAt { get; set; }
        public int Capacity { get; set; }
        public int ReservedCount { get; set; }
        public int AvailableCapacity => Capacity - ReservedCount;
        public SessionOccurrenceStatus Status { get; set; }
    }
}
