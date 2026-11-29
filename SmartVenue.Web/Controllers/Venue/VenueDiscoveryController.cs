using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using SmartVenue.Business.DTOs.Venue;
using SmartVenue.Business.Enums;
using SmartVenue.Business.Interfaces;
using SmartVenue.Business.Interfaces.Services;
using SmartVenue.Business.Services.Venues;
using SmartVenue.Web.ViewModels.Venue;

namespace SmartVenue.Web.Controllers.Venue
{
    public class VenueDiscoveryController : Controller
    {
        private readonly IVenueDiscoveryService _discoveryService;
        private readonly IVenueSessionService _sessionService;

        public VenueDiscoveryController(
            IServiceProvider serviceProvider,
            IVenueDiscoveryService? discoveryService = null,
            IVenueSessionService? sessionService = null)
        {
            var dbContext = serviceProvider.GetRequiredService<IAppDbContext>();
            var currentUser = serviceProvider.GetRequiredService<ICurrentUserService>();

            _discoveryService = discoveryService 
                ?? serviceProvider.GetService<IVenueDiscoveryService>() 
                ?? new VenueDiscoveryService(dbContext);

            _sessionService = sessionService 
                ?? serviceProvider.GetService<IVenueSessionService>() 
                ?? new VenueSessionService(dbContext, currentUser);
        }

        // GET: /VenueDiscovery/ or /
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
                // Fallback attempt to get via management service or 404
                return NotFound();
            }

            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            var occurrences = await _sessionService.GetSessionOccurrencesAsync(id, today);

            var vm = new VenueDetailsViewModel
            {
                Venue = venue,
                UpcomingOccurrences = occurrences
            };

            return View(vm);
        }
    }
}
