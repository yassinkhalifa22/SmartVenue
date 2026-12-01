using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartVenue.Business.Entities.Ticketing;
using System;
using System.Collections.Generic;
using System.Text;

namespace SmartVenue.DataAccess.Configurations.Ticketing
{
    public class OccupancyRecordConfiguration : IEntityTypeConfiguration<OccupancyRecord>
    {
        public void Configure(EntityTypeBuilder<OccupancyRecord> b)
        {
            b.HasOne(x => x.Venue).WithMany(v => v.OccupancyRecords).HasForeignKey(x => x.VenueId);
            b.HasIndex(x => new { x.VenueId, x.RecordedAt });
            b.HasOne<Visit>()
                 .WithMany()
                 .HasForeignKey(x => x.VisitId)
                 .OnDelete(DeleteBehavior.Restrict);
        }
    }
}
