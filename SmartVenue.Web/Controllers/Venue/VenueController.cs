using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartVenue.Business.Constants;
using SmartVenue.Business.DTOs.Venue;
using SmartVenue.Business.Interfaces;
using SmartVenue.Business.Interfaces.Venues;
using SmartVenue.Web.ViewModels.Venue;

namespace SmartVenue.Web.Controllers.Venue
{
    [Authorize(Roles = AppRoles.VenueOwner)]
    public class VenueController : Controller
    {
        private readonly IVenueManagementService _venueManagementService;
        private readonly IVenueCatalogService _catalogService;
        private readonly IVenueSessionService _sessionService;
        private readonly ICurrentUserService _currentUser;

        public VenueController(
            IVenueManagementService venueManagementService,
            IVenueCatalogService catalogService,
            IVenueSessionService sessionService,
            ICurrentUserService currentUser)
        {
            _venueManagementService = venueManagementService;
            _catalogService = catalogService;
            _sessionService = sessionService;
            _currentUser = currentUser;
        }

        private async Task<(VenueDetailsDto? Venue, List<VenueDto> OwnerVenues, IActionResult? ErrorResult)> ResolveOwnerVenueAsync(int? venueId)
        {
            var ownerId = _currentUser.UserId;
            if (ownerId is null)
                return (null, new(), Unauthorized());

            var ownerVenues = await _venueManagementService.GetVenuesByOwnerAsync(ownerId.Value);
            if (ownerVenues.Count == 0)
                return (null, ownerVenues, null);

            var targetId = venueId ?? ownerVenues[0].Id;
            var venue = await _venueManagementService.GetVenueByIdAsync(targetId);
            if (venue == null)
                return (null, ownerVenues, NotFound());

            if (venue.OwnerId != ownerId.Value)
                return (null, ownerVenues, Forbid());

            return (venue, ownerVenues, null);
        }

        // GET: /Venue/ or /Venue/Index
        [HttpGet]
        public async Task<IActionResult> Index(int? venueId)
        {
            var (venue, ownerVenues, error) = await ResolveOwnerVenueAsync(venueId);
            if (error != null) return error;

            if (venue == null)
            {
                return View(new OwnerDashboardViewModel
                {
                    ActiveTab = "Dashboard",
                    OwnerVenues = ownerVenues
                });
            }

            var offerings = await _catalogService.GetVenueOfferingsAsync(venue.Id);
            var sessions = await _sessionService.GetVenueSessionsAsync(venue.Id);
            var occurrences = await _sessionService.GetUpcomingOccurrencesAsync(venue.Id, 7);
            var stats = await _venueManagementService.GetVenueDashboardStatsAsync(venue.Id);

            var vm = new OwnerDashboardViewModel
            {
                ActiveTab = "Dashboard",
                Venue = venue,
                OwnerVenues = ownerVenues,
                Offerings = offerings,
                Sessions = sessions,
                UpcomingSessions = occurrences,
                Capacity = venue.TotalCapacity,
                InsideNow = stats.InsideNow,
                VisitorsToday = stats.VisitorsToday,
                BookingsToday = stats.BookingsToday,
                RevenueToday = stats.RevenueToday
            };

            return View(vm);
        }

        // GET: /Venue/Profile
        [HttpGet]
        public async Task<IActionResult> Profile(int? venueId)
        {
            var (venue, ownerVenues, error) = await ResolveOwnerVenueAsync(venueId);
            if (error != null) return error;
            if (venue == null) return RedirectToAction(nameof(Index));

            var policy = await _venueManagementService.GetVenuePolicyAsync(venue.Id);

            var vm = new VenueProfileEditViewModel
            {
                VenueId = venue.Id,
                Name = venue.Name,
                Description = venue.Description,
                VenueType = venue.VenueType,
                Status = venue.Status,
                Address = venue.Address,
                City = venue.City,
                TotalCapacity = venue.TotalCapacity,
                CancellationCutoffMinutes = policy?.CancellationCutoffMinutes ?? 60,
                MaxPartySize = policy?.MaxPartySize ?? 10
            };

            ViewBag.Venue = venue;
            ViewBag.OwnerVenues = ownerVenues;
            return View(vm);
        }

        // POST: /Venue/UpdateProfile
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateProfile(VenueProfileEditViewModel model)
        {
            var (venue, ownerVenues, error) = await ResolveOwnerVenueAsync(model.VenueId);
            if (error != null) return error;
            if (venue == null) return NotFound();

            if (!ModelState.IsValid)
            {
                ViewBag.Venue = venue;
                ViewBag.OwnerVenues = ownerVenues;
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
                Status = venue.Status,
                IsContracted = venue.IsContracted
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

        // POST: /Venue/Publish
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Publish(int venueId)
        {
            var ownerId = _currentUser.UserId;
            if (ownerId is null) return Unauthorized();

            var published = await _venueManagementService.PublishVenueAsync(venueId, ownerId.Value);
            if (!published)
                return Forbid();

            TempData["SuccessMessage"] = "Your venue is now Published and visible to all customers!";
            return RedirectToAction(nameof(Profile), new { venueId });
        }

        // POST: /Venue/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(CreateVenueDto dto)
        {
            var ownerId = _currentUser.UserId;
            if (ownerId is null) return Unauthorized();

            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            dto.OwnerId = ownerId.Value;
            var created = await _venueManagementService.CreateVenueAsync(dto);
            TempData["SuccessMessage"] = $"Venue '{created.Name}' created successfully!";
            return RedirectToAction(nameof(Index), new { venueId = created.Id });
        }

        // POST: /Venue/AddImage
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AddImage(int venueId, VenueImageDto dto)
        {
            var (venue, _, error) = await ResolveOwnerVenueAsync(venueId);
            if (error != null) return error;
            if (venue == null) return NotFound();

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
            var (venue, _, error) = await ResolveOwnerVenueAsync(venueId);
            if (error != null) return error;
            if (venue == null) return NotFound();

            await _venueManagementService.RemoveVenueImageAsync(imageId);
            TempData["SuccessMessage"] = "Image removed successfully!";
            return RedirectToAction(nameof(Profile), new { venueId });
        }

        // GET: /Venue/Services
        [HttpGet]
        public async Task<IActionResult> Services(int? venueId)
        {
            var (venue, ownerVenues, error) = await ResolveOwnerVenueAsync(venueId);
            if (error != null) return error;
            if (venue == null) return RedirectToAction(nameof(Index));

            var offerings = await _catalogService.GetVenueOfferingsAsync(venue.Id);

            ViewBag.Venue = venue;
            ViewBag.VenueId = venue.Id;
            ViewBag.OwnerVenues = ownerVenues;

            return View(offerings);
        }

        // GET: /Venue/Sessions
        [HttpGet]
        public async Task<IActionResult> Sessions(int? venueId)
        {
            var (venue, ownerVenues, error) = await ResolveOwnerVenueAsync(venueId);
            if (error != null) return error;
            if (venue == null) return RedirectToAction(nameof(Index));

            var sessions = await _sessionService.GetVenueSessionsAsync(venue.Id);
            var offerings = await _catalogService.GetVenueOfferingsAsync(venue.Id);
            var occurrences = await _sessionService.GetUpcomingOccurrencesAsync(venue.Id, 7);

            ViewBag.Venue = venue;
            ViewBag.VenueId = venue.Id;
            ViewBag.OwnerVenues = ownerVenues;
            ViewBag.Offerings = offerings;
            ViewBag.Occurrences = occurrences;

            return View(sessions);
        }
    }
}
