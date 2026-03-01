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
    public class GosiController : ControllerBase
    {
        private readonly GosiCalculationService _gosiService;
        private readonly SupabaseService _supabase;

        public GosiController(GosiCalculationService gosiService, SupabaseService supabase)
        {
            _gosiService = gosiService;
            _supabase = supabase;
        }

        private string UserId => User.FindFirst(ClaimTypes.NameIdentifier)?.Value
                              ?? User.FindFirst("sub")?.Value ?? "";

        /// <summary>
        /// Quick GOSI calculator (no employee lookup needed).
        /// </summary>
        [HttpPost("calculate")]
        [AllowAnonymous]
        public ActionResult<ApiResponse<GosiContribution>> Calculate([FromBody] GosiCalculateRequest request)
        {
            if (request.BasicSalary <= 0)
                return BadRequest(ApiResponse<GosiContribution>.Fail("Basic salary must be greater than 0"));

            var result = _gosiService.QuickCalculate(
                request.BasicSalary,
                request.HousingAllowance,
                request.Nationality ?? "Saudi");

            return Ok(ApiResponse<GosiContribution>.Ok(result));
        }

        /// <summary>
        /// Calculate GOSI for a specific employee.
        /// </summary>
        [HttpPost("calculate/{employeeId}")]
        public async Task<ActionResult<ApiResponse<GosiContribution>>> CalculateForEmployee(string employeeId)
        {
            var employee = await _supabase.GetById<Employee>("employees", employeeId);
            if (employee == null)
                return NotFound(ApiResponse<GosiContribution>.Fail("Employee not found"));

            var result = _gosiService.Calculate(employee);
            return Ok(ApiResponse<GosiContribution>.Ok(result));
        }

        /// <summary>
        /// Generate GOSI report for all employees (bulk calculation).
        /// </summary>
        [HttpGet("report")]
        public async Task<ActionResult<ApiResponse<GosiReportSummary>>> GetReport(
            [FromQuery] int? month, [FromQuery] int? year)
        {
            var m = month ?? DateTime.UtcNow.Month;
            var y = year ?? DateTime.UtcNow.Year;

            var employees = await _supabase.GetAll<Employee>("employees", UserId, "is_active=eq.true");
            if (!employees.Any())
                return Ok(ApiResponse<GosiReportSummary>.Fail("No active employees found"));

            var report = _gosiService.CalculateBulk(employees, m, y);
            return Ok(ApiResponse<GosiReportSummary>.Ok(report));
        }
    }

    // ── Request Models ──────────────────────────────────────

    public class GosiCalculateRequest
    {
        public decimal BasicSalary { get; set; }
        public decimal HousingAllowance { get; set; }
        public string? Nationality { get; set; }
    }
}
