using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartVenue.Business.Entities.Venues;

namespace SmartVenue.DataAccess.Configurations.Venues
{
    public class VenueConfiguration : IEntityTypeConfiguration<Venue>
    {
        public void Configure(EntityTypeBuilder<Venue> builder)
        {
            builder.HasKey(v => v.Id);

            builder.Property(v => v.Name)
                .IsRequired()
                .HasMaxLength(100);

            builder.Property(v => v.Description)
                .HasMaxLength(1000);

            builder.Property(v => v.Address)
                .IsRequired()
                .HasMaxLength(250);

            builder.Property(v => v.City)
                .IsRequired()
                .HasMaxLength(100);

            builder.HasOne(v => v.Owner)
                .WithMany()
                .HasForeignKey(v => v.OwnerId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne(v => v.Policy)
                .WithOne(p => p.Venue)
                .HasForeignKey<VenuePolicy>(p => p.VenueId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasMany(v => v.Images)
                .WithOne(i => i.Venue)
                .HasForeignKey(i => i.VenueId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasMany(v => v.Offerings)
                .WithOne(o => o.Venue)
                .HasForeignKey(o => o.VenueId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasMany(v => v.Sessions)
                .WithOne(s => s.Venue)
                .HasForeignKey(s => s.VenueId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasMany(v => v.Occurrences)
                .WithOne(o => o.Venue)
                .HasForeignKey(o => o.VenueId)
                .OnDelete(DeleteBehavior.Restrict);
        }
    }
}
