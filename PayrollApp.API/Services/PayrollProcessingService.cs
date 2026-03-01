using PayrollApp.API.Models;

namespace PayrollApp.API.Services
{
    /// <summary>
    /// Monthly payroll processing service.
    /// Orchestrates salary computation, GOSI deductions, and payslip generation.
    /// </summary>
    public class PayrollProcessingService
    {
        private readonly SupabaseService _supabase;
        private readonly GosiCalculationService _gosiService;
        private readonly ILogger<PayrollProcessingService> _logger;

        public PayrollProcessingService(
            SupabaseService supabase,
            GosiCalculationService gosiService,
            ILogger<PayrollProcessingService> logger)
        {
            _supabase = supabase;
            _gosiService = gosiService;
            _logger = logger;
        }

        /// <summary>
        /// Run payroll for all active employees for a given month/year.
        /// </summary>
        public async Task<ApiResponse<List<PayrollRecord>>> RunPayroll(int month, int year, string userId)
        {
            try
            {
                // 1. Get all active employees
                var employees = await _supabase.GetAll<Employee>("employees", userId, "is_active=eq.true");
                if (!employees.Any())
                {
                    return ApiResponse<List<PayrollRecord>>.Fail("No active employees found");
                }

                // 2. Check if payroll already exists for this period
                var existing = await _supabase.GetAll<PayrollRecord>("payroll_records", userId,
                    $"period_month=eq.{month}&period_year=eq.{year}");
                if (existing.Any(e => e.Status == "finalized"))
                {
                    return ApiResponse<List<PayrollRecord>>.Fail($"Payroll for {month}/{year} is already finalized");
                }

                // 3. Delete any draft records for this period (re-run scenario)
                foreach (var draft in existing.Where(e => e.Status == "draft"))
                {
                    await _supabase.Delete("payroll_records", draft.Id);
                }

                // 4. Process each employee
                var records = new List<PayrollRecord>();
                foreach (var employee in employees)
                {
                    var gosi = _gosiService.Calculate(employee);
                    var record = new PayrollRecord
                    {
                        EmployeeId = employee.Id,
                        PeriodMonth = month,
                        PeriodYear = year,
                        BasicSalary = employee.BasicSalary,
                        HousingAllowance = employee.HousingAllowance,
                        TransportAllowance = employee.TransportAllowance,
                        OtherAllowances = employee.OtherAllowances,
                        GrossSalary = employee.GrossSalary,
                        GosiEmployee = gosi.TotalEmployeeAmount,
                        GosiEmployer = gosi.TotalEmployerAmount,
                        OtherDeductions = 0,
                        NetSalary = employee.GrossSalary - gosi.TotalEmployeeAmount,
                        Status = "draft",
                        ProcessedAt = DateTime.UtcNow,
                        UserId = userId
                    };

                    var inserted = await _supabase.Insert("payroll_records", record);
                    if (inserted != null)
                        records.Add(inserted);
                }

                _logger.LogInformation("Payroll run completed for {Month}/{Year}: {Count} employees processed",
                    month, year, records.Count);

                return ApiResponse<List<PayrollRecord>>.Ok(records,
                    $"Payroll processed for {records.Count} employees");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Payroll run failed for {Month}/{Year}", month, year);
                return ApiResponse<List<PayrollRecord>>.Fail($"Payroll processing failed: {ex.Message}");
            }
        }

        /// <summary>
        /// Finalize payroll (locks it from further edits).
        /// </summary>
        public async Task<ApiResponse<bool>> FinalizePayroll(int month, int year, string userId)
        {
            var records = await _supabase.GetAll<PayrollRecord>("payroll_records", userId,
                $"period_month=eq.{month}&period_year=eq.{year}&status=eq.draft");

            if (!records.Any())
            {
                return ApiResponse<bool>.Fail("No draft payroll records found for this period");
            }

            foreach (var record in records)
            {
                record.Status = "finalized";
                record.ProcessedAt = DateTime.UtcNow;
                await _supabase.Update("payroll_records", record.Id, record);
            }

            return ApiResponse<bool>.Ok(true, $"Payroll finalized for {month}/{year}: {records.Count} records");
        }

