
using SmartVenue.Business.DTOs.Payments;
using System.Collections.Generic;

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

        Task<List<PaymentDto>> GetPendingCashPaymentsAsync();
        Task<RevenueDto> GetRevenueAsync(
            int venueId,
            DateTime? from = null,
            DateTime? to = null);
    }
}
