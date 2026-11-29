using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartVenue.Business.Entities.Ticketing;
using System;
using System.Collections.Generic;
using System.Text;

namespace SmartVenue.DataAccess.Configurations.Ticketing
{
    public class VisitConfiguration : IEntityTypeConfiguration<Visit>
    {
        public void Configure(EntityTypeBuilder<Visit> b)
        {
            b.HasOne(x => x.QrTicket).WithMany(t => t.Visits).HasForeignKey(x => x.QrTicketId);
            b.HasOne(x => x.Booking).WithMany(x => x.Visits).HasForeignKey(x => x.BookingId);
            b.HasOne(x => x.Venue).WithMany(v => v.Visits).HasForeignKey(x => x.VenueId);
            b.HasOne(x => x.SessionOccurrence).WithMany(o => o.Visits).HasForeignKey(x => x.SessionOccurrenceId);

            // At most one open visit (VisitStatus.InProgress = 0) per booking.
            b.HasIndex(x => x.BookingId)
             .IsUnique()
             .HasDatabaseName("UX_Visit_OneOpenPerBooking")
             .HasFilter("[Status] = 0");

            b.HasIndex(x => new { x.VenueId, x.Status });
        }
    }
}
