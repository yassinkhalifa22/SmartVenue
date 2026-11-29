using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using SmartVenue.Business.Constants;
using SmartVenue.Business.Entities.Identity;
using SmartVenue.Business.Entities.Venues;
using SmartVenue.Business.Enums;
using SmartVenue.DataAccess.Context;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Text;

namespace SmartVenue.DataAccess.Seed
{
    public static class DataSeeder
    {
        public const string DemoPassword = "Demo@12345";

        public static async Task SeedAsync(IServiceProvider services)
        {
            using var scope = services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<SmartVenueDbContext>();
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<int>>>();

            foreach (var role in AppRoles.All)
                if (!await roles.RoleExistsAsync(role))
                    await roles.CreateAsync(new IdentityRole<int>(role));

            var admin = await EnsureUserAsync(users, "admin@smartvenue.local", "Platform Admin", AppRoles.PlatformAdmin);
            var owner = await EnsureUserAsync(users, "owner@smartvenue.local", "Demo Venue Owner", AppRoles.VenueOwner);
            var employee = await EnsureUserAsync(users, "employee@smartvenue.local", "Demo Employee", AppRoles.VenueEmployee);
            await EnsureUserAsync(users, "customer@smartvenue.local", "Demo Customer", AppRoles.Customer);

            if (await db.Venues.AnyAsync())
                return;

            var pool = BuildVenue(owner.Id, "Blue Wave Swimming Pool", VenueType.SwimmingPool,
                "Olympic-size indoor pool with family hours.", "12 Nile Corniche", "Cairo", 60);
            var cinema = BuildVenue(owner.Id, "Star Cinema", VenueType.Cinema,
                "Single-screen cinema with evening shows.", "5 Tahrir Square", "Cairo", 80);

            var swim = new VenueOffering { Name = "Open Swim", BasePrice = 100, Description = "Access to the main pool." };
            var movie = new VenueOffering { Name = "Movie Night", BasePrice = 120, Description = "One screening." };
            pool.Offerings.Add(swim);
            cinema.Offerings.Add(movie);

            var morning = BuildSession(pool, swim, "Morning Swim", new TimeOnly(9, 0), new TimeOnly(11, 0), 30,
                ("Adult", 100m), ("Child", 50m));
            var evening = BuildSession(pool, swim, "Evening Swim", new TimeOnly(17, 0), new TimeOnly(19, 0), 30,
                ("Adult", 100m), ("Child", 50m));
            var show = BuildSession(cinema, movie, "Night Show", new TimeOnly(20, 0), new TimeOnly(22, 30), 80,
                ("Standard", 120m), ("VIP", 200m));

            db.Venues.AddRange(pool, cinema);
            await db.SaveChangesAsync();

            // Occurrences for the next 7 days (unique per session + StartAt).
            var today = DateTime.UtcNow.Date;
            foreach (var session in new[] { morning, evening, show })
            {
                for (var d = 0; d < 7; d++)
                {
                    var date = today.AddDays(d);
                    var flag = (WeekDays)(1 << (int)date.DayOfWeek);
                    if (!session.DaysOfWeek.HasFlag(flag)) continue;

                    db.SessionOccurrences.Add(new SessionOccurrence
                    {
                        VenueId = session.VenueId,
                        VenueSessionId = session.Id,
                        StartAt = date + session.StartTime.ToTimeSpan(),
                        EndAt = date + session.EndTime.ToTimeSpan(),
                        Capacity = session.DefaultCapacity,
                        Status = SessionOccurrenceStatus.Open
                    });
                }
            }

            db.VenueEmployees.Add(new VenueEmployee { UserId = employee.Id, VenueId = pool.Id, IsActive = true });
            await db.SaveChangesAsync();
        }

        private static Venue BuildVenue(int ownerId, string name, VenueType type,
            string description, string address, string city, int capacity) => new()
            {
                OwnerId = ownerId,
                Name = name,
                VenueType = type,
                Description = description,
                Address = address,
                City = city,
                TotalCapacity = capacity,
                Status = VenueStatus.Published,
                IsContracted = true,
                Policy = new VenuePolicy { CancellationCutoffMinutes = 60, MaxPartySize = 10 }
            };

        private static VenueSession BuildSession(Venue venue, VenueOffering offering, string name,
            TimeOnly start, TimeOnly end, int capacity, params (string Name, decimal Price)[] tickets)
        {
            var session = new VenueSession
            {
                Name = name,
                VenueOffering = offering,
                StartTime = start,
                EndTime = end,
                DaysOfWeek = WeekDays.All,
                DefaultCapacity = capacity,
                IsActive = true
            };
            foreach (var t in tickets)
                session.TicketTypes.Add(new SessionTicketType { Name = t.Name, Price = t.Price });

            venue.Sessions.Add(session);
            return session;
        }

        private static async Task<ApplicationUser> EnsureUserAsync(
            UserManager<ApplicationUser> users, string email, string fullName, string role)
        {
            var user = await users.FindByEmailAsync(email);
            if (user is null)
            {
                user = new ApplicationUser
                {
                    UserName = email,
                    Email = email,
                    EmailConfirmed = true,
                    FullName = fullName,
                    IsActive = true
                };
                var created = await users.CreateAsync(user, DemoPassword);
                if (!created.Succeeded)
                    throw new InvalidOperationException(
                        $"Seeding {email} failed: {string.Join("; ", created.Errors.Select(e => e.Description))}");
            }

            if (!await users.IsInRoleAsync(user, role))
                await users.AddToRoleAsync(user, role);

            return user;
        }
    }
}
