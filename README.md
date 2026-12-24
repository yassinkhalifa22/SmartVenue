# SmartVenue
A smart venue management platform for reservations, visitor tracking, capacity management, and business analytics.

# SmartVenue — Team Division & Architecture Roadmap (V1.0 → V3.0)

This document outlines the division of responsibilities, entities, services, endpoints, DTOs, enums, and cross-team dependencies across all three versions of **SmartVenue** (**V1.0**, **V2.0**, and **V3.0**).

> **Naming Convention:** Any item marked with `(New)` is not yet in the Unified Reference and requires team approval before being finalized.

---

## Team Mapping

| Member | Name | Core Domain | Responsibilities Across Versions |
| :--- | :--- | :--- | :--- |
| **Member 1** | **Yassin** | Venues, Sessions & Discovery | Catalog, sessions, policies, partnerships, refund policies, and crowd level display |
| **Member 2** | **Islam** | Booking, Capacity & Payments | Bookings, subscriptions, payments, refunds, and financial background jobs |
| **Member 3** | **Moamen** | QR, Access & Occupancy | Tickets, check-in/out, employees/walk-ins, and real-time SignalR updates |
| **Member 4** | **Fatma** | Notifications, UI & Support | Notifications, customer UI integration, waiting lists, reviews, support, and workers |
| **Member 5** | **Moaz** | Identity, Admin & Infrastructure | Auth/onboarding, `DbContext`, migrations, seeding, dashboards, security, Docker/CI |

---

## Version 1.0 (Core Foundation & MVP)

### Member 1: Yassin — Venues & Sessions
* **Entities:** `Venue`, `VenueImage`, `VenueOffering`, `VenuePolicy` *(New)*, `VenueSession`, `SessionTicketType` *(New)*, `SessionOccurrence`
* **Services:** `IVenueCatalogService`, `IVenueManagementService`, `IVenueSessionService`, `IVenueDiscoveryService`
* **Methods:**
  * **Venue:** `CreateVenueAsync`, `UpdateVenueAsync`, `DeleteVenueAsync`, `GetVenueByIdAsync`, `GetAllVenuesAsync`, `SearchVenuesAsync`, `GetVenueDetailsAsync`
  * **Images:** `AddVenueImageAsync`, `RemoveVenueImageAsync`
  * **Offerings:** `AddVenueOfferingAsync`, `UpdateVenueOfferingAsync`, `DeleteVenueOfferingAsync`, `GetVenueOfferingsAsync`
  * **Sessions:** `CreateVenueSessionAsync`, `UpdateVenueSessionAsync`, `DeleteVenueSessionAsync`, `GetVenueSessionsAsync`, `CreateSessionOccurrenceAsync`, `GetSessionOccurrencesAsync`
  * **Proposed (New):** `AddSessionTicketTypeAsync`, `UpdateSessionTicketTypeAsync`, `GetSessionTicketTypesAsync`, `GetVenuePolicyAsync`, `UpdateVenuePolicyAsync`
* **DTOs:** `CreateVenueDto`, `UpdateVenueDto`, `VenueDto`, `VenueDetailsDto`, `VenueListItemDto`
* **Controllers:** `VenueController`, `VenueDiscoveryController`, `VenueSessionController`, `VenueOfferingController`
* **Enums:** `VenueType`, `VenueStatus`, `SessionOccurrenceStatus` *(New)*, `WeekDays` *(New)*
* **Deferred to V2:** `VenueOperatingHour`, `VenueExternalBookingLink`, `VenuePartnership` and their methods (`AddOperatingHourAsync`, `UpdateOperatingHourAsync`, `AddExternalBookingLinkAsync`, `UpdateExternalBookingLinkAsync`).

### Member 2: Islam — Booking & Capacity
* **Entities:** `Booking`, `BookingItem` *(New)*, `BookingStatusHistory`
* **Services:** `IBookingService`
* **Methods:** `CreateBookingAsync`, `CancelBookingAsync`, `GetBookingByIdAsync`, `GetCustomerBookingsAsync`, `GetAvailableCapacityAsync`, `ValidateBookingAsync`, `ChangeBookingStatusAsync`
* **DTOs:** `CreateBookingDto`, `BookingDto`
* **Controllers:** `BookingController`
* **Enums:** `BookingStatus`
* **Deferred:**
  * **V2:** `UpdateBookingAsync`, `GetVenueBookingsAsync`, Subscriptions (`SubscriptionPlan`, `CustomerSubscription`), and Payments (`PaymentTransaction`).
  * **V3:** `Refund` and `IPaymentGateway`.

