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
    public class IntegrationController : ControllerBase
    {
        private readonly BusinessCentralService _bcService;
        private readonly D365FinOpsService _d365Service;
        private readonly PayrollProcessingService _payrollService;
        private readonly SupabaseService _supabase;

        public IntegrationController(
            BusinessCentralService bcService,
            D365FinOpsService d365Service,
            PayrollProcessingService payrollService,
            SupabaseService supabase)
        {
            _bcService = bcService;
            _d365Service = d365Service;
            _payrollService = payrollService;
            _supabase = supabase;
        }

        private string UserId => User.FindFirst(ClaimTypes.NameIdentifier)?.Value
                              ?? User.FindFirst("sub")?.Value ?? "";

        // ── Business Central ────────────────────────────────

        /// <summary>
        /// Sync employees FROM Business Central.
        /// </summary>
        [HttpPost("bc/sync-employees")]
        public async Task<ActionResult<ApiResponse<BcSyncResult>>> SyncBCEmployees()
        {
            var result = await _bcService.SyncEmployeesFromBC(UserId);
            return Ok(ApiResponse<BcSyncResult>.Ok(result, result.Message));
        }

        /// <summary>
        /// Push payroll journals TO Business Central.
        /// </summary>
        [HttpPost("bc/push-payroll")]
        public async Task<ActionResult<ApiResponse<BcSyncResult>>> PushBCPayroll([FromBody] PayrollRunRequest request)
        {
            var records = await _payrollService.GetPayrollHistory(UserId, request.Month, request.Year);
            if (!records.Any())
                return BadRequest(ApiResponse<BcSyncResult>.Fail("No payroll records found for this period"));

            var result = await _bcService.PostPayrollJournals(records, UserId);
            return Ok(ApiResponse<BcSyncResult>.Ok(result, result.Message));
        }

        /// <summary>
        /// Push STAGING inputs TO Business Central.
        /// </summary>
        [HttpPost("bc/push-staging")]
        public async Task<ActionResult<ApiResponse<BcSyncResult>>> PushBCStaging()
        {
            // Fetch all staging records
            var inputs = await _supabase.GetAll<PayrollInputBC>("payroll_bc_inputs", UserId);
            if (!inputs.Any())
                return BadRequest(ApiResponse<BcSyncResult>.Fail("No staging records found to sync"));

            var result = await _bcService.PostStagingToBC(inputs, UserId);
            return Ok(ApiResponse<BcSyncResult>.Ok(result, result.Message));
        }

        /// <summary>
        /// Save STAGING inputs FOR Business Central.
        /// </summary>
        [HttpPost("bc/staging")]
        public async Task<ActionResult<ApiResponse<PayrollInputBC>>> SaveBCStaging([FromBody] PayrollInputBC input)
        {
            if (input == null)
                return BadRequest(ApiResponse<PayrollInputBC>.Fail("Invalid input data"));

            if (Guid.TryParse(UserId, out var uid))
                input.UserId = uid;

            var result = await _supabase.Insert("payroll_bc_inputs", input);
            if (result == null)
                return BadRequest(ApiResponse<PayrollInputBC>.Fail("Failed to save staging data"));

            return Ok(ApiResponse<PayrollInputBC>.Ok(result, "Staging data saved successfully"));
        }

        /// <summary>
        /// Get Business Central integration status.
        /// </summary>
        [HttpGet("bc/status")]
        public async Task<ActionResult<ApiResponse<IntegrationStatus>>> GetBCStatus()
        {
            var status = await _bcService.GetStatus(UserId);
            return Ok(ApiResponse<IntegrationStatus>.Ok(status));
        }

        // ── D365 Finance & Operations ───────────────────────

        /// <summary>
        /// Sync workers FROM D365 Finance & Operations.
        /// </summary>
        [HttpPost("d365/sync-workers")]
        public async Task<ActionResult<ApiResponse<D365SyncResult>>> SyncD365Workers()
        {
            var result = await _d365Service.SyncWorkersFromD365(UserId);
            return Ok(ApiResponse<D365SyncResult>.Ok(result, result.Message));
        }

        /// <summary>
        /// Push payroll data TO D365 Finance & Operations.
        /// </summary>
        [HttpPost("d365/push-payroll")]
        public async Task<ActionResult<ApiResponse<D365SyncResult>>> PushD365Payroll([FromBody] PayrollRunRequest request)
        {
            var records = await _payrollService.GetPayrollHistory(UserId, request.Month, request.Year);
            if (!records.Any())
                return BadRequest(ApiResponse<D365SyncResult>.Fail("No payroll records found for this period"));

            var result = await _d365Service.PushPayrollToD365(records, UserId);
            return Ok(ApiResponse<D365SyncResult>.Ok(result, result.Message));
        }

        /// <summary>
        /// Push STAGING inputs TO D365 Finance & Operations.
        /// </summary>
        [HttpPost("d365/push-staging")]
        public async Task<ActionResult<ApiResponse<D365SyncResult>>> PushD365Staging()
        {
            // Fetch all staging records
            var inputs = await _supabase.GetAll<PayrollInputD365>("payroll_d365_inputs", UserId);
            if (!inputs.Any())
                return BadRequest(ApiResponse<D365SyncResult>.Fail("No staging records found to sync"));

            var result = await _d365Service.PushStagingToD365(inputs, UserId);
            return Ok(ApiResponse<D365SyncResult>.Ok(result, result.Message));
        }

        /// <summary>
        /// Save STAGING inputs FOR D365 Finance & Operations.
        /// </summary>
        [HttpPost("d365/staging")]
        public async Task<ActionResult<ApiResponse<PayrollInputD365>>> SaveD365Staging([FromBody] PayrollInputD365 input)
        {
            if (input == null)
                return BadRequest(ApiResponse<PayrollInputD365>.Fail("Invalid input data"));

            if (Guid.TryParse(UserId, out var uid))
                input.UserId = uid;

            var result = await _supabase.Insert("payroll_d365_inputs", input);
            if (result == null)
                return BadRequest(ApiResponse<PayrollInputD365>.Fail("Failed to save staging data"));

            return Ok(ApiResponse<PayrollInputD365>.Ok(result, "Staging data saved successfully"));
        }

        /// <summary>
        /// Get D365 F&O integration status.
        /// </summary>
        [HttpGet("d365/status")]
        public async Task<ActionResult<ApiResponse<IntegrationStatus>>> GetD365Status()
        {
            var status = await _d365Service.GetStatus(UserId);
            return Ok(ApiResponse<IntegrationStatus>.Ok(status));
        }

        /// <summary>
        /// Get combined integration status for all providers.
        /// </summary>
        [HttpGet("status")]
        public async Task<ActionResult<ApiResponse<List<IntegrationStatus>>>> GetAllStatus()
        {
            var bcStatus = await _bcService.GetStatus(UserId);
            var d365Status = await _d365Service.GetStatus(UserId);
            var statuses = new List<IntegrationStatus> { bcStatus, d365Status };
            return Ok(ApiResponse<List<IntegrationStatus>>.Ok(statuses));
        }
    }
}
