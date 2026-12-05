
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;

using SmartVenue.Business.DTOs.Ticketing;
using SmartVenue.Business.Entities.Ticketing;
using SmartVenue.Business.Enums;
using SmartVenue.Business.Interfaces;
using SmartVenue.Business.Interfaces.QrTickets;

namespace SmartVenue.Business.Services.Ticketing
{
    public class QrTicketService : IQrTicketService
    {
        private readonly IAppDbContext _context;
        private readonly ICurrentUserService _currentUser;

        public QrTicketService(
            IAppDbContext context,
            ICurrentUserService currentUser)
        {
            _context = context;
            _currentUser = currentUser;
        }

        // Generate QR Ticket
        public async Task<QrTicketDto> GenerateQrTicketAsync(GenerateQrTicketDto dto)
        {
            var userId = _currentUser.UserId;

            if (userId == null)
                throw new UnauthorizedAccessException("You must be logged in.");

            var booking = await _context.Bookings
                .FirstOrDefaultAsync(b => b.Id == dto.BookingId);

            if (booking == null)
                throw new Exception("Booking not found.");

            // Ensure the booking belongs to the current user
            if (booking.CustomerId != userId.Value)
                throw new UnauthorizedAccessException("You are not allowed to access this booking.");

            if (booking.Status != BookingStatus.Confirmed)
                throw new Exception("QR Ticket can only be generated for confirmed bookings.");

            var existingTicket = await _context.QrTickets
                .AnyAsync(t => t.BookingId == dto.BookingId);

            if (existingTicket)
                throw new Exception("A QR Ticket already exists for this booking.");

            // Generate secure random token
            var tokenBytes = RandomNumberGenerator.GetBytes(32);

            var token = Convert.ToBase64String(tokenBytes)
                .Replace("+", "-")
                .Replace("/", "_")
                .TrimEnd('=');

            var tokenHash = GenerateTokenHash(token);
            var now = DateTime.UtcNow;

            var ticket = new QrTicket
            {
                BookingId = booking.Id,
                VenueId = booking.VenueId,                       // V2: required
                TicketType = booking.Source == BookingSource.WalkIn
                    ? TicketType.WalkIn
                    : TicketType.Booking,                        // V2
                TicketCodeHash = tokenHash,
                Status = TicketStatus.Active,
                IssuedAt = now,
                CreatedAt = now,
                CreatedBy = userId
            };

            await _context.QrTickets.AddAsync(ticket);
            await _context.SaveChangesAsync();

            return new QrTicketDto
            {
                Id = ticket.Id,
                BookingId = ticket.BookingId,
                Token = token,
                Status = ticket.Status.ToString(),
                IssuedAt = ticket.IssuedAt,
                ExpiresAt = ticket.ExpiresAt
            };
        }

        // Generate QR Ticket after successful payment confirmation
        public async Task<QrTicketDto> GenerateQrTicketForPaymentAsync(int bookingId)
        {
            var userId = _currentUser.UserId;

            if (!userId.HasValue)
                throw new UnauthorizedAccessException("You must be logged in.");

            var booking = await _context.Bookings
                .FirstOrDefaultAsync(b => b.Id == bookingId);

            if (booking == null)
                throw new InvalidOperationException("Booking not found.");

            if (booking.Status != BookingStatus.Confirmed)
                throw new InvalidOperationException(
                    "QR Ticket can only be generated for confirmed bookings.");

            var confirmedPayment = await _context.PaymentTransactions
                 .FirstOrDefaultAsync(p =>
                    p.BookingId == bookingId &&
                    p.Status == PaymentStatus.Paid &&
                    p.ConfirmedByUserId == userId.Value);

            if (confirmedPayment == null)
                throw new UnauthorizedAccessException(
                    "You are not authorized to generate a QR ticket for this payment.");

            var existingTicket = await _context.QrTickets
                .AnyAsync(t => t.BookingId == bookingId);

            if (existingTicket)
                throw new InvalidOperationException(
                    "A QR Ticket already exists for this booking.");

            var tokenBytes = RandomNumberGenerator.GetBytes(32);

            var token = Convert.ToBase64String(tokenBytes)
                .Replace("+", "-")
                .Replace("/", "_")
                .TrimEnd('=');

            var ticket = new QrTicket
            {
                BookingId = booking.Id,
                VenueId = booking.VenueId,
                TicketType = booking.Source == BookingSource.WalkIn
                    ? TicketType.WalkIn
                    : TicketType.Booking,
                TicketCodeHash = GenerateTokenHash(token),
                Status = TicketStatus.Active,
                IssuedAt = DateTime.UtcNow,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = userId
            };

            await _context.QrTickets.AddAsync(ticket);
            await _context.SaveChangesAsync();

            return new QrTicketDto
            {
                Id = ticket.Id,
                BookingId = ticket.BookingId,
                Token = token,
                Status = ticket.Status.ToString(),
                IssuedAt = ticket.IssuedAt,
                ExpiresAt = ticket.ExpiresAt
            };
        }
        // Validate QR Ticket
        public async Task<bool> ValidateQrTicketAsync(ValidateQrTicketDto dto)
        {
            if (string.IsNullOrWhiteSpace(dto.Token))
                return false;

            var tokenHash = GenerateTokenHash(dto.Token);

            var ticket = await _context.QrTickets
                .FirstOrDefaultAsync(t => t.TicketCodeHash == tokenHash);

            if (ticket == null)
                return false;

            if (ticket.Status != TicketStatus.Active)
                return false;

            if (ticket.ExpiresAt.HasValue &&
                ticket.ExpiresAt.Value <= DateTime.UtcNow)
                return false;

            return true;
        }

        // Get QR Ticket
        public async Task<QrTicketDto?> GetQrTicketByIdAsync(int ticketId)
        {
            var userId = _currentUser.UserId;

            if (userId == null)
                throw new UnauthorizedAccessException("You must be logged in.");

            var ticket = await _context.QrTickets
                .Include(t => t.Booking)
                .FirstOrDefaultAsync(t => t.Id == ticketId);

            if (ticket == null)
                return null;

            // Ensure ticket belongs to current user
            if (ticket.Booking.CustomerId != userId.Value)
                throw new UnauthorizedAccessException("You are not allowed to access this ticket.");

            return new QrTicketDto
            {
                Id = ticket.Id,
                BookingId = ticket.BookingId,
                Token = string.Empty,
                Status = ticket.Status.ToString(),
                IssuedAt = ticket.IssuedAt,
                ExpiresAt = ticket.ExpiresAt
            };
        }

        // Revoke QR Ticket
        public async Task<bool> RevokeQrTicketAsync(int ticketId)
        {
            var userId = _currentUser.UserId;

            if (userId == null)
                throw new UnauthorizedAccessException("You must be logged in.");

            var ticket = await _context.QrTickets
                .Include(t => t.Booking)
                .FirstOrDefaultAsync(t => t.Id == ticketId);

            if (ticket == null)
                return false;

            // Ensure ticket belongs to current user
            if (ticket.Booking.CustomerId != userId.Value)
                throw new UnauthorizedAccessException("You are not allowed to access this ticket.");

            if (ticket.Status != TicketStatus.Active)
                return false;

            ticket.Status = TicketStatus.Revoked;
            ticket.UpdatedAt = DateTime.UtcNow;
            ticket.UpdatedBy = userId;

            await _context.SaveChangesAsync();

            return true;
        }

        // Hash QR Token
        private static string GenerateTokenHash(string token)
        {
            var bytes = Encoding.UTF8.GetBytes(token);
            var hash = SHA256.HashData(bytes);

            return Convert.ToHexString(hash);
        }
    }
}
