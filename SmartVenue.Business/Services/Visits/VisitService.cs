
using System.Security.Cryptography;
using System.Text;

using Microsoft.EntityFrameworkCore;

using SmartVenue.Business.DTOs.Ticketing;
using SmartVenue.Business.Entities.Ticketing;
using SmartVenue.Business.Enums;
using SmartVenue.Business.Interfaces;
using SmartVenue.Business.Interfaces.Visits;

namespace SmartVenue.Business.Services.Visits
{
    public class VisitService : IVisitService
    {
        private readonly IAppDbContext _db;
        private readonly ICurrentUserService _currentUser;

        public VisitService(
            IAppDbContext db,
            ICurrentUserService currentUser)
        {
            _db = db;
            _currentUser = currentUser;
        }

        // ---------------- CHECK IN ----------------

        public async Task<VisitDto> CheckInAsync(CheckInDto dto)
        {
            if (string.IsNullOrWhiteSpace(dto.Token))
                throw new InvalidOperationException("QR token is required.");

            if (!_currentUser.UserId.HasValue)
                throw new UnauthorizedAccessException("User is not logged in.");

            var tokenHash = Convert.ToHexString(
                SHA256.HashData(
                    Encoding.UTF8.GetBytes(dto.Token)));

            await using var transaction =
                await _db.Database.BeginTransactionAsync();

            // First lookup: identify the venue for locking.
            var ticketLookup = await _db.QrTickets
                .AsNoTracking()
                .Include(x => x.Booking)
                    .ThenInclude(x => x.SessionOccurrence)
                .FirstOrDefaultAsync(x => x.TicketCodeHash == tokenHash);

            if (ticketLookup == null)
                throw new InvalidOperationException("Invalid QR ticket.");

            // Serialize all occupancy changes for this venue.
            await LockVenueAsync(ticketLookup.Booking.VenueId);

            // Reload the ticket after acquiring the venue lock.
            var ticket = await _db.QrTickets
                .Include(x => x.Booking)
                    .ThenInclude(x => x.SessionOccurrence)
                .FirstOrDefaultAsync(x => x.Id == ticketLookup.Id);

            if (ticket == null)
                throw new InvalidOperationException("QR ticket not found.");

            if (ticket.Status != TicketStatus.Active)
                throw new InvalidOperationException(
                    "QR ticket is not active or has already been used.");

            var now = DateTime.UtcNow;

            if (ticket.ExpiresAt.HasValue &&
                ticket.ExpiresAt.Value <= now)
            {
                throw new InvalidOperationException("QR ticket has expired.");
            }

            var booking = ticket.Booking;
            var occurrence = booking.SessionOccurrence;

            if (booking.Status != BookingStatus.Confirmed)
                throw new InvalidOperationException("Booking is not confirmed.");

            if (booking.TotalPeople <= 0)
                throw new InvalidOperationException("Booking party size is invalid.");

            if (occurrence == null ||
                occurrence.VenueId != booking.VenueId)
            {
                throw new InvalidOperationException(
                    "Booking session does not match its venue.");
            }

            if (occurrence.Status != SessionOccurrenceStatus.Open)
                throw new InvalidOperationException("This session is not open.");

            if (now < occurrence.StartAt || now >= occurrence.EndAt)
                throw new InvalidOperationException(
                    "Check-in is allowed only during the session time.");

            var venue = await _db.Venues
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == booking.VenueId);

            if (venue == null)
                throw new InvalidOperationException("Venue not found.");

            var employee = await _db.VenueEmployees
                .FirstOrDefaultAsync(x =>
                    x.UserId == _currentUser.UserId.Value &&
                    x.VenueId == booking.VenueId &&
                    x.IsActive);

            if (employee == null)
                throw new UnauthorizedAccessException(
                    "You are not an active employee of this venue.");

            var alreadyCheckedIn = await _db.Visits.AnyAsync(x =>
                x.BookingId == booking.Id &&
                x.Status == VisitStatus.InProgress);

