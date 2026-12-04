
using Microsoft.EntityFrameworkCore;
using BookingEntity = SmartVenue.Business.Entities.BookingEntities.Booking;

using SmartVenue.Business.DTOs.Payments;
using SmartVenue.Business.Entities.BookingEntities;
using SmartVenue.Business.Entities.Payments;
using SmartVenue.Business.Entities.Subscriptions;
using SmartVenue.Business.Enums;
using SmartVenue.Business.Interfaces;
using SmartVenue.Business.Interfaces.Payments;

namespace SmartVenue.Business.Services.Payments
{
    public class PaymentService : IPaymentService
    {
        private readonly IAppDbContext _context;
        private readonly ICurrentUserService _currentUser;

        public PaymentService(
            IAppDbContext context,
            ICurrentUserService currentUser)
        {
            _context = context;
            _currentUser = currentUser;
        }

        // =====================================================
        // CREATE PAYMENT
        // =====================================================

        public async Task<PaymentDto> CreatePaymentAsync(
            int customerId,
            CreatePaymentDto dto)
        {
            var currentUserId = _currentUser.UserId;

            if (currentUserId == null || currentUserId.Value != customerId)
                throw new UnauthorizedAccessException(
                    "You are not allowed to create payments for this customer.");

            if (dto == null)
                throw new ArgumentNullException(nameof(dto));

            // Payment must belong to exactly one target.
            if (dto.BookingId.HasValue ==
                dto.CustomerSubscriptionId.HasValue)
            {
                throw new InvalidOperationException(
                    "Payment must belong to either a booking or a subscription.");
            }

            if (!Enum.IsDefined(typeof(PaymentMethod), dto.Method))
                throw new InvalidOperationException("Invalid payment method.");

            await using var transaction =
                await _context.Database.BeginTransactionAsync();

            try
            {
                int venueId;
                decimal amount;

                BookingEntity? booking = null;
                CustomerSubscription? subscription = null;

                // ---------------------------------------------
                // Booking payment
                // ---------------------------------------------

                if (dto.BookingId.HasValue)
                {
                    booking = await _context.Bookings
                        .Include(b => b.Venue)
                            .ThenInclude(v => v.Policy)
                        .FirstOrDefaultAsync(
                            b => b.Id == dto.BookingId.Value);

                    if (booking == null)
                        throw new InvalidOperationException("Booking not found.");

                    if (booking.CustomerId != customerId)
                        throw new UnauthorizedAccessException(
                            "You do not own this booking.");

                    if (booking.Status != BookingStatus.Pending)
                        throw new InvalidOperationException(
                            "Only pending bookings can be paid.");

                    if (booking.Venue.Policy?.RequiresPayment != true)
                        throw new InvalidOperationException(
                            "This booking does not require payment.");

                    if (!booking.HoldExpiresAt.HasValue ||
                        booking.HoldExpiresAt.Value <= DateTime.UtcNow)
                    {
                        throw new InvalidOperationException(
                            "The booking payment hold has expired.");
                    }

                    venueId = booking.VenueId;
                    amount = booking.TotalAmount;
                }

                // ---------------------------------------------
                // Subscription payment
                // ---------------------------------------------

                else
                {
                    int subscriptionId = dto.CustomerSubscriptionId
                        ?? throw new InvalidOperationException(
                            "Customer subscription ID is required.");

                    subscription = await _context.CustomerSubscriptions
                        .Include(s => s.Plan)
                        .FirstOrDefaultAsync(s => s.Id == subscriptionId);

                    if (subscription == null)
                        throw new InvalidOperationException(
                            "Subscription not found.");

                    if (subscription.CustomerId != customerId)
                        throw new UnauthorizedAccessException(
                            "You do not own this subscription.");

                    if (subscription.Status != SubscriptionStatus.PendingPayment)
                        throw new InvalidOperationException(
                            "Only subscriptions pending payment can be paid.");

                    venueId = subscription.VenueId;
                    amount = subscription.PricePaid;
                }

                if (amount <= 0)
                    throw new InvalidOperationException(
                        "Payment amount must be greater than zero.");

                // Return an existing pending payment instead of
                // creating another one for the same target.

                var existingPayment = await _context.PaymentTransactions
                    .FirstOrDefaultAsync(p =>
                        p.BookingId == dto.BookingId &&
                        p.CustomerSubscriptionId == dto.CustomerSubscriptionId &&
                        (p.Status == PaymentStatus.Pending ||
                         p.Status == PaymentStatus.Paid));

                if (existingPayment != null)
                {
                    await transaction.CommitAsync();
                    return MapToDto(existingPayment);
                }

                var now = DateTime.UtcNow;

                var payment = new PaymentTransaction
                {
                    PaymentCode = $"PAY-{Guid.NewGuid():N}",
                    CustomerId = customerId,
                    VenueId = venueId,

                    BookingId = dto.BookingId,
                    CustomerSubscriptionId = dto.CustomerSubscriptionId,

                    Amount = amount,
                    Currency = "EGP",

                    Method = dto.Method,
                    Status = PaymentStatus.Pending,

                    CreatedAt = now,
                    CreatedBy = customerId
                };

                await _context.PaymentTransactions.AddAsync(payment);

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                return MapToDto(payment);
            }
            catch
            {
                await transaction.RollbackAsync();
                throw;
            }
        }