        /// <summary>
        /// Get payroll history with optional period filter.
        /// </summary>
        public async Task<List<PayrollRecord>> GetPayrollHistory(string userId, int? month = null, int? year = null)
        {
            var filter = "";
            if (month.HasValue) filter += $"period_month=eq.{month.Value}&";
            if (year.HasValue) filter += $"period_year=eq.{year.Value}&";
            filter = filter.TrimEnd('&');

            return await _supabase.GetAll<PayrollRecord>("payroll_records", userId,
                string.IsNullOrEmpty(filter) ? null : filter);
        }

        /// <summary>
        /// Generate a payslip DTO for a specific payroll record.
        /// </summary>
        public async Task<PayslipDto?> GetPayslip(string payrollId, string userId)
        {
            var record = await _supabase.GetById<PayrollRecord>("payroll_records", payrollId);
            if (record == null || record.UserId != userId) return null;

            var employee = await _supabase.GetById<Employee>("employees", record.EmployeeId);
            if (employee == null) return null;

            return new PayslipDto
            {
                PayrollId = record.Id,
                EmployeeId = employee.Id,
                EmployeeNumber = employee.EmployeeNumber,
                EmployeeName = employee.FullName,
                EmployeeNameAr = employee.FullNameAr,
                Department = employee.Department ?? "",
                Designation = employee.Designation ?? "",
                Nationality = employee.Nationality,
                PeriodMonth = record.PeriodMonth,
                PeriodYear = record.PeriodYear,
                PeriodLabel = $"{new DateTime(record.PeriodYear, record.PeriodMonth, 1):MMMM yyyy}",
                BasicSalary = record.BasicSalary,
                HousingAllowance = record.HousingAllowance,
                TransportAllowance = record.TransportAllowance,
                OtherAllowances = record.OtherAllowances,
                GrossSalary = record.GrossSalary,
                GosiEmployee = record.GosiEmployee,
                GosiEmployer = record.GosiEmployer,
                OtherDeductions = record.OtherDeductions,
                TotalDeductions = record.GosiEmployee + record.OtherDeductions,
                NetSalary = record.NetSalary,
                Status = record.Status,
                ProcessedAt = record.ProcessedAt
            };
        }

        /// <summary>
        /// Get dashboard statistics.
        /// </summary>
        public async Task<DashboardStats> GetDashboardStats(string userId)
        {
            var employees = await _supabase.GetAll<Employee>("employees", userId);
            var activeEmployees = employees.Where(e => e.IsActive).ToList();
            var now = DateTime.UtcNow;

            var currentPayroll = await _supabase.GetAll<PayrollRecord>("payroll_records", userId,
                $"period_month=eq.{now.Month}&period_year=eq.{now.Year}");

            var stats = new DashboardStats
            {
                TotalEmployees = employees.Count,
                ActiveEmployees = activeEmployees.Count,
                SaudiEmployees = activeEmployees.Count(e => e.IsSaudi),
                ExpatEmployees = activeEmployees.Count(e => !e.IsSaudi),
                TotalPayrollCost = currentPayroll.Sum(p => p.GrossSalary),
                TotalGosiEmployer = currentPayroll.Sum(p => p.GosiEmployer),
                TotalGosiEmployee = currentPayroll.Sum(p => p.GosiEmployee),
                AverageSalary = activeEmployees.Any() ? activeEmployees.Average(e => e.GrossSalary) : 0,
                CurrentPeriod = $"{now:MMMM yyyy}",
                DepartmentBreakdown = activeEmployees
                    .GroupBy(e => e.Department ?? "Unassigned")
                    .Select(g => new DepartmentSummary
                    {
                        Department = g.Key,
                        EmployeeCount = g.Count(),
                        TotalSalary = g.Sum(e => e.GrossSalary)
                    })
                    .OrderByDescending(d => d.EmployeeCount)
                    .ToList()
            };

            // Generate monthly trends (last 6 months)
            for (int i = 5; i >= 0; i--)
            {
                var date = now.AddMonths(-i);
                var monthPayroll = await _supabase.GetAll<PayrollRecord>("payroll_records", userId,
                    $"period_month=eq.{date.Month}&period_year=eq.{date.Year}");

                stats.MonthlyTrends.Add(new MonthlyTrend
                {
                    Month = $"{date:MMM yyyy}",
                    PayrollCost = monthPayroll.Sum(p => p.GrossSalary),
                    GosiCost = monthPayroll.Sum(p => p.GosiEmployer + p.GosiEmployee)
                });
            }

            return stats;
        }
    }
}