            if (alreadyCheckedIn)
                throw new InvalidOperationException(
                    "This booking already has an active visit.");

            var currentOccupancy =
                await GetLatestOccupancyInternalAsync(booking.VenueId);

            var newOccupancy = currentOccupancy + booking.TotalPeople;

            if (newOccupancy > venue.TotalCapacity)
                throw new InvalidOperationException(
                    "Venue capacity would be exceeded.");

            var visit = new Visit
            {
                QrTicketId = ticket.Id,
                BookingId = booking.Id,
                VenueId = booking.VenueId,
                SessionOccurrenceId = occurrence.Id,
                PartySize = booking.TotalPeople,
                Status = VisitStatus.InProgress,
                CheckInAt = now,
                CheckedInByEmployeeId = employee.Id,
                EntryMethod = EntryMethod.QrScan
            };

            _db.Visits.Add(visit);

            // Mark QR as used. It cannot be used again.
            ticket.Status = TicketStatus.Used;

            // Save visit and ticket status together.
            await _db.SaveChangesAsync();

            var occupancyRecord = new OccupancyRecord
            {
                VenueId = booking.VenueId,
                VisitId = visit.Id,
                OccupancyCount = newOccupancy,
                Delta = visit.PartySize,
                RecordedAt = now
            };

            _db.OccupancyRecords.Add(occupancyRecord);

            await _db.SaveChangesAsync();

            await transaction.CommitAsync();

            return MapToDto(visit);
        }

        // ---------------- CHECK OUT ----------------

        public async Task<VisitDto> CheckOutAsync(CheckOutDto dto)
        {
            if (!_currentUser.UserId.HasValue)
                throw new UnauthorizedAccessException("User is not logged in.");

            await using var transaction =
                await _db.Database.BeginTransactionAsync();

            // Initial lookup to identify the venue.
            var visitLookup = await _db.Visits
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == dto.VisitId);

            if (visitLookup == null)
                throw new InvalidOperationException("Visit not found.");

            await LockVenueAsync(visitLookup.VenueId);

            // Reload after acquiring the venue lock.
            var visit = await _db.Visits
                .FirstOrDefaultAsync(x => x.Id == dto.VisitId);

            if (visit == null)
                throw new InvalidOperationException("Visit not found.");

            if (visit.Status != VisitStatus.InProgress)
                throw new InvalidOperationException(
                    "This visit is not active.");

            var employee = await _db.VenueEmployees
                .FirstOrDefaultAsync(x =>
                    x.UserId == _currentUser.UserId.Value &&
                    x.VenueId == visit.VenueId &&
                    x.IsActive);

            if (employee == null)
                throw new UnauthorizedAccessException(
                    "You are not an active employee of this venue.");

            var currentOccupancy =
                await GetLatestOccupancyInternalAsync(visit.VenueId);

            if (currentOccupancy < visit.PartySize)
                throw new InvalidOperationException(
                    "Occupancy data is inconsistent.");

            var now = DateTime.UtcNow;

            visit.Status = VisitStatus.Completed;
            visit.CheckOutAt = now;
            visit.CheckedOutByEmployeeId = employee.Id;
            visit.ExitMethod = ExitMethod.QrScan;

            var newOccupancy = currentOccupancy - visit.PartySize;

            var occupancyRecord = new OccupancyRecord
            {
                VenueId = visit.VenueId,
                VisitId = visit.Id,
                OccupancyCount = newOccupancy,
                Delta = -visit.PartySize,
                RecordedAt = now
            };

            _db.OccupancyRecords.Add(occupancyRecord);

            await _db.SaveChangesAsync();

            await transaction.CommitAsync();

