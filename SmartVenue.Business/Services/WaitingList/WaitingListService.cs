using System;
using System.Collections.Generic;
using System.Text;
using Microsoft.EntityFrameworkCore;
using SmartVenue.Business.DTOs.Notifications;
using SmartVenue.Business.DTOs.WaitingList;
using SmartVenue.Business.Entities.WaitingList;
using SmartVenue.Business.Enums;
using SmartVenue.Business.Interfaces;
using SmartVenue.Business.Interfaces.Notifications;
using SmartVenue.Business.Interfaces.WaitingList;

namespace SmartVenue.Business.Services.WaitingList
{
    public class WaitingListService : IWaitingListService
    {
        // TODO(Member 1): VenuePolicy.WaitingListOfferMinutes / PlatformSetting.
        private const int OfferMinutes = 15;

        private readonly IAppDbContext _context;
        private readonly ICurrentUserService _currentUser;
        private readonly INotificationService _notifications;

        public WaitingListService(
            IAppDbContext context,
            ICurrentUserService currentUser,
            INotificationService notifications)
        {
            _context = context;
            _currentUser = currentUser;
            _notifications = notifications;
        }

        // ---------------- JOIN ----------------

        public async Task<WaitingListEntryDto> JoinWaitingListAsync(
            JoinWaitingListDto dto)
        {
            var userId = RequireUserId();

            if (dto.PartySize < 1)
                throw new Exception("Party size must be at least 1.");

            var occurrence = await _context.SessionOccurrences
                .AsNoTracking()
                .FirstOrDefaultAsync(o => o.Id == dto.SessionOccurrenceId);

            if (occurrence == null)
                throw new Exception("Session not found.");

            if (occurrence.Status != SessionOccurrenceStatus.Open)
                throw new Exception("This session is not open.");

            if (occurrence.StartAt <= DateTime.UtcNow)
                throw new Exception("This session has already started.");

            var maxParty = await _context.VenuePolicies
                .AsNoTracking()
                .Where(p => p.VenueId == occurrence.VenueId)
                .Select(p => (int?)p.MaxPartySize)
                .FirstOrDefaultAsync();

            if (maxParty.HasValue && dto.PartySize > maxParty.Value)
                throw new Exception("Party size exceeds the venue limit.");

            // Waiting list is only for sessions that cannot fit the party.
            var available = occurrence.Capacity - occurrence.ReservedCount;
            if (available >= dto.PartySize)
                throw new Exception("Seats are available. Please book directly.");

            var alreadyWaiting = await _context.WaitingListEntries.AnyAsync(e =>
                e.SessionOccurrenceId == occurrence.Id &&
                e.CustomerId == userId &&
                (e.Status == WaitingListStatus.Waiting ||
                 e.Status == WaitingListStatus.Notified));

            if (alreadyWaiting)
                throw new Exception(
                    "You are already on the waiting list for this session.");

            var entry = new WaitingListEntry
            {
                VenueId = occurrence.VenueId,
                SessionOccurrenceId = occurrence.Id,
                CustomerId = userId,
                PartySize = dto.PartySize,
                Status = WaitingListStatus.Waiting
            };

            await _context.WaitingListEntries.AddAsync(entry);
            await _context.SaveChangesAsync();

            return (await MapAsync(new List<WaitingListEntry> { entry }))[0];
        }

        // ---------------- LEAVE ----------------

        public async Task<bool> LeaveWaitingListAsync(int entryId)
        {
            var userId = RequireUserId();

            var entry = await _context.WaitingListEntries
                .FirstOrDefaultAsync(e => e.Id == entryId);

            if (entry == null)
                return false;

            if (entry.CustomerId != userId)
                throw new UnauthorizedAccessException(
                    "You can only leave your own waiting list request.");

            if (entry.Status != WaitingListStatus.Waiting &&
                entry.Status != WaitingListStatus.Notified)
                throw new Exception("This request is no longer active.");

            var wasNotified = entry.Status == WaitingListStatus.Notified;

            entry.Status = WaitingListStatus.Cancelled;
            await _context.SaveChangesAsync();

            if (wasNotified)
            {
                await ReleaseHoldAsync(entry);
                await ProcessAvailableCapacityAsync(entry.SessionOccurrenceId);
            }

            return true;
        }