        // =====================================================
        // CONFIRM PAYMENT
        // =====================================================

        public async Task<bool> ConfirmPaymentAsync(int paymentId)
        {
            var currentUserId = _currentUser.UserId;

            if (!currentUserId.HasValue)
                throw new UnauthorizedAccessException(
                    "You must be logged in.");

            await using var transaction =
                await _context.Database.BeginTransactionAsync();

            try
            {
                var payment = await _context.PaymentTransactions

                    .Include(p => p.Booking)
                        .ThenInclude(b => b!.SessionOccurrence)

                    .Include(p => p.Booking)
                        .ThenInclude(b => b!.Venue)
                            .ThenInclude(v => v.Policy)

                    .Include(p => p.CustomerSubscription)
                        .ThenInclude(s => s!.Plan)

                    .FirstOrDefaultAsync(p => p.Id == paymentId);

                if (payment == null)
                    throw new InvalidOperationException(
                        "Payment not found.");

                // Simulated payment can only be confirmed
                // by the customer who created it.

                if (payment.Method == PaymentMethod.Simulated &&
                    payment.CustomerId != currentUserId.Value)
                {
                    throw new UnauthorizedAccessException(
                        "Only the payment owner can confirm simulated payment.");
                }

                // Cash confirmation must be restricted by the Controller
                // to VenueEmployee, VenueOwner or PlatformAdmin.

                if (payment.Method == PaymentMethod.Cash &&
                    !payment.CustomerId.HasValue)
                {
                    throw new InvalidOperationException(
                        "Invalid cash payment customer.");
                }

                // Idempotency: never process a paid transaction twice.

                if (payment.Status == PaymentStatus.Paid)
                {
                    await transaction.CommitAsync();
                    return true;
                }

                if (payment.Status != PaymentStatus.Pending)
                {
                    await transaction.CommitAsync();
                    return false;
                }

                var now = DateTime.UtcNow;

                // ---------------------------------------------
                // Confirm booking payment
                // ---------------------------------------------

                if (payment.BookingId.HasValue)
                {
                    var booking = payment.Booking;

                    if (booking == null)
                        throw new InvalidOperationException(
                            "Payment booking was not found.");

                    if (booking.Status != BookingStatus.Pending)
                    {
                        await transaction.CommitAsync();
                        return false;
                    }

                    // Expired hold: release reserved capacity
                    // and expire the booking exactly once.

                    if (!booking.HoldExpiresAt.HasValue ||
                        booking.HoldExpiresAt.Value <= now)
                    {
                        var oldStatus = booking.Status;

                        booking.Status = BookingStatus.Expired;

                        booking.SessionOccurrence.ReservedCount =
                            Math.Max(
                                0,
                                booking.SessionOccurrence.ReservedCount -
                                booking.TotalPeople);

                        booking.StatusHistory.Add(
                            new BookingStatusHistory
                            {
                                BookingId = booking.Id,
                                FromStatus = oldStatus,
                                ToStatus = BookingStatus.Expired,
                                ChangedByUserId = currentUserId.Value,
                                Reason = "Payment hold expired.",
                                ChangedAt = now,
                                CreatedAt = now,
                                CreatedBy = currentUserId
                            });

                        payment.Status = PaymentStatus.Cancelled;
                        payment.UpdatedAt = now;
                        payment.UpdatedBy = currentUserId;

                        await _context.SaveChangesAsync();
                        await transaction.CommitAsync();

                        return false;
                    }

                    if (booking.Venue.Policy?.RequiresPayment != true)
                    {
                        throw new InvalidOperationException(
                            "This booking does not require payment.");
                    }

                    var previousStatus = booking.Status;

                    booking.Status = BookingStatus.Confirmed;

                    booking.StatusHistory.Add(
                        new BookingStatusHistory
                        {
                            BookingId = booking.Id,
                            FromStatus = previousStatus,
                            ToStatus = BookingStatus.Confirmed,
                            ChangedByUserId = currentUserId.Value,
                            Reason = "Payment confirmed.",
                            ChangedAt = now,
                            CreatedAt = now,
                            CreatedBy = currentUserId
                        });
                }

                // ---------------------------------------------
                // Confirm subscription payment
                // ---------------------------------------------

                else if (payment.CustomerSubscriptionId.HasValue)
                {
                    var subscription = payment.CustomerSubscription;

                    if (subscription == null)
                        throw new InvalidOperationException(
                            "Payment subscription was not found.");

                    if (subscription.Status != SubscriptionStatus.PendingPayment)
                    {
                        await transaction.CommitAsync();
                        return false;
                    }

                    var plan = subscription.Plan;

                    subscription.StartsAt = now;

                    subscription.ExpiresAt =
                        plan.DurationDays.HasValue
                            ? now.AddDays(plan.DurationDays.Value)
                            : null;

                    if (plan.PlanType == SubscriptionPlanType.Monthly)
                    {
                        subscription.RemainingUses = null;
                    }
                    else if (plan.PlanType == SubscriptionPlanType.VisitPack)
                    {
                        if (!plan.TotalUses.HasValue ||
                            plan.TotalUses.Value <= 0)
                        {
                            throw new InvalidOperationException(
                                "Invalid visit pack configuration.");
                        }

                        subscription.RemainingUses = plan.TotalUses.Value;
                    }
                    else
                    {
                        throw new InvalidOperationException(
                            "Unsupported subscription plan type.");
                    }

                    subscription.Status = SubscriptionStatus.Active;
                }
                else
                {
                    throw new InvalidOperationException(
                        "Payment has no valid target.");
                }

                // ---------------------------------------------
                // Update payment
                // ---------------------------------------------

                payment.Status = PaymentStatus.Paid;
                payment.PaidAt = now;
                payment.ConfirmedByUserId = currentUserId.Value;
                payment.UpdatedAt = now;
                payment.UpdatedBy = currentUserId;

                await _context.SaveChangesAsync();

                await transaction.CommitAsync();

                return true;
            }
            catch
            {
                await transaction.RollbackAsync();
                throw;
            }
        }

