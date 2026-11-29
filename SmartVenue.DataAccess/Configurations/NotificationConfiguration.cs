using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartVenue.Business.Entities.Notifications;
using System;
using System.Collections.Generic;
using System.Text;

namespace SmartVenue.DataAccess.Configurations
{
    public class NotificationConfiguration
            : IEntityTypeConfiguration<Notification>
    {
        public void Configure(EntityTypeBuilder<Notification> builder)
        {
            builder.HasOne(n => n.User)
                .WithMany()
                .HasForeignKey(n => n.UserId)
                .OnDelete(DeleteBehavior.NoAction);

            builder.Property(n => n.Title)
                .IsRequired()
                .HasMaxLength(200);

            builder.Property(n => n.Message)
                .IsRequired()
                .HasMaxLength(1000);

            builder.Property(n => n.RelatedEntityType)
                .HasMaxLength(100);

            builder.HasIndex(n => new { n.UserId, n.IsRead });
        }
    }
}