        // ---------------- MY REQUESTS ----------------

        public async Task<List<WaitingListEntryDto>> GetWaitingListAsync()
        {
            var userId = RequireUserId();

            var entries = await _context.WaitingListEntries
                .AsNoTracking()
                .Where(e => e.CustomerId == userId)
                .OrderByDescending(e => e.CreatedAt)
                .ToListAsync();

            return await MapAsync(entries);
        }

        // ---------------- PROCESS ----------------
        // Called by BookingService after a cancellation or an expired hold.

        public async Task ProcessAvailableCapacityAsync(int sessionOccurrenceId)
        {
            var occurrence = await _context.SessionOccurrences
                .AsNoTracking()
                .FirstOrDefaultAsync(o => o.Id == sessionOccurrenceId);

            if (occurrence == null ||
                occurrence.Status != SessionOccurrenceStatus.Open ||
                occurrence.StartAt <= DateTime.UtcNow)
                return;

            await ExpireStaleOffersAsync(sessionOccurrenceId);

            // Seats already offered to someone else are not free.
            // TODO(Islam): once the Hold reserves seats in ReservedCount,
            // remove the liveOfferSeats subtraction (it would count twice).
            var liveOfferSeats = await _context.WaitingListEntries
                .Where(e => e.SessionOccurrenceId == sessionOccurrenceId &&
                            e.Status == WaitingListStatus.Notified)
                .SumAsync(e => (int?)e.PartySize) ?? 0;

            var available = occurrence.Capacity
                            - occurrence.ReservedCount
                            - liveOfferSeats;

            if (available <= 0)
                return;

            // Oldest first; a party that does not fit keeps its place.
            var waiting = await _context.WaitingListEntries
                .Where(e => e.SessionOccurrenceId == sessionOccurrenceId &&
                            e.Status == WaitingListStatus.Waiting)
                .OrderBy(e => e.CreatedAt)
                .ThenBy(e => e.Id)
                .ToListAsync();

            foreach (var entry in waiting)
            {
                if (entry.PartySize > available)
                    continue;

                await SendWaitingListOfferAsync(entry.Id);
                available -= entry.PartySize;

                if (available <= 0)
                    break;
            }
        }

        // ---------------- OFFER ----------------
        // System-called only: do not expose this through a controller.

        public async Task<WaitingListEntryDto> SendWaitingListOfferAsync(
            int entryId)
        {
            var entry = await _context.WaitingListEntries
                .FirstOrDefaultAsync(e => e.Id == entryId);

            if (entry == null)
                throw new Exception("Waiting list request not found.");

            if (entry.Status != WaitingListStatus.Waiting)
                throw new Exception("This request is not waiting.");

            var now = DateTime.UtcNow;

            // TODO(Islam): create the Hold booking through IBookingService
            // and keep its id:  entry.HeldBookingId = <held booking id>;

            entry.Status = WaitingListStatus.Notified;
            entry.NotifiedAt = now;
            entry.OfferExpiresAt = now.AddMinutes(OfferMinutes);
            await _context.SaveChangesAsync();

            await _notifications.SendNotificationAsync(new SendNotificationDto
            {
                UserId = entry.CustomerId,
                Type = NotificationType.WaitingListOffer,
                Title = "A seat is available",
                Message = $"A seat opened up. Please confirm within {OfferMinutes} minutes.",
                RelatedEntityType = "WaitingListEntry",
                RelatedEntityId = entry.Id
            });

            return (await MapAsync(new List<WaitingListEntry> { entry }))[0];
        }

        public async Task<WaitingListEntryDto> AcceptWaitingListOfferAsync(
            int entryId)
        {
            var userId = RequireUserId();

            var entry = await _context.WaitingListEntries
                .FirstOrDefaultAsync(e => e.Id == entryId);

            if (entry == null)
                throw new Exception("Waiting list request not found.");

            if (entry.CustomerId != userId)
                throw new UnauthorizedAccessException(
                    "You can only accept your own offer.");

            if (entry.Status != WaitingListStatus.Notified)
                throw new Exception("There is no active offer for this request.");

            if (entry.OfferExpiresAt.HasValue &&
                entry.OfferExpiresAt.Value <= DateTime.UtcNow)
            {
                await ExpireWaitingListOfferAsync(entry.Id);
                throw new Exception("The offer has expired.");
            }

            // TODO(Islam): complete the held booking (confirm or pay) first.
            // After it succeeds, enable these lines:
            //   entry.Status = WaitingListStatus.Accepted;
            //   await _context.SaveChangesAsync();
            //   return (await MapAsync(new List<WaitingListEntry> { entry }))[0];
            throw new NotImplementedException(
                "Accepting an offer needs the booking Hold from Member 2.");
        }

