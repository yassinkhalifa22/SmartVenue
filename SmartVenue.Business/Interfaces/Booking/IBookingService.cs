using SmartVenue.Business.DTOs.Booking;

namespace SmartVenue.Business.Interfaces.Booking
{
    public interface IBookingService
    {
        Task<BookingDto> CreateBookingAsync(
            int customerId,
            CreateBookingDto dto);

        Task<bool> CancelBookingAsync(
            int bookingId,
            int customerId);

        Task<BookingDto?> GetBookingByIdAsync(
            int bookingId);

        Task<List<BookingDto>> GetCustomerBookingsAsync(
            int customerId);

        Task<int> GetAvailableCapacityAsync(
            int sessionOccurrenceId);

        Task<bool> ValidateBookingAsync(
            CreateBookingDto dto);

        Task<bool> ChangeBookingStatusAsync(
            int bookingId,
            string newStatus,
            int? changedByUserId,
            string? reason);
    }
}