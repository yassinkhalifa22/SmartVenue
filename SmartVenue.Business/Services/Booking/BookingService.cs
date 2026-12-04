
using Microsoft.EntityFrameworkCore;
using SmartVenue.Business.DTOs.Booking;
using SmartVenue.Business.DTOs.Notifications;
using SmartVenue.Business.DTOs.Ticketing;
using SmartVenue.Business.Entities.BookingEntities;
using SmartVenue.Business.Enums;
using SmartVenue.Business.Interfaces;
using SmartVenue.Business.Interfaces.Booking;
using SmartVenue.Business.Interfaces.Notifications;
using SmartVenue.Business.Interfaces.QrTickets;

namespace SmartVenue.Business.Services.Booking
{
    public class BookingService : IBookingService
    {
        private const int MaxConcurrencyAttempts = 3;

        private readonly IAppDbContext _context;
        private readonly ICurrentUserService _currentUser;
        private readonly IQrTicketService _qrTicketService;
        private readonly INotificationService _notificationService;

        public BookingService(
            IAppDbContext context,
            ICurrentUserService currentUser,
            IQrTicketService qrTicketService,
            INotificationService notificationService)
        {
            _context = context;
            _currentUser = currentUser;
            _qrTicketService = qrTicketService;
            _notificationService = notificationService;
        }