### Member 3: Moamen — QR, Check-In & Check-Out
* **Entities:** `QrTicket`, `Visit`, `OccupancyRecord`, `VenueEmployee` *(Minimal version: `UserId`, `VenueId`, `IsActive`)*
* **Services:** `IQrTicketService`, `IVisitService`, `ICheckInOutService`, `IOccupancyService`
* **Methods:** `GenerateQrTicketAsync`, `ValidateQrTicketAsync`, `GetQrTicketByIdAsync`, `RevokeQrTicketAsync`, `CheckInAsync`, `CheckOutAsync`, `GetVisitByIdAsync`, `GetVenueVisitsAsync`, `GetCurrentOccupancyAsync`, `UpdateOccupancyAsync`
* **DTOs:** `QrTicketDto`, `ValidateQrTicketDto`, `VisitDto`, `CheckInDto`, `CheckOutDto`, `OccupancyDto`
* **Controllers:** `QrController`, `CheckInController`, `OccupancyController` (`VisitController` is optional; `GetVisitByIdAsync` may be grouped inside `CheckInController`).
* **Enums:** `TicketStatus`, `VisitStatus`, `EntryMethod`, `ExitMethod`
* **Note:** In V1, `VenueEmployee` is populated by the `DataSeeder` and used internally to verify staff membership. No `IVenueEmployeeService` is implemented yet.
* **Deferred:**
  * **V2:** `OccupancyAdjustment`, `RegisterWalkInAsync`, `AdjustOccupancyAsync`, `GetOccupancyHistoryAsync`, and `IVenueEmployeeService`.
  * **V3:** `SignalR` and `OccupancyStatus`.

### Member 4: Fatma — Notifications & Customer UI Integration
* **Entities:** `Notification`
* **Services:** `INotificationService`
* **Methods:** `SendNotificationAsync`, `GetUserNotificationsAsync`, `MarkNotificationAsReadAsync`
* **DTOs:** `NotificationDto` *(New)*
* **Controllers:** `NotificationController`
* **Enums:** `NotificationType`
* **UI Scope:** `Home`, `Venue Details`, `My Bookings`, and `Ticket View` (in coordination with Yassin and Islam).
* **Deferred:**
  * **V2:** `WaitingListEntry`, `Review`, `ReviewReport`, `SupportTicket`, `SupportMessage`, `SupportAttachment`, and their services.
  * **V3:** `NotificationDelivery` and email dispatching.

### Member 5: Moaz — Identity, Onboarding, Admin & Database Foundation
* **Entities:** `ApplicationUser`, `VenueJoinRequest`
* **Services:** `IIdentityService`, `IVenueOnboardingService`, `IPlatformDashboardService`
* **Methods:**
  * **Identity:** `RegisterUserAsync`, `LoginAsync`, `LogoutAsync`, `GetUserByIdAsync`
  * **Onboarding:** `SubmitVenueJoinRequestAsync`, `GetVenueJoinRequestsAsync`, `ReviewVenueJoinRequestAsync`, `ApproveVenueJoinRequestAsync`, `RejectVenueJoinRequestAsync`
  * **Admin:** `GetPlatformDashboardAsync`
* **DTOs:** `RegisterUserDto`, `LoginDto`, `UserDto`, `VenueJoinRequestDto`, `PlatformDashboardDto`
* **Controllers:** `AuthController`, `AccountController`, `VenueJoinRequestController`, `PlatformDashboardController`
* **Enums:** `VenueJoinRequestStatus`
* **Foundation Work:** `SmartVenueDbContext`, EF Configurations, Initial Migration, and `DataSeeder` (seed accounts for all 4 roles, sample venues, sessions, and employees).
* **Roles:** `Customer`, `VenueOwner`, `VenueEmployee`, `PlatformAdmin`.
* **Deferred to V2:** `IUserManagementService`, `IPlatformAdminService`, `IAuditService`, `AuditLog`, `PlatformSetting`, `UpdateUserProfileAsync`, and `GetPlatformStatisticsAsync`.

### Shared Enums (V1)
* **Active:** `VenueType`, `VenueStatus`, `VenueJoinRequestStatus`, `BookingStatus`, `TicketStatus`, `VisitStatus`, `EntryMethod`, `ExitMethod`, `NotificationType`, `SessionOccurrenceStatus` *(New)*, `WeekDays` *(New)*.
* **Deferred:** `PartnershipStatus`, `SubscriptionStatus`, `PaymentStatus`, `RefundStatus`, `TicketType`, `OccupancyStatus`, `WaitingListStatus`, `ReviewStatus`, `ReportStatus`, `SupportTicketStatus`.

