
using SmartVenue.Business.DTOs.Payments;

namespace SmartVenue.Business.Interfaces.Payments
{
    public interface IPaymentService
    {
        Task<PaymentDto> CreatePaymentAsync(
            int customerId,
            CreatePaymentDto dto);

        Task<bool> ConfirmPaymentAsync(
            int paymentId);

        Task<PaymentDto?> GetPaymentByIdAsync(
            int paymentId);

        Task<string?> GetPaymentStatusAsync(
            int paymentId);
    }
}
