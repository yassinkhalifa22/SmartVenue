using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using SmartVenue.Business.DTOs.Subscriptions;

namespace SmartVenue.Business.Interfaces.Subscriptions
{
    public interface ISubscriptionService
    {
        // Existing methods - kept for current controllers
        Task<SubscriptionPlanDto> CreatePlanAsync(CreateSubscriptionPlanDto dto);
        Task<SubscriptionPlanDto?> UpdatePlanAsync(int planId, UpdateSubscriptionPlanDto dto);
        Task<bool> DeactivatePlanAsync(int planId);
        Task<List<SubscriptionPlanDto>> GetVenuePlansAsync(int venueId);
        Task<CustomerSubscriptionDto> CreateSubscriptionAsync(CreateCustomerSubscriptionDto dto);
        Task<List<CustomerSubscriptionDto>> GetMySubscriptionsAsync();
        Task<CustomerSubscriptionDto?> GetMySubscriptionByIdAsync(int subscriptionId);
        Task<bool> CancelSubscriptionAsync(int subscriptionId);
        Task<bool> ValidateSubscriptionAsync(int subscriptionId, int venueId);
        Task<bool> ConsumeSubscriptionUseAsync(int subscriptionId, int venueId);

        // Version 2.0 reference methods
        Task<SubscriptionPlanDto> CreateSubscriptionPlanAsync(CreateSubscriptionPlanDto dto);
        Task<SubscriptionPlanDto?> UpdateSubscriptionPlanAsync(int planId, UpdateSubscriptionPlanDto dto);
        Task<List<SubscriptionPlanDto>> GetSubscriptionPlansAsync(int venueId);
        Task<SubscriptionDto> SubscribeCustomerAsync(CreateSubscriptionDto dto);
        Task<List<SubscriptionDto>> GetCustomerSubscriptionsAsync();
    }
}
