namespace SmartVenue.Business.DTOs.Booking
{
    public class CreateBookingDto
    {
        public int VenueId { get; set; }
        public int VenueOfferingId { get; set; }
        public int SessionOccurrenceId { get; set; }

        public List<CreateBookingItemDto> Items { get; set; } = new();
    }

    public class CreateBookingItemDto
    {
        public int SessionTicketTypeId { get; set; }
        public int Quantity { get; set; }
    }
}