### Unified Reference Updates Required (V1)
* Move `VenueJoinRequest` from Member 1 to Member 5 (Moaz).
* Keep `VenueEmployee` under Member 3 (Moamen), noting that the Entity is in V1 and the Service is in V2.
* Standardize on `GetAvailableCapacityAsync` (instead of `CheckAvailabilityAsync`) for Member 2 (Islam).
* Approve all `(New)` names (`SessionTicketType`, `BookingItem`, `VenuePolicy`, `SessionOccurrenceStatus`, `WeekDays`, `NotificationDto`, and TicketType/Policy methods).

### Cross-Member Dependencies (V1)
* **Member 2 (Islam) → Member 1 (Yassin):** `GetSessionOccurrencesAsync`, `GetVenueOfferingsAsync`
* **Member 3 (Moamen) → Member 2 (Islam):** `GetBookingByIdAsync`, `ValidateBookingAsync`
* **Member 2 (Islam) → Member 3 (Moamen):** `GenerateQrTicketAsync`, `RevokeQrTicketAsync`
* **Member 2 (Islam) → Member 4 (Fatma):** `SendNotificationAsync`
* **Member 5 (Moaz) → Member 1 (Yassin):** `CreateVenueAsync` (upon approving a join request)

---

## Version 2.0 (Additions & Extensions on Top of V1)

### Member 1: Yassin — Non-Partnered Venues & Discovery
* **Entities:** `VenueOperatingHour`, `VenueExternalBookingLink`, `VenuePartnership` + updates to `Venue` and `VenuePolicy`.
* **Services:** `IVenueCatalogService`, `IVenueManagementService`, `IVenueSessionService`, `IVenueDiscoveryService`
* **Methods:**
  * Operating Hours: `AddOperatingHourAsync`, `UpdateOperatingHourAsync`, `GetOperatingHoursAsync` *(New)*
  * External Links: `AddExternalBookingLinkAsync`, `UpdateExternalBookingLinkAsync`, `VerifyExternalBookingLinkAsync` *(New)*
  * Partnership: `GetVenuePartnershipAsync` *(New)*, `SaveVenuePartnershipAsync` *(New)*
  * Integration: `UpdateVenueRatingAsync` *(New — called by Fatma)*
  * Update `SearchVenuesAsync` (city, rating, crowd level filters) and validate operating hours inside `CreateSessionOccurrenceAsync`.
* **DTOs *(All New)*:** `VenueOperatingHourDto`, `ExternalBookingLinkDto`, `VenuePartnershipDto`, `VenueSearchFilterDto`
* **Controllers:** `VenueController`, `VenueDiscoveryController` (`VenuePartnershipController` optional)
* **Enums:** `PartnershipStatus`

### Member 2: Islam — Subscriptions, Payments & Temporary Holds
* **Entities:** `SubscriptionPlan`, `CustomerSubscription`, `PaymentTransaction` + updates to `Booking` (`Source` and walk-in details).
* **Services:** `ISubscriptionService`, `IPaymentService` (+ existing `IBookingService`).
* **Methods:**
  * Booking: `UpdateBookingAsync`, `GetVenueBookingsAsync`, and temporary holds (`Pending`, `HoldExpiresAt`) within `CreateBookingAsync` and `ChangeBookingStatusAsync`.
  * Subscriptions: `CreateSubscriptionPlanAsync`, `UpdateSubscriptionPlanAsync`, `GetSubscriptionPlansAsync`, `SubscribeCustomerAsync`, `GetCustomerSubscriptionsAsync`, `ValidateSubscriptionAsync`, `CancelSubscriptionAsync`, `ConsumeSubscriptionUseAsync` *(New)*.
  * Payments: `CreatePaymentAsync`, `ConfirmPaymentAsync`, `GetPaymentByIdAsync`, `GetPaymentStatusAsync`.
  * Owner Dashboard: `GetBookingStatsAsync` *(New)*, `GetRevenueAsync` *(New)*.
* **DTOs:** `CreateSubscriptionDto`, `SubscriptionDto`, `CreatePaymentDto`, `PaymentDto`
* **Controllers:** `SubscriptionController`, `PaymentController`
* **Enums:** `SubscriptionStatus`, `PaymentStatus`, `PaymentMethod` *(New)*, `SubscriptionPlanType` *(New)*, `BookingSource` *(New)*

