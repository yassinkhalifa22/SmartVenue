using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartVenue.Business.Entities.Ticketing;
using System;
using System.Collections.Generic;
using System.Text;

namespace SmartVenue.DataAccess.Configurations.Ticketing
{
    public class QrTicketConfiguration : IEntityTypeConfiguration<QrTicket>
    {
        public void Configure(EntityTypeBuilder<QrTicket> b)
        {
            b.Property(x => x.TicketCodeHash).IsRequired().HasMaxLength(128);

            // One QR per booking.
            b.HasOne(x => x.Booking).WithOne(x => x.QrTicket).HasForeignKey<QrTicket>(x => x.BookingId);
            b.HasIndex(x => x.BookingId).IsUnique();
            b.HasIndex(x => x.TicketCodeHash).IsUnique();
        }
    }
}
