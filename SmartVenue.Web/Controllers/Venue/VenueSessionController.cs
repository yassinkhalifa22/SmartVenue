using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using SmartVenue.Business.DTOs.Venue;
using SmartVenue.Business.Interfaces;
using SmartVenue.Business.Interfaces.Services;
using SmartVenue.Business.Services.Venues;

namespace SmartVenue.Web.Controllers.Venue
{
    public class VenueSessionController : Controller
    {
        private readonly IVenueSessionService _sessionService;
        private readonly IVenueCatalogService _catalogService;
        private readonly IVenueManagementService _venueManagementService;

        public VenueSessionController(
            IServiceProvider serviceProvider,
            IVenueSessionService? sessionService = null,
            IVenueCatalogService? catalogService = null,
            IVenueManagementService? venueManagementService = null)
        {
            var dbContext = serviceProvider.GetRequiredService<IAppDbContext>();
            var currentUser = serviceProvider.GetRequiredService<ICurrentUserService>();

            _sessionService = sessionService 
                ?? serviceProvider.GetService<IVenueSessionService>() 
                ?? new VenueSessionService(dbContext, currentUser);

            _catalogService = catalogService 
                ?? serviceProvider.GetService<IVenueCatalogService>() 
                ?? new VenueCatalogService(dbContext, currentUser);

            _venueManagementService = venueManagementService 
                ?? serviceProvider.GetService<IVenueManagementService>() 
                ?? new VenueManagementService(dbContext, currentUser);
        }

        // GET: /VenueSession/Index?venueId=1
        [HttpGet]
        public async Task<IActionResult> Index(int? venueId)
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

        // POST: /VenueSession/Create (From New Session modal)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(CreateVenueSessionDto dto)
        {
            if (!ModelState.IsValid)
            {
                TempData["ErrorMessage"] = "Please complete the session form with valid data.";
                return RedirectToAction(nameof(Index), new { venueId = dto.VenueId });
            }

            var created = await _sessionService.CreateVenueSessionAsync(dto);

            // Automatically generate occurrences for the upcoming 7 days
            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            await _sessionService.CreateSessionOccurrenceAsync(created.Id, today, today.AddDays(7));

            TempData["SuccessMessage"] = $"Session '{created.Name}' created and scheduled for next 7 days!";
            return RedirectToAction(nameof(Index), new { venueId = dto.VenueId });
        }

        // POST: /VenueSession/GenerateOccurrences
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> GenerateOccurrences(int sessionId, int daysAhead = 7, int venueId = 1)
        {
            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            var endDate = today.AddDays(Math.Max(1, daysAhead));

            var result = await _sessionService.CreateSessionOccurrenceAsync(sessionId, today, endDate);
            TempData["SuccessMessage"] = $"Generated {result.Count} session occurrences!";
            return RedirectToAction(nameof(Index), new { venueId });
        }

        // POST: /VenueSession/AddTicketType
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AddTicketType(CreateSessionTicketTypeDto dto, int venueId)
        {
            if (!ModelState.IsValid)
            {
                TempData["ErrorMessage"] = "Invalid ticket type details.";
                return RedirectToAction(nameof(Index), new { venueId });
            }

            await _sessionService.AddSessionTicketTypeAsync(dto);
            TempData["SuccessMessage"] = $"Ticket type '{dto.Name}' added successfully!";
            return RedirectToAction(nameof(Index), new { venueId });
        }

        // POST: /VenueSession/Delete
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id, int venueId)
        {
            await _sessionService.DeleteVenueSessionAsync(id);
            TempData["SuccessMessage"] = "Session deleted successfully.";
            return RedirectToAction(nameof(Index), new { venueId });
        }
    }
}
