using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using SmartVenue.Business.DTOs.Venue;
using SmartVenue.Business.Interfaces;
using SmartVenue.Business.Interfaces.Services;
using SmartVenue.Business.Services.Venues;
using SmartVenue.Web.ViewModels.Venue;

namespace SmartVenue.Web.Controllers.Venue
{
    public class VenueController : Controller
    {
        private readonly IVenueManagementService _venueManagementService;
        private readonly IVenueCatalogService _catalogService;
        private readonly IVenueSessionService _sessionService;

        public VenueController(
            IServiceProvider serviceProvider,
            IVenueManagementService? venueManagementService = null,
            IVenueCatalogService? catalogService = null,
            IVenueSessionService? sessionService = null)
        {
            var dbContext = serviceProvider.GetRequiredService<IAppDbContext>();
            var currentUser = serviceProvider.GetRequiredService<ICurrentUserService>();

            _venueManagementService = venueManagementService 
                ?? serviceProvider.GetService<IVenueManagementService>() 
                ?? new VenueManagementService(dbContext, currentUser);

            _catalogService = catalogService 
                ?? serviceProvider.GetService<IVenueCatalogService>() 
                ?? new VenueCatalogService(dbContext, currentUser);

            _sessionService = sessionService 
                ?? serviceProvider.GetService<IVenueSessionService>() 
                ?? new VenueSessionService(dbContext, currentUser);
        }

        // GET: /Venue/ or /Venue/Index
        [HttpGet]
        public async Task<IActionResult> Index(int? venueId)
        {
            var targetId = venueId ?? 1;
            var venue = await _venueManagementService.GetVenueByIdAsync(targetId);

            if (venue == null)
            {
                // Create a sample draft venue if none exists so dashboard always works gracefully
                var created = await _venueManagementService.CreateVenueAsync(new CreateVenueDto
                {
                    Name = "Olympic Aquatic Center",
                    Description = "Olympic-size 50m pool, heated training pool, and modern recovery suites.",
                    VenueType = Business.Enums.VenueType.SwimmingPool,
                    Address = "14 El-Nasser St, New Cairo",
                    City = "Cairo",
                    TotalCapacity = 60,
                    OwnerId = 1
                });
                targetId = created.Id;
                venue = await _venueManagementService.GetVenueByIdAsync(targetId);
            }

            var offerings = await _catalogService.GetVenueOfferingsAsync(targetId);
            var sessions = await _sessionService.GetVenueSessionsAsync(targetId);
            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            var occurrences = await _sessionService.GetSessionOccurrencesAsync(targetId, today);

            var vm = new OwnerDashboardViewModel
            {
                ActiveTab = "Dashboard",
                Venue = venue,
                Offerings = offerings,
                Sessions = sessions,
                UpcomingSessions = occurrences,
                Capacity = venue?.TotalCapacity ?? 60,
                InsideNow = 18,
                VisitorsToday = 84,
                BookingsToday = 32,
                RevenueToday = 4850m
            };

            return View(vm);
        }

        // GET: /Venue/Profile
        [HttpGet]
        public async Task<IActionResult> Profile(int? venueId)
        {
            var targetId = venueId ?? 1;
            var venue = await _venueManagementService.GetVenueByIdAsync(targetId);

            if (venue == null)
            {
                return RedirectToAction(nameof(Index));
            }

            var policy = await _venueManagementService.GetVenuePolicyAsync(targetId);

            var vm = new VenueProfileEditViewModel
            {
                VenueId = venue.Id,
                Name = venue.Name,
                Description = venue.Description,
                VenueType = venue.VenueType,
                Address = venue.Address,
                City = venue.City,
                TotalCapacity = venue.TotalCapacity,
                CancellationCutoffMinutes = policy?.CancellationCutoffMinutes ?? 60,
                MaxPartySize = policy?.MaxPartySize ?? 10
            };

            ViewBag.Venue = venue;
            return View(vm);
        }

        // POST: /Venue/UpdateProfile
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateProfile(VenueProfileEditViewModel model)
        {
            if (!ModelState.IsValid)
            {
                var venue = await _venueManagementService.GetVenueByIdAsync(model.VenueId);
                ViewBag.Venue = venue;
                return View("Profile", model);
            }

            var updateDto = new UpdateVenueDto
            {
                Name = model.Name,
                Description = model.Description,
                VenueType = model.VenueType,
                Address = model.Address,
                City = model.City,
                TotalCapacity = model.TotalCapacity,
                Status = Business.Enums.VenueStatus.Published,
                IsContracted = true
            };

            await _venueManagementService.UpdateVenueAsync(model.VenueId, updateDto);

            var policyDto = new VenuePolicyDto
            {
                VenueId = model.VenueId,
                CancellationCutoffMinutes = model.CancellationCutoffMinutes,
                MaxPartySize = model.MaxPartySize
            };

            await _venueManagementService.UpdateVenuePolicyAsync(model.VenueId, policyDto);

            TempData["SuccessMessage"] = "Venue profile and policy updated successfully!";
            return RedirectToAction(nameof(Profile), new { venueId = model.VenueId });
        }

        // POST: /Venue/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(CreateVenueDto dto)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            var created = await _venueManagementService.CreateVenueAsync(dto);
            TempData["SuccessMessage"] = $"Venue '{created.Name}' created successfully!";
            return RedirectToAction(nameof(Index), new { venueId = created.Id });
        }

        // POST: /Venue/AddImage
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AddImage(int venueId, VenueImageDto dto)
        {
            if (!ModelState.IsValid)
            {
                TempData["ErrorMessage"] = "Invalid image details.";
                return RedirectToAction(nameof(Profile), new { venueId });
            }

            await _venueManagementService.AddVenueImageAsync(venueId, dto);
            TempData["SuccessMessage"] = "Image added successfully!";
            return RedirectToAction(nameof(Profile), new { venueId });
        }

        // POST: /Venue/RemoveImage
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RemoveImage(int imageId, int venueId)
        {
            await _venueManagementService.RemoveVenueImageAsync(imageId);
            TempData["SuccessMessage"] = "Image removed successfully!";
            return RedirectToAction(nameof(Profile), new { venueId });
        }

        // GET: /Venue/Services
        [HttpGet]
        public async Task<IActionResult> Services(int? venueId)
        {
            var targetId = venueId ?? 1;
            var venue = await _venueManagementService.GetVenueByIdAsync(targetId);
            var offerings = await _catalogService.GetVenueOfferingsAsync(targetId);

            ViewBag.Venue = venue;
            ViewBag.VenueId = targetId;

            return View(offerings);
        }

        // GET: /Venue/Sessions
        [HttpGet]
        public async Task<IActionResult> Sessions(int? venueId)
        {
            var targetId = venueId ?? 1;
            var venue = await _venueManagementService.GetVenueByIdAsync(targetId);
            var sessions = await _sessionService.GetVenueSessionsAsync(targetId);
            var offerings = await _catalogService.GetVenueOfferingsAsync(targetId);

            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            var occurrences = await _sessionService.GetSessionOccurrencesAsync(targetId, today);

            ViewBag.Venue = venue;
            ViewBag.VenueId = targetId;
            ViewBag.Offerings = offerings;
            ViewBag.Occurrences = occurrences;

            return View(sessions);
        }
    }
}
