using System.ComponentModel.DataAnnotations;

namespace SmartVenue.Business.DTOs.Venue
{
    public class VenuePolicyDto
    {
        public int VenueId { get; set; }

        [Range(0, 10080, ErrorMessage = "Cancellation cutoff must be between 0 and 10080 minutes (7 days)")]
        public int CancellationCutoffMinutes { get; set; } = 60;

        [Range(1, 100, ErrorMessage = "Max party size must be between 1 and 100")]
        public int MaxPartySize { get; set; } = 10;

        public bool RequiresPayment { get; set; }
        public int HoldMinutes { get; set; } = 15;
        public int WaitingListOfferMinutes { get; set; } = 10;
        public bool AllowReviews { get; set; } = true;
        public bool ShowPublicOccupancy { get; set; } = true;
    }
}
