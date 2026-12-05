
using Microsoft.EntityFrameworkCore;
using SmartVenue.Business.Entities.Subscriptions;
using SmartVenue.Business.Enums;
using SmartVenue.Business.Interfaces;
using SmartVenue.Business.Interfaces.Subscriptions;

namespace SmartVenue.Business.Services.Subscriptions
{
    public class SubscriptionService : ISubscriptionService
    {
        private readonly IAppDbContext _context;

        public SubscriptionService(IAppDbContext context)
        {
            _context = context;
        }

        public async Task<bool> ValidateSubscriptionAsync(
            int subscriptionId,
            int venueId)
        {
            if (subscriptionId <= 0 || venueId <= 0)
                return false;

            var subscription = await _context.CustomerSubscriptions
                .AsNoTracking()
                .Include(s => s.Plan)
                .FirstOrDefaultAsync(s => s.Id == subscriptionId);

            if (subscription == null)
                return false;

            return IsSubscriptionValid(subscription, venueId);
        }

        public async Task<bool> ConsumeSubscriptionUseAsync(
            int subscriptionId,
            int venueId)
        {
            if (subscriptionId <= 0 || venueId <= 0)
                return false;

            var subscription = await _context.CustomerSubscriptions
                .Include(s => s.Plan)
                .FirstOrDefaultAsync(s => s.Id == subscriptionId);

            if (subscription == null)
                return false;

            if (!IsSubscriptionValid(subscription, venueId))
                return false;

            // Monthly subscriptions do not consume visits.
            if (subscription.Plan.PlanType == SubscriptionPlanType.Monthly)
                return true;

            // VisitPack subscriptions consume one use per successful check-in.
            if (subscription.Plan.PlanType == SubscriptionPlanType.VisitPack)
            {
                if (!subscription.RemainingUses.HasValue ||
                    subscription.RemainingUses.Value <= 0)
                {
                    return false;
                }

                subscription.RemainingUses--;

                if (subscription.RemainingUses == 0)
                {
                    subscription.Status = SubscriptionStatus.Exhausted;
                }

                try
                {
                    await _context.SaveChangesAsync();
                    return true;
                }
                catch (DbUpdateConcurrencyException)
                {
                    return false;
                }
            }

            return false;
        }

        private static bool IsSubscriptionValid(
            CustomerSubscription subscription,
            int venueId)
        {
            var now = DateTime.UtcNow;

            if (subscription.VenueId != venueId)
                return false;

            if (subscription.Plan == null ||
                subscription.Plan.VenueId != venueId)
            {
                return false;
            }

            if (subscription.Status != SubscriptionStatus.Active)
                return false;

            if (!subscription.StartsAt.HasValue ||
                subscription.StartsAt.Value > now)
            {
                return false;
            }

            if (subscription.ExpiresAt.HasValue &&
                subscription.ExpiresAt.Value <= now)
            {
                return false;
            }

            switch (subscription.Plan.PlanType)
            {
                case SubscriptionPlanType.Monthly:
                    return true;

                case SubscriptionPlanType.VisitPack:
                    return subscription.RemainingUses.HasValue &&
                           subscription.RemainingUses.Value > 0;

                default:
                    return false;
            }
        }
    }
}
