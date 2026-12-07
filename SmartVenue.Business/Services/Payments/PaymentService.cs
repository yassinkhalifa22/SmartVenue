
using Microsoft.EntityFrameworkCore;
using BookingEntity = SmartVenue.Business.Entities.BookingEntities.Booking;

using SmartVenue.Business.DTOs.Payments;
using SmartVenue.Business.Entities.BookingEntities;
using SmartVenue.Business.Entities.Payments;
using SmartVenue.Business.Entities.Subscriptions;
using SmartVenue.Business.Enums;
using SmartVenue.Business.Interfaces;
using SmartVenue.Business.Interfaces.Payments;
using Microsoft.AspNetCore.Identity;
using SmartVenue.Business.Constants;
using SmartVenue.Business.DTOs.Notifications;
using SmartVenue.Business.Entities.Identity;
using SmartVenue.Business.DTOs.Administration;
using SmartVenue.Business.Interfaces.Administration;
using SmartVenue.Business.Interfaces.Notifications;
using SmartVenue.Business.Interfaces.QrTickets;
using SmartVenue.Business.Interfaces.Venues;
using SmartVenue.Business.Interfaces.WaitingList;
using SmartVenue.Business.Services.Booking;

namespace SmartVenue.Business.Services.Payments
{
    public class PaymentService : IPaymentService
    {
        private readonly IAppDbContext _context;
        private readonly ICurrentUserService _currentUser;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IQrTicketService _qrTicketService;
        private readonly INotificationService _notificationService;
        private readonly IVenueEmployeeService _employees;
        private readonly IVenueCatalogService _venueCatalog;
        private readonly IAuditService _audit;
        private readonly Lazy<IWaitingListService> _waitingList;