        public async Task<BookingDto> CreateBookingAsync(
            int customerId,
            CreateBookingDto dto)
        {
            if (dto == null || dto.Items == null || dto.Items.Count == 0)
                throw new InvalidOperationException("Booking items are required.");

            if (dto.Items.Any(i => i.Quantity <= 0))
                throw new InvalidOperationException("Ticket quantity must be greater than zero.");

            if (dto.Items.GroupBy(i => i.SessionTicketTypeId).Any(g => g.Count() > 1))
                throw new InvalidOperationException("Duplicate ticket types are not allowed.");

            for (int attempt = 1; attempt <= MaxConcurrencyAttempts; attempt++)
            {
                await using var transaction =
                    await _context.Database.BeginTransactionAsync();

                try
                {
                    var customerExists = await _context.ApplicationUsers
                        .AnyAsync(u => u.Id == customerId);

                    if (!customerExists)
                        throw new InvalidOperationException("Customer not found.");

                    var occurrence = await _context.SessionOccurrences
                        .Include(o => o.VenueSession)
                        .Include(o => o.Venue)
                            .ThenInclude(v => v.Policy)
                        .FirstOrDefaultAsync(o => o.Id == dto.SessionOccurrenceId);

                    if (occurrence == null)
                        throw new InvalidOperationException("Session occurrence not found.");

                    if (occurrence.Status != SessionOccurrenceStatus.Open)
                        throw new InvalidOperationException("Session is not open for booking.");

                    if (!occurrence.VenueSession.IsActive)
                        throw new InvalidOperationException("Session is inactive.");

                    if (occurrence.EndAt <= DateTime.UtcNow)
                        throw new InvalidOperationException("Cannot book a session that has already ended.");

                    if (occurrence.VenueId != dto.VenueId ||
                        occurrence.VenueSession.VenueOfferingId != dto.VenueOfferingId)
                        throw new InvalidOperationException("Invalid venue or offering.");

                    var totalPeople = dto.Items.Sum(i => i.Quantity);

                    if (occurrence.Venue?.Policy != null &&
                        totalPeople > occurrence.Venue.Policy.MaxPartySize)
                    {
                        throw new InvalidOperationException(
                            $"Party size cannot exceed the venue maximum of {occurrence.Venue.Policy.MaxPartySize} guests.");
                    }

                    if (totalPeople > occurrence.Capacity - occurrence.ReservedCount)
                        throw new InvalidOperationException("Not enough available capacity.");

                    var ticketIds = dto.Items
                        .Select(i => i.SessionTicketTypeId)
                        .ToList();

                    var ticketTypes = await _context.SessionTicketTypes
                        .Where(t =>
                            ticketIds.Contains(t.Id) &&
                            t.VenueSessionId == occurrence.VenueSessionId &&
                            t.IsActive)
                        .ToListAsync();

                    if (ticketTypes.Count != ticketIds.Count)
                        throw new InvalidOperationException("Invalid or inactive ticket type.");

                    var ticketLookup = ticketTypes.ToDictionary(t => t.Id);

                    var booking = new SmartVenue.Business.Entities.BookingEntities.Booking
                    {
                        BookingCode = $"BK-{Guid.NewGuid():N}".ToUpperInvariant(),
                        CustomerId = customerId,
                        VenueId = occurrence.VenueId,
                        VenueOfferingId = dto.VenueOfferingId,
                        SessionOccurrenceId = occurrence.Id,
                        TotalPeople = totalPeople,
                        TotalAmount = 0,
                        Status = BookingStatus.Confirmed,
                        CreatedAt = DateTime.UtcNow,
                        CreatedBy = _currentUser.UserId
                    };

                    foreach (var item in dto.Items)
                    {
                        var ticket = ticketLookup[item.SessionTicketTypeId];

                        var lineTotal = ticket.Price * item.Quantity;

                        booking.Items.Add(new BookingItem
                        {
                            SessionTicketTypeId = ticket.Id,
                            Quantity = item.Quantity,
                            UnitPrice = ticket.Price,
                            LineTotal = lineTotal,
                            CreatedAt = DateTime.UtcNow,
                            CreatedBy = _currentUser.UserId
                        });

                        booking.TotalAmount += lineTotal;
                    }

                    occurrence.ReservedCount += totalPeople;

                    booking.StatusHistory.Add(new BookingStatusHistory
                    {
                        FromStatus = null,
                        ToStatus = BookingStatus.Confirmed,
                        ChangedByUserId = customerId,
                        Reason = "Booking created",
                        ChangedAt = DateTime.UtcNow,
                        CreatedAt = DateTime.UtcNow,
                        CreatedBy = _currentUser.UserId
                    });

                    await _context.Bookings.AddAsync(booking);
                    await _context.SaveChangesAsync();

                    // Generate QR Ticket via IQrTicketService
                    var qrTicket = await _qrTicketService.GenerateQrTicketAsync(
                        new GenerateQrTicketDto { BookingId = booking.Id });

                    // Send Booking Confirmation Notification via INotificationService
                    await _notificationService.SendNotificationAsync(new SendNotificationDto
                    {
                        UserId = customerId,
                        Type = NotificationType.BookingConfirmed,
                        Title = "Booking Confirmed",
                        Message = $"Your booking {booking.BookingCode} at {occurrence.Venue?.Name ?? "the venue"} for {totalPeople} guest(s) is confirmed.",
                        RelatedEntityType = "Booking",
                        RelatedEntityId = booking.Id
                    });

                    await transaction.CommitAsync();

                    var result = await GetBookingByIdAsync(booking.Id)
                        ?? throw new InvalidOperationException("Could not retrieve the created booking.");

                    result.QrTicketId = qrTicket.Id;
                    result.QrTicketStatus = qrTicket.Status;
                    result.QrToken = qrTicket.Token;
                    return result;
                }
                catch (DbUpdateConcurrencyException)
                {
                    await transaction.RollbackAsync();
                    _context.ChangeTracker.Clear();

                    if (attempt == MaxConcurrencyAttempts)
                    {
                        throw new InvalidOperationException(
                            "Booking failed because the session capacity was changed by another request. Please try again.");
                    }
                }
                catch
                {
                    await transaction.RollbackAsync();
                    throw;
                }
            }

            throw new InvalidOperationException(
                "Booking failed because the session capacity was changed by another request. Please try again.");
        }