### Member 3: Moamen — Employees, Walk-Ins & QR Generalization
* **Entities:** `OccupancyAdjustment` + updates to `VenueEmployee` (`CanScanTickets`, `CanAdjustOccupancy`), `QrTicket`, and `Visit` (subscription support).
* **Services:** `IVenueEmployeeService` (+ existing V1 services).
* **Methods:**
  * Employees: `GetVenueEmployeesAsync`, `AddVenueEmployeeAsync`, `UpdateVenueEmployeeAsync`, `DeactivateVenueEmployeeAsync`.
  * Access: `RegisterWalkInAsync`, `AdjustOccupancyAsync`, `GetOccupancyHistoryAsync`.
  * Generalize `GenerateQrTicketAsync` and `CheckInAsync` to support `TicketType = Subscription` with capacity locking.
  * Integration: `HasCompletedVisitAsync` *(New — for Fatma)*, `GetOccupancyForVenuesAsync` *(New — for crowd filtering)*, `GetVisitStatsAsync` *(New — for Owner Dashboard)*.
* **DTOs:** `OccupancyHistoryDto` + New: `VenueEmployeeDto`, `WalkInDto`, `AdjustOccupancyDto`
* **Controllers:** `VenueEmployeeController`, `VisitController` (+ existing `OccupancyController`, `CheckInController`)
* **Enums:** `TicketType` + expand `EntryMethod` and `ExitMethod`.

### Member 4: Fatma — Waiting List, Reviews & Support
* **Entities:** `WaitingListEntry`, `Review`, `ReviewReport`, `SupportTicket`, `SupportMessage`, `SupportAttachment`, `SupportContactChannel` *(New)*
* **Services:** `IWaitingListService`, `IReviewService`, `ISupportService` (+ existing `INotificationService`).
* **Methods:**
  * Waiting List: `JoinWaitingListAsync`, `LeaveWaitingListAsync`, `GetWaitingListAsync`, `ProcessAvailableCapacityAsync`, `SendWaitingListOfferAsync`, `AcceptWaitingListOfferAsync`, `ExpireWaitingListOfferAsync`.
  * Reviews: `CreateReviewAsync`, `UpdateReviewAsync`, `GetVenueReviewsAsync`, `ReportReviewAsync`, `GetVenueRatingSummaryAsync` *(New)*.
  * Support: `CreateSupportTicketAsync`, `GetSupportTicketByIdAsync`, `GetUserSupportTicketsAsync`, `ReplyToSupportTicketAsync`, `AssignSupportTicketAsync`, `ChangeSupportTicketStatusAsync`, `AddSupportAttachmentAsync`, `GetSupportContactChannelsAsync` *(New)*, `SaveSupportContactChannelAsync` *(New)*.
  * Send new notification types (waiting list offer, payment confirmation, support reply) via `SendNotificationAsync`.
* **DTOs:** `JoinWaitingListDto`, `WaitingListEntryDto`, `CreateReviewDto`, `UpdateReviewDto`, `ReviewDto`, `ReviewReportDto`, `CreateSupportTicketDto`, `SupportTicketDto`, `SupportMessageDto`
* **Controllers:** `WaitingListController`, `ReviewController`, `ReviewReportController`, `SupportController`
* **Enums:** `WaitingListStatus`, `ReviewStatus`, `ReportStatus`, `SupportTicketStatus`, `SupportTicketType` *(New)*, `SupportTarget` *(New)*, `ContactChannelType` *(New)* + expand `NotificationType`.
* **UI Scope:** My Subscriptions, Waiting List, Reviews, and Support (with Yassin and Islam).

### Member 5: Moaz — Admin, Auditing, Owner Dashboard & Migration V2
* **Entities:** `AuditLog`, `PlatformSetting`
* **Services:** `IUserManagementService`, `IPlatformAdminService`, `IAuditService` (+ existing `IPlatformDashboardService`).
* **Methods:**
  * Users: `UpdateUserProfileAsync`, `GetAllUsersAsync`, `UpdateUserStatusAsync`
  * Platform: `GetPlatformStatisticsAsync`, `GetAllPlatformVenuesAsync`, `GetAllPlatformUsersAsync`, `UpdatePlatformSettingAsync`, `GetPlatformSettingsAsync`
  * Auditing: `CreateAuditLogAsync`, `GetAuditLogsAsync`
  * Moderation: `GetReportedReviewsAsync` *(New)*, `ResolveReviewReportAsync` *(New)*
  * Owner Dashboard: `GetOwnerDashboardAsync` *(New — aggregating stats from Islam & Moamen)*