            return MapToDto(visit);
        }

        // ---------------- GET VISIT ----------------

        public async Task<VisitDto?> GetVisitByIdAsync(int visitId)
        {
            var visit = await _db.Visits
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == visitId);

            if (visit == null)
                return null;

            if (!await IsActiveEmployeeOfVenueAsync(visit.VenueId))
                return null;

            return MapToDto(visit);
        }

        // ---------------- ACTIVE VISITS ----------------

        public async Task<IReadOnlyList<VisitDto>>
            GetActiveVisitsByVenueAsync(int venueId)
        {
            if (!await IsActiveEmployeeOfVenueAsync(venueId))
                throw new UnauthorizedAccessException(
                    "You are not an active employee of this venue.");

            var visits = await _db.Visits
                .AsNoTracking()
                .Where(x =>
                    x.VenueId == venueId &&
                    x.Status == VisitStatus.InProgress)
                .OrderByDescending(x => x.CheckInAt)
                .ToListAsync();

            return visits.Select(MapToDto).ToList();
        }

        // ---------------- CURRENT OCCUPANCY ----------------

        public async Task<int> GetCurrentOccupancyAsync(int venueId)
        {
            if (!await IsActiveEmployeeOfVenueAsync(venueId))
                throw new UnauthorizedAccessException(
                    "You are not an active employee of this venue.");

            return await GetLatestOccupancyInternalAsync(venueId);
        }

        // ---------------- VENUE CAPACITY ----------------

        public async Task<int> GetVenueCapacityAsync(int venueId)
        {
            if (venueId <= 0)
                throw new ArgumentException("Invalid venue ID.");

            if (!await IsActiveEmployeeOfVenueAsync(venueId))
                throw new UnauthorizedAccessException(
                    "You are not an active employee of this venue.");

            var capacity = await _db.Venues
                .Where(x => x.Id == venueId)
                .Select(x => (int?)x.TotalCapacity)
                .FirstOrDefaultAsync();

            if (!capacity.HasValue)
                throw new InvalidOperationException("Venue not found.");

            return capacity.Value;
        }

        // ---------------- HELPERS ----------------

        private async Task LockVenueAsync(int venueId)
        {
            // A no-op UPDATE acquires an exclusive SQL Server row lock.
            // The lock remains held until the current transaction ends.
            var affectedRows = await _db.Venues
                .Where(x => x.Id == venueId)
                .ExecuteUpdateAsync(setters =>
                    setters.SetProperty(x => x.Name, x => x.Name));

            if (affectedRows == 0)
                throw new InvalidOperationException("Venue not found.");
        }

        private async Task<bool> IsActiveEmployeeOfVenueAsync(int venueId)
        {
            if (!_currentUser.UserId.HasValue)
                return false;

            return await _db.VenueEmployees.AnyAsync(x =>
                x.UserId == _currentUser.UserId.Value &&
                x.VenueId == venueId &&
                x.IsActive);
        }

        private async Task<int> GetLatestOccupancyInternalAsync(int venueId)
        {
            var latestOccupancy = await _db.OccupancyRecords
                .Where(x => x.VenueId == venueId)
                .OrderByDescending(x => x.RecordedAt)
                .ThenByDescending(x => x.Id)
                .Select(x => (int?)x.OccupancyCount)
                .FirstOrDefaultAsync();

            return latestOccupancy ?? 0;
        }

        private static VisitDto MapToDto(Visit visit)
        {
            return new VisitDto
            {
                Id = visit.Id,
                BookingId = visit.BookingId,
                VenueId = visit.VenueId,
                SessionOccurrenceId = visit.SessionOccurrenceId,
                PartySize = visit.PartySize,
                Status = visit.Status,
                CheckInAt = visit.CheckInAt,
                CheckOutAt = visit.CheckOutAt,
                CheckedInByEmployeeId = visit.CheckedInByEmployeeId,
                CheckedOutByEmployeeId = visit.CheckedOutByEmployeeId,
                EntryMethod = visit.EntryMethod,
                ExitMethod = visit.ExitMethod
            };
        }
    }
}