        public async Task<bool> CancelBookingAsync(int bookingId, int customerId)
        {
            await using var transaction =
                await _context.Database.BeginTransactionAsync();

            try
            {
                var booking = await _context.Bookings
                    .Include(b => b.SessionOccurrence)
                    .Include(b => b.QrTicket)
                    .Include(b => b.Venue)
                        .ThenInclude(v => v.Policy)
                    .FirstOrDefaultAsync(b =>
                        b.Id == bookingId &&
                        b.CustomerId == customerId);

                if (booking == null ||
                    booking.Status != BookingStatus.Confirmed)
                    return false;

                var occurrence = booking.SessionOccurrence;

                // Enforce VenuePolicy cancellation cutoff
                var cutoffMinutes = booking.Venue?.Policy?.CancellationCutoffMinutes ?? 0;
                if (cutoffMinutes > 0 &&
                    DateTime.UtcNow > occurrence.StartAt.AddMinutes(-cutoffMinutes))
                {
                    return false;
                }

                if (occurrence.ReservedCount < booking.TotalPeople)
                    throw new InvalidOperationException(
                        "Reserved count is inconsistent with the booking.");

                var oldStatus = booking.Status;

                // Return reserved capacity
                occurrence.ReservedCount -= booking.TotalPeople;

                // Cancel booking
                booking.Status = BookingStatus.Cancelled;
                booking.CancelledAt = DateTime.UtcNow;
                booking.UpdatedAt = DateTime.UtcNow;
                booking.UpdatedBy = _currentUser.UserId;

                // Record status history
                var history = new BookingStatusHistory
                {
                    BookingId = booking.Id,
                    FromStatus = oldStatus,
                    ToStatus = BookingStatus.Cancelled,
                    ChangedByUserId = customerId,
                    Reason = "Cancelled by customer",
                    ChangedAt = DateTime.UtcNow,
                    CreatedAt = DateTime.UtcNow,
                    CreatedBy = _currentUser.UserId
                };

                await _context.BookingStatusHistories.AddAsync(history);
                await _context.SaveChangesAsync();

                // Revoke QR ticket via IQrTicketService
                if (booking.QrTicket != null &&
                    booking.QrTicket.Status == TicketStatus.Active)
                {
                    await _qrTicketService.RevokeQrTicketAsync(booking.QrTicket.Id);
                }

                // Send Cancellation Notification via INotificationService
                await _notificationService.SendNotificationAsync(new SendNotificationDto
                {
                    UserId = customerId,
                    Type = NotificationType.BookingCancelled,
                    Title = "Booking Cancelled",
                    Message = $"Your booking {booking.BookingCode} at {booking.Venue?.Name ?? "the venue"} has been cancelled.",
                    RelatedEntityType = "Booking",
                    RelatedEntityId = booking.Id
                });

                await transaction.CommitAsync();

                return true;
            }
            catch (DbUpdateConcurrencyException)
            {
                await transaction.RollbackAsync();
                return false;
            }
            catch
            {
                await transaction.RollbackAsync();
                throw;
            }
        }

        public async Task<BookingDto?> GetBookingByIdAsync(int bookingId)
        {
            return await _context.Bookings
                .AsNoTracking()
                .Where(b => b.Id == bookingId)
                .Select(b => new BookingDto
                {
                    BookingId = b.Id,
                    BookingCode = b.BookingCode,

                    VenueId = b.VenueId,
                    VenueName = b.Venue.Name,

                    VenueOfferingId = b.VenueOfferingId,
                    SessionOccurrenceId = b.SessionOccurrenceId,

                    TotalPeople = b.TotalPeople,
                    TotalAmount = b.TotalAmount,

                    Status = b.Status.ToString(),
                    Source = b.Source.ToString(),

                    BookingDate = b.CreatedAt,
                    HoldExpiresAt = b.HoldExpiresAt,

                    WalkInName = b.WalkInName,
                    WalkInPhone = b.WalkInPhone,

                    QrTicketId = b.QrTicket != null ? b.QrTicket.Id : (int?)null,
                    QrTicketStatus = b.QrTicket != null ? b.QrTicket.Status.ToString() : null,

                    Items = b.Items.Select(i => new BookingItemDto
                    {
                        SessionTicketTypeId = i.SessionTicketTypeId,
                        TicketTypeName = i.SessionTicketType.Name,
                        Quantity = i.Quantity,
                        UnitPrice = i.UnitPrice,
                        LineTotal = i.LineTotal
                    }).ToList()
                })
                .FirstOrDefaultAsync();
        }

        public async Task<List<BookingDto>> GetCustomerBookingsAsync(int customerId)
        {
            return await _context.Bookings
                .AsNoTracking()
                .Where(b => b.CustomerId == customerId)
                .OrderByDescending(b => b.CreatedAt)
                .Select(b => new BookingDto
                {
                    BookingId = b.Id,
                    BookingCode = b.BookingCode,

                    VenueId = b.VenueId,
                    VenueName = b.Venue.Name,

                    VenueOfferingId = b.VenueOfferingId,
                    SessionOccurrenceId = b.SessionOccurrenceId,

                    TotalPeople = b.TotalPeople,
                    TotalAmount = b.TotalAmount,

                    Status = b.Status.ToString(),
                    Source = b.Source.ToString(),

                    BookingDate = b.CreatedAt,
                    HoldExpiresAt = b.HoldExpiresAt,

                    WalkInName = b.WalkInName,
                    WalkInPhone = b.WalkInPhone,

                    QrTicketId = b.QrTicket != null ? b.QrTicket.Id : (int?)null,
                    QrTicketStatus = b.QrTicket != null ? b.QrTicket.Status.ToString() : null,

                    Items = b.Items.Select(i => new BookingItemDto
                    {
                        SessionTicketTypeId = i.SessionTicketTypeId,
                        TicketTypeName = i.SessionTicketType.Name,
                        Quantity = i.Quantity,
                        UnitPrice = i.UnitPrice,
                        LineTotal = i.LineTotal
                    }).ToList()
                })
                .ToListAsync();
        }