* **DTOs:** `PlatformStatisticsDto` + New: `OwnerDashboardDto`, `AuditLogDto`, `PlatformSettingDto`
* **Controllers:** `UserManagementController`, `PlatformAdminController`, `AuditController`, `OwnerDashboardController` *(New)*
* **Enums:** None
* **Foundation Work:** Single V2 Migration (16 new tables + V1 alterations), expanded `DataSeeder` (subscription plans, operating hours, non-partnered venue, platform settings), and migration testing against V1 data.

### Deferred to V3 (from V2)
* `RefundPaymentAsync`, `Refund`, `RefundDto`, `RefundStatus`, `IPaymentGateway` (Member 2 — Islam)
* `NotificationDelivery`, emails, and background jobs (Member 4 — Fatma)
* `SignalR` and `OccupancyStatus` (Member 3 — Moamen)
* Charts, security hardening, unit tests, and Docker (Member 5 — Moaz & Team)

---

## Version 3.0 (Refunds, Real-Time, Background Jobs & Deployment)

### Member 1: Yassin — Refund Policy & Crowd Display
* **Entities:** Update `VenuePolicy` (`RefundPolicyType`, `FullRefundCutoffMinutes`, `PartialRefundPercent`).
* **Services:** `IVenueCatalogService`, `IVenueManagementService`, `IVenueDiscoveryService`
* **Methods:**
  * Update `UpdateVenuePolicyAsync` and `GetVenuePolicyAsync` to include refund fields.
  * Update `GetVenueDetailsAsync` and `SearchVenuesAsync` to display and filter crowd levels from `GetOccupancyStatusAsync` (Moamen).
* **DTOs:** Update `VenueDetailsDto`, `VenueListItemDto`, and extend `VenuePolicyDto`.
* **Controllers:** `VenueController`, `VenueDiscoveryController`
* **Enums:** `RefundPolicyType` *(New: `None`, `Full`, `Tiered`)*
* **UI Scope:** Venue owner refund policy screen and real-time crowd status display (with Moamen).

### Member 2: Islam — Online Payments, Refunds & Financial Jobs
* **Entities:** `Refund`, `PaymentWebhookEvent` *(New, proposed)* + updates to `PaymentTransaction` (`GatewayName`, `CheckoutUrl`, `FailureReason`) and `Booking` (`NoShow` value).
* **Services:** `IPaymentService`, `IPaymentGateway` (+ existing `IBookingService`, `ISubscriptionService`).
* **Methods:**
  * Refunds: `RefundPaymentAsync`, `GetRefundsAsync` *(New)*, `RetryRefundAsync` *(New)*.
  * Online Payments: Update `CreatePaymentAsync` (`Method = Online`), `HandleGatewayWebhookAsync` *(New)*.
  * Cancellation: Update `CancelBookingAsync` and `CancelSubscriptionAsync` to calculate refunds via `GetVenuePolicyAsync`.
  * Background Jobs: `MarkNoShowsAsync` *(New)*, `ExpireStaleBookingsAsync` *(New)*.
  * Owner Dashboard: `GetRevenueSeriesAsync` *(New)*.
  * `IPaymentGateway` *(New)*: `CreateCheckoutAsync`, `RefundAsync`, `VerifyWebhookAsync`.
* **DTOs:** `RefundDto` + New: `CheckoutSessionDto`, `RevenueSeriesDto`
* **Controllers:** `PaymentController`, `PaymentWebhookController` *(New)*
* **Enums:** `RefundStatus`, `WebhookEventStatus` *(New)* + expand `PaymentStatus` (`Failed`, `PartiallyRefunded`, `Refunded`), `PaymentMethod` (`Online`), and `BookingStatus` (`NoShow`).

### Member 3: Moamen — Real-Time Updates with SignalR
* **Entities:** Add index on `OccupancyRecord` (`VenueId`, `RecordedAt`).
* **Services:** `IOccupancyService`, `ICheckInOutService`, `IVisitService`, `IOccupancyNotifier` *(New, in Core)*.
* **Methods:**
  * `GetOccupancyStatusAsync` *(New)*: Returns `Available`, `Crowded`, or `Full` based on `PlatformSetting` thresholds.
  * `GetPeakHoursAsync` *(New)*: Hourly/daily visit distribution for charts.
  * `IOccupancyNotifier.PublishAsync` *(New)*: Triggered post-commit in `CheckInAsync`, `CheckOutAsync`, `AdjustOccupancyAsync`, and `RegisterWalkInAsync`.
