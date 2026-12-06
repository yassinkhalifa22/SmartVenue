
using System.Collections.Generic;
using System.Threading.Tasks;
using SmartVenue.Business.DTOs.VenueEmployee;

namespace SmartVenue.Business.Interfaces.Venues
{
    public interface IVenueEmployeeService
    {
        // Add a new employee to a venue
        Task<VenueEmployeeDto> AddEmployeeAsync(CreateVenueEmployeeDto dto);

        // Get all employees for a specific venue
        Task<List<VenueEmployeeDto>> GetVenueEmployeesAsync(int venueId);

        // Get employee details
        Task<VenueEmployeeDto?> GetEmployeeByIdAsync(int employeeId);

        // Update employee permissions and status
        Task<VenueEmployeeDto?> UpdateEmployeeAsync(
            int employeeId,
            UpdateVenueEmployeeDto dto);

        // Deactivate an employee
        Task<bool> DeactivateEmployeeAsync(int employeeId);

        // Check whether an employee has a specific permission
        Task<bool> HasPermissionAsync(
            int userId,
            int venueId,
            string permission);
    }
}
