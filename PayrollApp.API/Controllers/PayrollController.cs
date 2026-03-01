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
    public class PayrollController : ControllerBase
    {
        private readonly PayrollProcessingService _payrollService;

        public PayrollController(PayrollProcessingService payrollService)
        {
            _payrollService = payrollService;
        }

        private string UserId => User.FindFirst(ClaimTypes.NameIdentifier)?.Value
                              ?? User.FindFirst("sub")?.Value ?? "";

        /// <summary>
        /// Run payroll for a specific month/year.
        /// </summary>
        [HttpPost("run")]
        public async Task<ActionResult<ApiResponse<List<PayrollRecord>>>> RunPayroll([FromBody] PayrollRunRequest request)
        {
            if (request.Month < 1 || request.Month > 12 || request.Year < 2020)
                return BadRequest(ApiResponse<List<PayrollRecord>>.Fail("Invalid month/year"));

            var result = await _payrollService.RunPayroll(request.Month, request.Year, UserId);
            if (!result.Success)
                return BadRequest(result);
            return Ok(result);
        }

        /// <summary>
        /// Finalize payroll for a specific month/year (lock it).
        /// </summary>
        [HttpPost("finalize")]
        public async Task<ActionResult<ApiResponse<bool>>> FinalizePayroll([FromBody] PayrollRunRequest request)
        {
            var result = await _payrollService.FinalizePayroll(request.Month, request.Year, UserId);
            if (!result.Success)
                return BadRequest(result);
            return Ok(result);
        }

        /// <summary>
        /// Get payroll history, optionally filtered by month/year.
        /// </summary>
        [HttpGet("history")]
        public async Task<ActionResult<ApiResponse<List<PayrollRecord>>>> GetHistory(
            [FromQuery] int? month, [FromQuery] int? year)
        {
            var records = await _payrollService.GetPayrollHistory(UserId, month, year);
            return Ok(ApiResponse<List<PayrollRecord>>.Ok(records));
        }

        /// <summary>
        /// Get payslip for a specific payroll record.
        /// </summary>
        [HttpGet("{id}/payslip")]
        public async Task<ActionResult<ApiResponse<PayslipDto>>> GetPayslip(string id)
        {
            var payslip = await _payrollService.GetPayslip(id, UserId);
            if (payslip == null)
                return NotFound(ApiResponse<PayslipDto>.Fail("Payslip not found"));
            return Ok(ApiResponse<PayslipDto>.Ok(payslip));
        }

        /// <summary>
        /// Get dashboard statistics.
        /// </summary>
        [HttpGet("dashboard")]
        public async Task<ActionResult<ApiResponse<DashboardStats>>> GetDashboard()
        {
            var stats = await _payrollService.GetDashboardStats(UserId);
            return Ok(ApiResponse<DashboardStats>.Ok(stats));
        }
    }
}
