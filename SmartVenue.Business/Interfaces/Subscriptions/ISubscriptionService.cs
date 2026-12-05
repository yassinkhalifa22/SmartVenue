using System;
using System.Collections.Generic;
using System.Text;

namespace SmartVenue.Business.Interfaces.Subscriptions
{
    public interface ISubscriptionService
    {
        Task<bool> ValidateSubscriptionAsync(
            int subscriptionId,
            int venueId);

        Task<bool> ConsumeSubscriptionUseAsync(
            int subscriptionId,
            int venueId);
    }
}
