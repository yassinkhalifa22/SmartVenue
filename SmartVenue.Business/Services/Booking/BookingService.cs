using Microsoft.EntityFrameworkCore;
using SmartVenue.Business.Entities.BookingEntities;
using SmartVenue.Business.Enums;
using SmartVenue.Business.Interfaces;

namespace SmartVenue.Business.Services.Booking
{
    /// <summary>
    /// Lazy expiry of Pending holds (V2 decision: no Background Jobs).
    /// Runs INSIDE the caller's transaction: it only changes tracked entities, the caller calls SaveChanges.
    /// Used by BookingService (create / update / cancel / page open) and PaymentService (create / confirm).
    /// Both live in Member 2's module, so this helper does not break the module boundary rule.
    /// </summary>
    internal static class BookingHoldExpiry
    {
        /// <returns>Number of seats returned to the SessionOccurrence.</returns>
        public static async Task<int> ExpireStaleHoldsAsync(
            IAppDbContext context,
            int sessionOccurrenceId,
            int? actorUserId,
            DateTime now)
        {
            var stale = await context.Bookings
                .Include(b => b.SessionOccurrence)
                .Where(b =>
                    b.SessionOccurrenceId == sessionOccurrenceId &&
                    b.Status == BookingStatus.Pending &&
                    b.HoldExpiresAt != null &&
                    b.HoldExpiresAt <= now)
                .ToListAsync();

            if (stale.Count == 0)
                return 0;

            var staleIds = stale.Select(b => b.Id).ToList();

            // A payment that was never completed must not stay Pending.
            var pendingPayments = await context.PaymentTransactions
                .Where(p =>
                    p.BookingId != null &&
                    staleIds.Contains(p.BookingId.Value) &&
                    p.Status == PaymentStatus.Pending)
                .ToListAsync();

            foreach (var payment in pendingPayments)
            {
                payment.Status = PaymentStatus.Cancelled;
                payment.UpdatedAt = now;
                payment.UpdatedBy = actorUserId;
            }

            var freed = 0;

            foreach (var booking in stale)
            {
                var occurrence = booking.SessionOccurrence;

                occurrence.ReservedCount = Math.Max(
                    0,
                    occurrence.ReservedCount - booking.TotalPeople);

                freed += booking.TotalPeople;

                booking.Status = BookingStatus.Expired;
                booking.UpdatedAt = now;
                booking.UpdatedBy = actorUserId;

                context.BookingStatusHistories.Add(new BookingStatusHistory
                {
                    BookingId = booking.Id,
                    FromStatus = BookingStatus.Pending,
                    ToStatus = BookingStatus.Expired,
                    ChangedByUserId = actorUserId,
                    Reason = "Payment hold expired.",
                    ChangedAt = now,
                    CreatedAt = now,
                    CreatedBy = actorUserId
                });
            }

            return freed;
        }
    }
}