        public async Task ExpireWaitingListOfferAsync(int entryId)
        {
            var entry = await _context.WaitingListEntries
                .FirstOrDefaultAsync(e => e.Id == entryId);

            if (entry == null || entry.Status != WaitingListStatus.Notified)
                return;

            await ExpireEntryAsync(entry);
            await ProcessAvailableCapacityAsync(entry.SessionOccurrenceId);
        }

        // ---------------- helpers ----------------

        private int RequireUserId()
        {
            var userId = _currentUser.UserId;
            if (userId == null)
                throw new UnauthorizedAccessException("You must be logged in.");
            return userId.Value;
        }

        private async Task ExpireStaleOffersAsync(int sessionOccurrenceId)
        {
            var now = DateTime.UtcNow;

            var stale = await _context.WaitingListEntries
                .Where(e => e.SessionOccurrenceId == sessionOccurrenceId &&
                            e.Status == WaitingListStatus.Notified &&
                            e.OfferExpiresAt != null &&
                            e.OfferExpiresAt <= now)
                .ToListAsync();

            foreach (var entry in stale)
                await ExpireEntryAsync(entry);
        }

        private async Task ExpireEntryAsync(WaitingListEntry entry)
        {
            entry.Status = WaitingListStatus.Expired;
            await ReleaseHoldAsync(entry);
            await _context.SaveChangesAsync();
        }

        // TODO(Islam): cancel entry.HeldBookingId through IBookingService.
        private Task ReleaseHoldAsync(WaitingListEntry entry)
        {
            return Task.CompletedTask;
        }

        private async Task<int> GetPositionAsync(WaitingListEntry e)
        {
            if (e.Status != WaitingListStatus.Waiting &&
                e.Status != WaitingListStatus.Notified)
                return 0;

            return await _context.WaitingListEntries.CountAsync(x =>
                x.SessionOccurrenceId == e.SessionOccurrenceId &&
                (x.Status == WaitingListStatus.Waiting ||
                 x.Status == WaitingListStatus.Notified) &&
                (x.CreatedAt < e.CreatedAt ||
                 (x.CreatedAt == e.CreatedAt && x.Id <= e.Id)));
        }

        private async Task<List<WaitingListEntryDto>> MapAsync(
            List<WaitingListEntry> entries)
        {
            var venueIds = entries.Select(e => e.VenueId).Distinct().ToList();
            var occurrenceIds = entries
                .Select(e => e.SessionOccurrenceId).Distinct().ToList();

            var venueNames = await _context.Venues
                .AsNoTracking()
                .Where(v => venueIds.Contains(v.Id))
                .ToDictionaryAsync(v => v.Id, v => v.Name);

            var startTimes = await _context.SessionOccurrences
                .AsNoTracking()
                .Where(o => occurrenceIds.Contains(o.Id))
                .ToDictionaryAsync(o => o.Id, o => o.StartAt);

            var result = new List<WaitingListEntryDto>();

            foreach (var e in entries)
            {
                result.Add(new WaitingListEntryDto
                {
                    Id = e.Id,
                    VenueId = e.VenueId,
                    VenueName = venueNames.TryGetValue(e.VenueId, out var n)
                        ? n : string.Empty,
                    SessionOccurrenceId = e.SessionOccurrenceId,
                    SessionStartAt = startTimes.TryGetValue(
                        e.SessionOccurrenceId, out var s) ? s : null,
                    CustomerId = e.CustomerId,
                    PartySize = e.PartySize,
                    Position = await GetPositionAsync(e),
                    Status = e.Status.ToString(),
                    HeldBookingId = e.HeldBookingId,
                    NotifiedAt = e.NotifiedAt,
                    OfferExpiresAt = e.OfferExpiresAt,
                    CreatedAt = e.CreatedAt
                });
            }

            return result;
        }
    }
}
