using SmartVenue.Business.DTOs.Administration;
using SmartVenue.Business.DTOs.Common;
using SmartVenue.Business.Enums;
using System;
using System.Collections.Generic;
using System.Text;

namespace SmartVenue.Business.Services.Administration
{
    public sealed partial class PlatformAdminService
    {
        /// <summary>
        /// TODO(Member 4): list ReviewReports with their review + venue name + status filter
        /// through IReviewService (needs an agreed list method; not in the current reference).
        /// </summary>
        public Task<IReadOnlyList<ReportedReviewDto>> GetReportedReviewsAsync(
            ReportStatus? status = null, CancellationToken ct = default)
            => throw new NotImplementedException("Waiting for Member 4's IReviewService.");

        /// <summary>
        /// TODO(Member 4): in ONE transaction -> mark the report Dismissed/ActionTaken (ResolvedByUserId, note),
        /// set the review Hidden/Removed via IReviewService, IVenueManagementService.UpdateVenueRatingAsync(venueId),
        /// then _audit.CreateAuditLogAsync with AuditActions.ReviewHidden / ReviewRemoved + ReviewReportResolved.
        /// </summary>
        public Task<OperationResultDto> ResolveReviewReportAsync(
            int reportId, ResolveReviewReportDto dto, CancellationToken ct = default)
            => throw new NotImplementedException("Waiting for Member 4's IReviewService.");

        /// <summary>
        /// TODO(Members 2 and 3): compose from IBookingService.GetBookingStatsAsync, IPaymentService.GetRevenueAsync,
        /// IVisitService.GetVisitStatsAsync, IOccupancyService (current count) and the venue rating summary.
        /// </summary>
        public Task<OwnerDashboardDto> GetOwnerDashboardAsync(
            int venueId, DateTime? from = null, DateTime? to = null, CancellationToken ct = default)
            => throw new NotImplementedException("Waiting for Members 2 and 3's stats methods.");
    }
}