        // =====================================================
        // GET PAYMENT BY ID
        // =====================================================

        public async Task<PaymentDto?> GetPaymentByIdAsync(int paymentId)
        {
            var currentUserId = _currentUser.UserId;

            if (!currentUserId.HasValue)
                throw new UnauthorizedAccessException(
                    "You must be logged in.");

            var payment = await _context.PaymentTransactions
                .FirstOrDefaultAsync(p =>
                    p.Id == paymentId &&
                    p.CustomerId == currentUserId.Value);

            if (payment == null)
                return null;

            return MapToDto(payment);
        }

        // =====================================================
        // GET PAYMENT STATUS
        // =====================================================

        public async Task<string?> GetPaymentStatusAsync(int paymentId)
        {
            var payment = await GetPaymentByIdAsync(paymentId);

            return payment?.Status.ToString();
        }

        // =====================================================
        // MAP ENTITY TO DTO
        // =====================================================

        private static PaymentDto MapToDto(PaymentTransaction payment)
        {
            return new PaymentDto
            {
                Id = payment.Id,
                PaymentCode = payment.PaymentCode,

                BookingId = payment.BookingId,
                CustomerSubscriptionId = payment.CustomerSubscriptionId,

                Amount = payment.Amount,
                Currency = payment.Currency,

                Method = payment.Method,
                Status = payment.Status,

                CreatedAt = payment.CreatedAt,
                PaidAt = payment.PaidAt
            };
        }
    }
}