        public async Task<int> GetAvailableCapacityAsync(int sessionOccurrenceId)
        {
            var occurrence = await _context.SessionOccurrences
                .FirstOrDefaultAsync(o => o.Id == sessionOccurrenceId);

            if (occurrence == null)
                throw new InvalidOperationException(
                    $"SessionOccurrence with ID {sessionOccurrenceId} not found.");

            return Math.Max(0, occurrence.Capacity - occurrence.ReservedCount);
        }

        public async Task<bool> ValidateBookingAsync(CreateBookingDto dto)
        {
            if (dto == null || dto.Items == null || dto.Items.Count == 0)
                return false;

            if (dto.Items.Any(i => i.Quantity <= 0))
                return false;

            if (dto.Items
                .GroupBy(i => i.SessionTicketTypeId)
                .Any(g => g.Count() > 1))
                return false;

            var occurrence = await _context.SessionOccurrences
                .Include(o => o.VenueSession)
                .Include(o => o.Venue)
                    .ThenInclude(v => v.Policy)
                .FirstOrDefaultAsync(o => o.Id == dto.SessionOccurrenceId);

            if (occurrence == null)
                return false;

            if (occurrence.Status != SessionOccurrenceStatus.Open)
                return false;

            if (!occurrence.VenueSession.IsActive)
                return false;

            if (occurrence.EndAt <= DateTime.UtcNow)
                return false;

            if (occurrence.VenueId != dto.VenueId ||
                occurrence.VenueSession.VenueOfferingId != dto.VenueOfferingId)
                return false;

            var totalPeople = dto.Items.Sum(i => i.Quantity);

            if (occurrence.Venue?.Policy != null &&
                totalPeople > occurrence.Venue.Policy.MaxPartySize)
                return false;

            if (totalPeople > occurrence.Capacity - occurrence.ReservedCount)
                return false;

            var ticketTypeIds = dto.Items
                .Select(i => i.SessionTicketTypeId)
                .ToList();

            var validTicketTypes = await _context.SessionTicketTypes
                .Where(t =>
                    ticketTypeIds.Contains(t.Id) &&
                    t.VenueSessionId == occurrence.VenueSessionId &&
                    t.IsActive)
                .CountAsync();

            return validTicketTypes == ticketTypeIds.Count;
        }

        public async Task<bool> ChangeBookingStatusAsync(
            int bookingId,
            string newStatus,
            int? changedByUserId,
            string? reason)
        {
            if (!Enum.TryParse<BookingStatus>(
                newStatus, true, out var targetStatus))
                return false;

            if (!Enum.IsDefined(typeof(BookingStatus), targetStatus))
                return false;

            if (targetStatus != BookingStatus.Completed &&
                targetStatus != BookingStatus.NoShow)
                return false;

            var booking = await _context.Bookings
                .FirstOrDefaultAsync(b => b.Id == bookingId);

            if (booking == null ||
                booking.Status != BookingStatus.Confirmed)
                return false;

            var oldStatus = booking.Status;

            booking.Status = targetStatus;
            booking.UpdatedAt = DateTime.UtcNow;
            booking.UpdatedBy = _currentUser.UserId;

            var history = new BookingStatusHistory
            {
                BookingId = booking.Id,
                FromStatus = oldStatus,
                ToStatus = targetStatus,
                ChangedByUserId = changedByUserId,
                Reason = reason,
                ChangedAt = DateTime.UtcNow,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = _currentUser.UserId
            };

            await _context.BookingStatusHistories.AddAsync(history);
            await _context.SaveChangesAsync();

            return true;
        }
    }
}
