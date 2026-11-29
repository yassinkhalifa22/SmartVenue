using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartVenue.Business.Entities.Venues;

namespace SmartVenue.DataAccess.Configurations.Venues
{
    public class VenuePolicyConfiguration : IEntityTypeConfiguration<VenuePolicy>
    {
        public void Configure(EntityTypeBuilder<VenuePolicy> builder)
        {
            builder.HasKey(p => p.VenueId);

            builder.Property(p => p.VenueId)
                .ValueGeneratedNever();

            builder.HasOne(p => p.Venue)
                .WithOne(v => v.Policy)
                .HasForeignKey<VenuePolicy>(p => p.VenueId)
                .OnDelete(DeleteBehavior.Restrict);
        }
    }
}
