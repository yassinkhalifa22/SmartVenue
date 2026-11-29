using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using SmartVenue.Business.DTOs.Venue;
using SmartVenue.Business.Interfaces;
using SmartVenue.Business.Interfaces.Services;
using SmartVenue.Business.Services.Venues;

namespace SmartVenue.Web.Controllers.Venue
{
    public class VenueOfferingController : Controller
    {
        private readonly IVenueCatalogService _catalogService;
        private readonly IVenueManagementService _venueManagementService;

        public VenueOfferingController(
            IServiceProvider serviceProvider,
            IVenueCatalogService? catalogService = null,
            IVenueManagementService? venueManagementService = null)
        {
            var dbContext = serviceProvider.GetRequiredService<IAppDbContext>();
            var currentUser = serviceProvider.GetRequiredService<ICurrentUserService>();

            _catalogService = catalogService 
                ?? serviceProvider.GetService<IVenueCatalogService>() 
                ?? new VenueCatalogService(dbContext, currentUser);

            _venueManagementService = venueManagementService 
                ?? serviceProvider.GetService<IVenueManagementService>() 
                ?? new VenueManagementService(dbContext, currentUser);
        }

        // GET: /VenueOffering/Index?venueId=1
        [HttpGet]
        public async Task<IActionResult> Index(int? venueId)
        {
            var targetId = venueId ?? 1;
            var venue = await _venueManagementService.GetVenueByIdAsync(targetId);
            var offerings = await _catalogService.GetVenueOfferingsAsync(targetId);

            ViewBag.Venue = venue;
            ViewBag.VenueId = targetId;

            return View(offerings);
        }

        // POST: /VenueOffering/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(CreateVenueOfferingDto dto)
        {
            if (!ModelState.IsValid)
            {
                TempData["ErrorMessage"] = "Please fill all required fields correctly.";
                return RedirectToAction(nameof(Index), new { venueId = dto.VenueId });
            }

            await _catalogService.AddVenueOfferingAsync(dto);
            TempData["SuccessMessage"] = $"Service '{dto.Name}' added successfully!";
            return RedirectToAction(nameof(Index), new { venueId = dto.VenueId });
        }

        // POST: /VenueOffering/UpdatePrice
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdatePrice(int id, decimal increment = 10m, int venueId = 1)
        {
            var offerings = await _catalogService.GetVenueOfferingsAsync(venueId);
            var target = offerings.FirstOrDefault(o => o.Id == id);

            if (target != null)
            {
                var updateDto = new UpdateVenueOfferingDto
                {
                    Name = target.Name,
                    Description = target.Description,
                    BasePrice = target.BasePrice + increment,
                    IsActive = target.IsActive
                };

                await _catalogService.UpdateVenueOfferingAsync(id, updateDto);
                TempData["SuccessMessage"] = $"Updated price for '{target.Name}' to {updateDto.BasePrice:N0} EGP";
            }

            return RedirectToAction(nameof(Index), new { venueId });
        }

        // POST: /VenueOffering/Delete
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id, int venueId)
        {
            await _catalogService.DeleteVenueOfferingAsync(id);
            TempData["SuccessMessage"] = "Service deleted successfully.";
            return RedirectToAction(nameof(Index), new { venueId });
        }
    }
}
