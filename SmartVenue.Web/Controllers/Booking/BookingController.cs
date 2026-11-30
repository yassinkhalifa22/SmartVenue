
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using SmartVenue.Business.DTOs.Booking;
using SmartVenue.Business.Interfaces.Booking;
using SmartVenue.Business.Entities.Identity;

namespace SmartVenue.Controllers.Booking
{
    [Authorize]
    [AutoValidateAntiforgeryToken]
    [Route("Booking")]
    public class BookingController : Controller
    {
        private readonly IBookingService _bookingService;
        private readonly UserManager<ApplicationUser> _userManager;

        public BookingController(
            IBookingService bookingService,
            UserManager<ApplicationUser> userManager)
        {
            _bookingService = bookingService;
            _userManager = userManager;
        }

        [HttpGet("Details/{id}")]
        public async Task<IActionResult> Details(int id)
        {
            var user = await _userManager.GetUserAsync(User);

            if (user == null)
                return Unauthorized();

            var bookings = await _bookingService
                .GetCustomerBookingsAsync(user.Id);

            var booking = bookings.FirstOrDefault(b => b.BookingId == id);

            if (booking == null)
                return NotFound();

            return View(booking);
        }

        [HttpGet("MyBookings")]
        public async Task<IActionResult> MyBookings()
        {
            var user = await _userManager.GetUserAsync(User);

            if (user == null)
                return Unauthorized();

            var bookings = await _bookingService
                .GetCustomerBookingsAsync(user.Id);

            return View(bookings);
        }

        [HttpGet("AvailableCapacity")]
        public async Task<IActionResult> AvailableCapacity(
            [FromQuery] int sessionOccurrenceId)
        {
            var capacity = await _bookingService
                .GetAvailableCapacityAsync(sessionOccurrenceId);

            return Ok(new
            {
                AvailableCapacity = capacity
            });
        }

        [HttpPost("Create")]
        public async Task<IActionResult> Create(
            [FromBody] CreateBookingDto dto)
        {
            var user = await _userManager.GetUserAsync(User);

            if (user == null)
                return Unauthorized();

            try
            {
                var booking = await _bookingService
                    .CreateBookingAsync(user.Id, dto);

                return Ok(booking);
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new
                {
                    Message = ex.Message
                });
            }
        }


        [HttpPost("Cancel/{id}")]
        public async Task<IActionResult> Cancel(int id)
        {
            var user = await _userManager.GetUserAsync(User);

            if (user == null)
                return Unauthorized();

            var result = await _bookingService
                .CancelBookingAsync(id, user.Id);

            if (!result)
            {
                TempData["BookingError"] = "Booking cannot be cancelled.";
                return RedirectToAction(nameof(MyBookings));
            }

            TempData["BookingSuccess"] = "Booking cancelled successfully.";

            return RedirectToAction(nameof(MyBookings));
        }

    }
}
