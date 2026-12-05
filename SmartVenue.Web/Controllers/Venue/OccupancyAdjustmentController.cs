
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartVenue.Business.Constants;
using SmartVenue.Business.DTOs.Occupancy;
using SmartVenue.Business.Interfaces.Venues;
using SmartVenue.Web.Extensions;

namespace SmartVenue.Web.Controllers.Venue
{
    [Authorize(Policy = Policies.VenueStaff)]
    public class OccupancyAdjustmentController : Controller
    {
        private readonly IOccupancyAdjustmentService _adjustmentService;

        public OccupancyAdjustmentController(
            IOccupancyAdjustmentService adjustmentService)
        {
            _adjustmentService = adjustmentService;
        }

        [HttpGet]
        public IActionResult Create(int venueId)
        {
            if (venueId <= 0)
                return BadRequest();

            var model = new AdjustOccupancyDto
            {
                VenueId = venueId
            };

            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(AdjustOccupancyDto dto)
        {
            if (!ModelState.IsValid)
                return View(dto);

            try
            {
                await _adjustmentService.AdjustOccupancyAsync(dto);

                TempData["SuccessMessage"] = "Occupancy adjusted successfully.";

                return RedirectToAction(
                    "Create",
                    "OccupancyAdjustment",
                    new { venueId = dto.VenueId });
            }
            catch (UnauthorizedAccessException)
            {
                return Forbid();
            }
            catch (InvalidOperationException ex)
            {
                ModelState.AddModelError(string.Empty, ex.Message);
                return View(dto);
            }
            catch (ArgumentException ex)
            {
                ModelState.AddModelError(string.Empty, ex.Message);
                return View(dto);
            }
        }
    }
}
