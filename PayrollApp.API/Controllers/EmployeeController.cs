using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PayrollApp.API.Models;
using PayrollApp.API.Services;
using System.Security.Claims;

namespace PayrollApp.API.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class EmployeeController : ControllerBase
    {
        private readonly SupabaseService _supabase;

        public EmployeeController(SupabaseService supabase)
        {
            _supabase = supabase;
        }

        private string UserId => User.FindFirst(ClaimTypes.NameIdentifier)?.Value
                              ?? User.FindFirst("sub")?.Value ?? "";

        /// <summary>
        /// Get all employees for the current user.
        /// </summary>
        [HttpGet]
        public async Task<ActionResult<ApiResponse<List<Employee>>>> GetAll()
        {
            var employees = await _supabase.GetAll<Employee>("employees", UserId);
            return Ok(ApiResponse<List<Employee>>.Ok(employees));
        }

        /// <summary>
        /// Get a single employee by ID.
        /// </summary>
        [HttpGet("{id}")]
        public async Task<ActionResult<ApiResponse<Employee>>> GetById(string id)
        {
            var employee = await _supabase.GetById<Employee>("employees", id);
            if (employee == null)
                return NotFound(ApiResponse<Employee>.Fail("Employee not found"));
            return Ok(ApiResponse<Employee>.Ok(employee));
        }

        /// <summary>
        /// Create a new employee.
        /// </summary>
        [HttpPost]
        public async Task<ActionResult<ApiResponse<Employee>>> Create([FromBody] Employee employee)
        {
            employee.UserId = UserId;
            employee.CreatedAt = DateTime.UtcNow;
            var created = await _supabase.Insert("employees", employee);
            if (created == null)
                return BadRequest(ApiResponse<Employee>.Fail("Failed to create employee"));
            return Ok(ApiResponse<Employee>.Ok(created, "Employee created successfully"));
        }

        /// <summary>
        /// Update an existing employee.
        /// </summary>
        [HttpPut("{id}")]
        public async Task<ActionResult<ApiResponse<Employee>>> Update(string id, [FromBody] Employee employee)
        {
            employee.UserId = UserId;
            var updated = await _supabase.Update("employees", id, employee);
            if (updated == null)
                return BadRequest(ApiResponse<Employee>.Fail("Failed to update employee"));
            return Ok(ApiResponse<Employee>.Ok(updated, "Employee updated successfully"));
        }

        /// <summary>
        /// Delete an employee.
        /// </summary>
        [HttpDelete("{id}")]
        public async Task<ActionResult<ApiResponse<bool>>> Delete(string id)
        {
            var success = await _supabase.Delete("employees", id);
            if (!success)
                return BadRequest(ApiResponse<bool>.Fail("Failed to delete employee"));
            return Ok(ApiResponse<bool>.Ok(true, "Employee deleted successfully"));
        }
    }
}