        public PaymentService(
             IAppDbContext context,
             ICurrentUserService currentUser,
             UserManager<ApplicationUser> userManager,
             IQrTicketService qrTicketService,
             INotificationService notificationService,
             IVenueEmployeeService employees,
             IVenueCatalogService venueCatalog,
             IAuditService audit,
             Lazy<IWaitingListService> waitingList)
        {
            _context = context;
            _currentUser = currentUser;
            _userManager = userManager;
            _qrTicketService = qrTicketService;
            _notificationService = notificationService;
            _employees = employees;
            _venueCatalog = venueCatalog;
            _audit = audit;
            _waitingList = waitingList;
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

            var holdExpiredCommitted = false;

            try
            {
                int venueId;
                decimal amount;
                var isWalkInPayment = false;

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

                    isWalkInPayment = booking.Source == BookingSource.WalkIn;

                    if (isWalkInPayment)
                    {
                        // Walk-in: the payment is recorded by venue staff, in cash.
                        if (dto.Method != PaymentMethod.Cash)
                            throw new InvalidOperationException(
                                "Walk-In bookings can only be paid in cash.");

                        var allowed =
                            await _employees.HasPermissionAsync(
                                customerId, booking.VenueId, "CanRegisterWalkIn") ||
                            await _employees.HasPermissionAsync(
                                customerId, booking.VenueId, "CanConfirmCashPayments");

                        if (!allowed)
                            throw new UnauthorizedAccessException(
                                "You are not allowed to record payments for this venue.");
                    }
                    else
                    {
                        if (booking.CustomerId != customerId)
                            throw new UnauthorizedAccessException(
                                "You do not own this booking.");

                        if (booking.Venue.Policy?.RequiresPayment != true)
                            throw new InvalidOperationException(
                                "This booking does not require payment.");
                    }

                    // Lazy expiry: an unpaid hold that ran out must not be payable.
                    var freed = await BookingHoldExpiry.ExpireStaleHoldsAsync(
                        _context, booking.SessionOccurrenceId, customerId, DateTime.UtcNow);

                    if (freed > 0)
                    {
                        await _context.SaveChangesAsync();
                        await transaction.CommitAsync();
                        holdExpiredCommitted = true;
                        await TriggerWaitingListAsync(booking.SessionOccurrenceId);

                        throw new InvalidOperationException(
                            "The booking payment hold has expired.");
                    }

                    if (booking.Status != BookingStatus.Pending)
                        throw new InvalidOperationException(
                            "Only pending bookings can be paid.");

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
                    // Walk-in guests have no account (PaymentTransaction.CustomerId is nullable for them).
                    CustomerId = isWalkInPayment ? null : customerId,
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
                if (!holdExpiredCommitted)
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

            int? occurrenceToProcess = null;
            int? notifyCustomerId = null;
            string? notifyMessage = null;
            int? notifyBookingId = null;
            var confirmed = false;

            await using (var transaction =
                await _context.Database.BeginTransactionAsync())
            {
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
                                   .ThenInclude(plan => plan.Venue)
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

                    // Cash is confirmed by the venue owner, an employee with
                    // CanConfirmCashPayments (or CanRegisterWalkIn for Walk-in) or a PlatformAdmin.
                    // This is checked here in the Service, not only in the Controller.

                    if (payment.Method == PaymentMethod.Cash)
                    {
                        await EnsureCashPaymentPermissionAsync(
                            payment,
                            currentUserId.Value);
                    }

                    // Idempotency: never process a paid transaction twice.

                    if (payment.Status == PaymentStatus.Paid)
                    {
                        await transaction.CommitAsync();
                        return true;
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

                        // Lazy expiry: expired holds (this one included) are expired
                        // exactly once and their seats go back, inside this transaction.
                        var freed = await BookingHoldExpiry.ExpireStaleHoldsAsync(
                            _context,
                            booking.SessionOccurrenceId,
                            currentUserId.Value,
                            now);

                        if (booking.Status != BookingStatus.Pending ||
                            payment.Status != PaymentStatus.Pending)
                        {
                            if (freed > 0)
                            {
                                await _context.SaveChangesAsync();
                                await transaction.CommitAsync();
                                occurrenceToProcess = booking.SessionOccurrenceId;
                            }
                            else
                            {
                                await transaction.CommitAsync();
                            }

                            goto AfterCommit;
                        }

                        if (booking.Source != BookingSource.WalkIn &&
                            booking.Venue.Policy?.RequiresPayment != true)
                        {
                            throw new InvalidOperationException(
                                "This booking does not require payment.");
                        }

                        var previousStatus = booking.Status;

                        booking.Status = BookingStatus.Confirmed;
                        booking.UpdatedAt = now;
                        booking.UpdatedBy = currentUserId;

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
                        if (payment.Status != PaymentStatus.Pending)
                        {
                            await transaction.CommitAsync();
                            return false;
                        }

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

                    // Booking payment: QR ticket is generated INSIDE the same transaction.
                    // Walk-in bookings get their ticket from the Walk-in flow (it needs the token for Check-in).
                    if (payment.BookingId.HasValue)
                    {
                        var booking = payment.Booking
                            ?? throw new InvalidOperationException(
                                "Booking not found for this payment.");

                        if (booking.Source != BookingSource.WalkIn)
                        {
                            await _qrTicketService.GenerateQrTicketForPaymentAsync(
                                booking.Id);

                            notifyCustomerId = payment.CustomerId;
                            notifyBookingId = booking.Id;
                            notifyMessage =
                                $"Your booking {booking.BookingCode} at {booking.Venue?.Name ?? "the venue"} is confirmed.";
                        }
                    }

                    // AuditLog: confirming a cash payment is a sensitive operation (V2 list).
                    if (payment.Method == PaymentMethod.Cash)
                    {
                        await _audit.CreateAuditLogAsync(new CreateAuditLogDto
                        {
                            Action = AuditActions.CashPaymentConfirmed,
                            EntityType = nameof(PaymentTransaction),
                            EntityId = payment.Id.ToString(),
                            VenueId = payment.VenueId,
                            NewValues = new
                            {
                                payment.PaymentCode,
                                payment.Amount,
                                payment.BookingId,
                                payment.CustomerSubscriptionId
                            },
                            ActorUserId = currentUserId.Value
                        });
                    }

                    await transaction.CommitAsync();
                    confirmed = true;
                }
                catch (DbUpdateConcurrencyException)
                {
                    // RowVersion: another request confirmed or expired the same payment first.
                    await transaction.RollbackAsync();
                    _context.ChangeTracker.Clear();
                    return false;
                }
                catch
                {
                    await transaction.RollbackAsync();
                    throw;
                }
            }

        AfterCommit:

            // ---- after commit: side effects only ----
            if (notifyCustomerId.HasValue && notifyMessage != null)
            {
                await _notificationService.SendNotificationAsync(
                    new SendNotificationDto
                    {
                        UserId = notifyCustomerId.Value,
                        Type = NotificationType.PaymentConfirmed,
                        Title = "Booking Confirmed",
                        Message = notifyMessage,
                        RelatedEntityType = "Booking",
                        RelatedEntityId = notifyBookingId
                    });
            }

            if (occurrenceToProcess.HasValue)
                await TriggerWaitingListAsync(occurrenceToProcess.Value);

            return confirmed;
        }

        private async Task EnsureCashPaymentPermissionAsync(
            PaymentTransaction payment,
            int currentUserId)
        {
            var user = await _userManager.FindByIdAsync(
                currentUserId.ToString());

            if (user == null || !user.IsActive)
                throw new UnauthorizedAccessException(
                    "You are not authorized to confirm cash payments.");

            // Platform Admin can confirm any cash payment.
            if (await _userManager.IsInRoleAsync(user, AppRoles.PlatformAdmin))
                return;

            // Owner (implicit) or an active employee with the dedicated permission.
            // The walk-in clerk who took the cash may also record it.
            var isWalkInBooking = payment.Booking?.Source == BookingSource.WalkIn;

            var allowed = await _employees.HasPermissionAsync(
                currentUserId, payment.VenueId, "CanConfirmCashPayments");

            if (!allowed && isWalkInBooking)
            {
                allowed = await _employees.HasPermissionAsync(
                    currentUserId, payment.VenueId, "CanRegisterWalkIn");
            }

            if (!allowed)
                throw new UnauthorizedAccessException(
                    "You do not have permission to confirm cash payments for this venue.");
        }

        private async Task TriggerWaitingListAsync(int sessionOccurrenceId)
        {
            try
            {
                await _waitingList.Value.ProcessAvailableCapacityAsync(sessionOccurrenceId);
            }
            catch (Exception)
            {
                // Best-effort side effect after the payment transaction committed.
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
        // GET PENDING CASH PAYMENTS
        // =====================================================

        public async Task<List<PaymentDto>> GetPendingCashPaymentsAsync()
        {
            var currentUserId = _currentUser.UserId;

            if (!currentUserId.HasValue)
                throw new UnauthorizedAccessException(
                    "You must be logged in.");

            var user = await _userManager.FindByIdAsync(
                currentUserId.Value.ToString());

            if (user == null || !user.IsActive)
                throw new UnauthorizedAccessException(
                    "You are not authorized to view pending cash payments.");

            var query = _context.PaymentTransactions
                .Where(p =>
                    p.Method == PaymentMethod.Cash &&
                    p.Status == PaymentStatus.Pending);

            // Platform Admin can view all pending cash payments.
            var isPlatformAdmin = await _userManager.IsInRoleAsync(
                user,
                AppRoles.PlatformAdmin);

            if (!isPlatformAdmin)
            {
                var allowedVenueIds = await _employees.GetManagedVenueIdsAsync(
                    currentUserId.Value,
                    "CanConfirmCashPayments");

                query = query.Where(p =>
                    allowedVenueIds.Contains(p.VenueId));
            }

            var payments = await query
                .OrderBy(p => p.CreatedAt)
                .ToListAsync();

            return payments
                .Select(MapToDto)
                .ToList();
        }

        // =====================================================
        // MAP ENTITY TO DTO
        // =====================================================

        public async Task<RevenueDto> GetRevenueAsync(
            int venueId,
            DateTime? from = null,
            DateTime? to = null)
        {
            var currentUserId = _currentUser.UserId;

            if (!currentUserId.HasValue)
                throw new UnauthorizedAccessException(
                    "You must be logged in to view venue revenue.");

            var ownerId = await _venueCatalog.GetVenueOwnerIdAsync(venueId);

            if (ownerId != currentUserId.Value)
                throw new UnauthorizedAccessException(
                    "You are not authorized to view revenue for this venue.");

            var paid = _context.PaymentTransactions
                .AsNoTracking()
                .Where(p =>
                    p.VenueId == venueId &&
                    p.Status == PaymentStatus.Paid &&
                    p.PaidAt.HasValue);

            if (from.HasValue)
                paid = paid.Where(p => p.PaidAt >= from.Value);

            if (to.HasValue)
                paid = paid.Where(p => p.PaidAt <= to.Value);

            var rows = await paid
                .GroupBy(p => p.Method)
                .Select(g => new
                {
                    Method = g.Key,
                    Total = g.Sum(p => p.Amount),
                    Count = g.Count()
                })
                .ToListAsync();

            return new RevenueDto
            {
                VenueId = venueId,
                TotalRevenue = rows.Sum(r => r.Total),
                TotalPaidTransactions = rows.Sum(r => r.Count),
                CashRevenue = rows.Where(r => r.Method == PaymentMethod.Cash).Sum(r => r.Total),
                SimulatedRevenue = rows.Where(r => r.Method == PaymentMethod.Simulated).Sum(r => r.Total)
            };
        }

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