* **Hub:** `OccupancyHub` *(New)* with two groups (`staff` and `public`) and authorization checks inside the hub.
* **DTOs:** Extend `OccupancyDto` + New: `OccupancyStatusDto`, `PeakHourDto`
* **Controllers:** `OccupancyController`, `CheckInController`
* **Enums:** `OccupancyStatus`
* **UI Scope:** Real-time updates on staff, owner dashboard, and venue pages with API fallback on disconnect.

### Member 4: Fatma — External Notifications & Background Workers
* **Entities:** `NotificationDelivery`
* **Services:** `INotificationService`, `IEmailSender` *(New, in Core — SMTP/SendGrid)* + Workers: `EmailDispatchWorker`, `MaintenanceWorker`.
* **Methods:**
  * Update `SendNotificationAsync` to write `NotificationDelivery` with `Pending` status in the same transaction (Outbox pattern).
  * `DispatchPendingDeliveriesAsync` *(New)*: Email dispatch with retry backoff and max attempts.
  * `IEmailSender.SendAsync` *(New)*.
  * `MaintenanceWorker`: Calls `ExpireWaitingListOfferAsync`, `ProcessAvailableCapacityAsync`, and (with Islam) `ExpireStaleBookingsAsync`, `MarkNoShowsAsync`, and eligible `RetryRefundAsync`.
* **DTOs:** *(New)* `NotificationDeliveryDto`, `EmailMessageDto`
* **Controllers:** `NotificationController`
* **Enums:** `NotificationChannel` *(New: `InApp`, `Email`)*, `DeliveryStatus` *(New: `Pending`, `Sent`, `Failed`, `Abandoned`)* + expand `NotificationType`.
* **UI Scope:** Email templates (QR ticket, waiting list offer, confirmation, refund).

### Member 5: Moaz — Migration V3, Analytics, Security & Deployment
* **Entities:** None
* **Services:** `IPlatformDashboardService`, `IPlatformAdminService`, `IAuditService`
* **Methods:**
  * Owner Dashboard: Extend `GetOwnerDashboardAsync` with charts (peak hours, revenue series, cancellation/no-show rates).
  * Admin Dashboard: Extend `GetPlatformStatisticsAsync` with time series (user/venue growth, revenue/commissions, reports).
  * Failure Monitoring: Failed refunds via `GetRefundsAsync`/`RetryRefundAsync` and failed emails via `GetFailedDeliveriesAsync` *(New, in `INotificationService` with Fatma)*.
  * Auditing: Log V3 actions (refunds, rejected webhooks, refund policy/gateway/email setting changes) via `CreateAuditLogAsync`.
* **DTOs:** Update `OwnerDashboardDto`, `PlatformStatisticsDto` + New: `ChartSeriesDto`
* **Controllers:** `OwnerDashboardController`, `PlatformAdminController`
* **Enums:** None
* **Foundation & DevOps:** Single V3 Migration (`Refund`, `NotificationDelivery`, `PaymentWebhookEvent` + V2 table updates) + updated `DataSeeder`, Authorization Policies, Webhook/Secrets security, Rate Limiting, image upload validation, Unit/Integration Tests, `NetArchTest`, `Dockerfile`, `docker-compose` (Web + SQL Server), Health Checks, `.env.example`, and CI pipeline.

### Cross-Member Dependencies (V3)
* **Member 2 (Islam) → Member 1 (Yassin):** `GetVenuePolicyAsync` (refund calculation)
* **Member 2 (Islam) → Member 4 (Fatma):** `SendNotificationAsync` (refund & payment alerts)
* **Member 4 (Fatma) → Member 2 (Islam):** `ExpireStaleBookingsAsync`, `MarkNoShowsAsync`, `RetryRefundAsync` (`MaintenanceWorker`)
* **Member 1 (Yassin) & Member 5 (Moaz) → Member 3 (Moamen):** `GetOccupancyStatusAsync`, `GetPeakHoursAsync`
* **Member 5 (Moaz) → Member 2 (Islam):** `GetRevenueSeriesAsync`, `GetRefundsAsync`
* **Member 3 (Moamen) → Member 5 (Moaz):** Crowd thresholds from `GetPlatformSettingsAsync`
