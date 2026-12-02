using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Infrastructure;
using SmartVenue.Business.Entities.BookingEntities;
using SmartVenue.Business.Entities.Identity;
using SmartVenue.Business.Entities.Notifications;
using SmartVenue.Business.Entities.Ticketing;
using SmartVenue.Business.Entities.Venues;
using System;
using System.Collections.Generic;
using System.Text;

namespace SmartVenue.Business.Interfaces
{
    public interface IAppDbContext
    {
        DatabaseFacade Database { get; }
        ChangeTracker ChangeTracker { get; }

        DbSet<ApplicationUser> ApplicationUsers { get; }
        DbSet<VenueJoinRequest> VenueJoinRequests { get; }

        DbSet<Venue> Venues { get; }
        DbSet<VenueImage> VenueImages { get; }
        DbSet<VenueOffering> VenueOfferings { get; }
        DbSet<VenuePolicy> VenuePolicies { get; }
        DbSet<VenueSession> VenueSessions { get; }
        DbSet<SessionTicketType> SessionTicketTypes { get; }
        DbSet<SessionOccurrence> SessionOccurrences { get; }

        DbSet<SmartVenue.Business.Entities.BookingEntities.Booking> Bookings { get; }
        DbSet<BookingItem> BookingItems { get; }
        DbSet<BookingStatusHistory> BookingStatusHistories { get; }

        DbSet<QrTicket> QrTickets { get; }
        DbSet<Visit> Visits { get; }
        DbSet<OccupancyRecord> OccupancyRecords { get; }
        DbSet<VenueEmployee> VenueEmployees { get; }

        DbSet<Notification> Notifications { get; }

        Task<int> SaveChangesAsync(
            CancellationToken cancellationToken = default);
    }
}