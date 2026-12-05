using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartVenue.Business.DTOs.Venue;
using SmartVenue.Business.Enums;
using SmartVenue.Business.Interfaces.Venues;
using SmartVenue.Web.ViewModels.Venue;
using SmartVenue.Business.Interfaces.Subscriptions;

namespace SmartVenue.Web.Controllers.Venue
{
    [AllowAnonymous]
    public class VenueDiscoveryController : Controller
    {
        private readonly IVenueDiscoveryService _discoveryService;
        private readonly IVenueSessionService _sessionService;
        private readonly ISubscriptionService _subscriptionService;

        public VenueDiscoveryController(
            IVenueDiscoveryService discoveryService,
            IVenueSessionService sessionService,
            ISubscriptionService subscriptionService)
        {
            _discoveryService = discoveryService;
            _sessionService = sessionService;
            _subscriptionService = subscriptionService;
        }

        // GET: /VenueDiscovery/
        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var featured = await _discoveryService.GetAllVenuesAsync();

            var vm = new PublicHomeViewModel
            {
                FeaturedVenues = featured.Take(3).ToList()
            };

            return View(vm);
        }

        // GET: /VenueDiscovery/Explore
        [HttpGet]
        public async Task<IActionResult> Explore(string? what, string? where, string? category)
        {
            VenueType? parsedType = null;
            if (!string.IsNullOrWhiteSpace(category) && category != "All")
            {
                if (category.Contains("Swim", StringComparison.OrdinalIgnoreCase))
                    parsedType = VenueType.SwimmingPool;
                else if (category.Contains("Gym", StringComparison.OrdinalIgnoreCase))
                    parsedType = VenueType.Gym;
                else if (category.Contains("Cinema", StringComparison.OrdinalIgnoreCase))
                    parsedType = VenueType.Cinema;
                else if (category.Contains("Sport", StringComparison.OrdinalIgnoreCase))
                    parsedType = VenueType.SportsClub;
            }

            var searchDto = new VenueSearchDto
            {
                SearchTerm = what,
                City = where,
                VenueType = parsedType,
                PageNumber = 1,
                PageSize = 24
            };

            var venues = await _discoveryService.SearchVenuesAsync(searchDto);

            var vm = new VenueExploreViewModel
            {
                Venues = venues,
                SearchWhat = what,
                SearchWhere = where,
                CategoryFilter = category ?? "All"
            };

            return View(vm);
        }

        // GET: /VenueDiscovery/Details/5
        [HttpGet]
        public async Task<IActionResult> Details(int id)
        {
            var venue = await _discoveryService.GetVenueDetailsAsync(id);
            if (venue == null)
            {
                return NotFound();
            }

            var occurrences = await _sessionService.GetUpcomingOccurrencesAsync(id, 7);
            var subscriptionPlans = await _subscriptionService.GetVenuePlansAsync(id);

            var vm = new VenueDetailsViewModel
            {
                Venue = venue,
                UpcomingOccurrences = occurrences,
                SubscriptionPlans = subscriptionPlans
            };

            return View(vm);
        }
    }
}
