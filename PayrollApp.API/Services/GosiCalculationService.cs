using PayrollApp.API.Models;

namespace PayrollApp.API.Services
{
    /// <summary>
    /// GOSI (General Organization for Social Insurance) calculation engine.
    /// Implements Saudi Arabia social insurance contribution rules per 2024/2025 regulations.
    /// 
    /// Saudi Nationals:
    ///   - Retirement Insurance: 9% employer + 9% employee
    ///   - Occupational Hazards: 2% employer
    ///   - SANED (Unemployment): 0.75% employer + 0.75% employee
    ///   - Total: Employer 11.75%, Employee 9.75%
    ///
    /// Expatriates:
    ///   - Occupational Hazards: 2% employer only
    ///   - Total: Employer 2%, Employee 0%
    ///
    /// Contributory Wage = MIN(Basic Salary + Housing Allowance, SAR 45,000)
    /// </summary>
    public class GosiCalculationService
    {
        private readonly ILogger<GosiCalculationService> _logger;

        // Default GOSI rates (can be overridden by GosiConfiguration from DB)
        private const decimal SAUDI_EMPLOYER_RETIREMENT = 0.09m;
        private const decimal SAUDI_EMPLOYEE_RETIREMENT = 0.09m;
        private const decimal EMPLOYER_OCCUPATIONAL_HAZARD = 0.02m;
        private const decimal SAUDI_EMPLOYER_SANED = 0.0075m;
        private const decimal SAUDI_EMPLOYEE_SANED = 0.0075m;
        private const decimal EXPAT_EMPLOYER_RATE = 0.02m;
        private const decimal EXPAT_EMPLOYEE_RATE = 0.00m;
        private const decimal MAX_CONTRIBUTORY_WAGE = 45000m;

        public GosiCalculationService(ILogger<GosiCalculationService> logger)
        {
            _logger = logger;
        }

        /// <summary>
        /// Calculate GOSI contribution for a single employee.
        /// </summary>
        public GosiContribution Calculate(Employee employee, GosiConfiguration? config = null)
        {
            var maxWage = config?.MaxContributoryWage ?? MAX_CONTRIBUTORY_WAGE;
            var contributoryWage = Math.Min(employee.BasicSalary + employee.HousingAllowance, maxWage);

            var result = new GosiContribution
            {
                EmployeeId = employee.Id,
                EmployeeName = employee.FullName,
                Nationality = employee.Nationality,
                BasicSalary = employee.BasicSalary,
                HousingAllowance = employee.HousingAllowance,
                ContributoryWage = contributoryWage,
                MaxContributoryWage = maxWage
            };

            if (employee.IsSaudi)
            {
                CalculateSaudiContribution(result, contributoryWage, config);
            }
            else
            {
                CalculateExpatContribution(result, contributoryWage, config);
            }

            _logger.LogInformation(
                "GOSI calculated for {Name} ({Nationality}): Employer={EmployerAmount:C}, Employee={EmployeeAmount:C}",
                employee.FullName, employee.Nationality,
                result.TotalEmployerAmount, result.TotalEmployeeAmount);

            return result;
        }

        /// <summary>
        /// Calculate GOSI for all active employees and return a summary report.
        /// </summary>
        public GosiReportSummary CalculateBulk(List<Employee> employees, int month, int year, GosiConfiguration? config = null)
        {
            var report = new GosiReportSummary
            {
                PeriodMonth = month,
                PeriodYear = year
            };

            foreach (var employee in employees.Where(e => e.IsActive))
            {
                var contribution = Calculate(employee, config);
                report.Details.Add(contribution);
            }

            report.TotalEmployees = report.Details.Count;
            report.SaudiEmployees = report.Details.Count(d => d.Nationality.Equals("Saudi", StringComparison.OrdinalIgnoreCase));
            report.ExpatEmployees = report.TotalEmployees - report.SaudiEmployees;
            report.TotalEmployerContribution = report.Details.Sum(d => d.TotalEmployerAmount);
            report.TotalEmployeeContribution = report.Details.Sum(d => d.TotalEmployeeAmount);
            report.GrandTotal = report.TotalEmployerContribution + report.TotalEmployeeContribution;

            return report;
        }

        /// <summary>
        /// Quick calculation without needing an Employee object (for frontend calculator).
        /// </summary>
        public GosiContribution QuickCalculate(decimal basicSalary, decimal housingAllowance, string nationality)
        {
            var employee = new Employee
            {
                Id = "quick-calc",
                FullName = "Quick Calculation",
                Nationality = nationality,
                BasicSalary = basicSalary,
                HousingAllowance = housingAllowance
            };
            return Calculate(employee);
        }

        // ── Private helpers ─────────────────────────────────────

        private void CalculateSaudiContribution(GosiContribution result, decimal wage, GosiConfiguration? config)
        {
            // Rates
            result.EmployerRetirementRate = SAUDI_EMPLOYER_RETIREMENT * 100;
            result.EmployeeRetirementRate = SAUDI_EMPLOYEE_RETIREMENT * 100;
            result.EmployerOccupationalHazardRate = EMPLOYER_OCCUPATIONAL_HAZARD * 100;
            result.EmployerSanedRate = SAUDI_EMPLOYER_SANED * 100;
            result.EmployeeSanedRate = SAUDI_EMPLOYEE_SANED * 100;

            // If custom config, use its total rates instead
            var employerTotalRate = config?.SaudiEmployerRate ?? 11.75m;
            var employeeTotalRate = config?.SaudiEmployeeRate ?? 9.75m;

            result.TotalEmployerRate = employerTotalRate;
            result.TotalEmployeeRate = employeeTotalRate;

            // Amounts (using detailed breakdown)
            result.EmployerRetirementAmount = Math.Round(wage * SAUDI_EMPLOYER_RETIREMENT, 2);
            result.EmployeeRetirementAmount = Math.Round(wage * SAUDI_EMPLOYEE_RETIREMENT, 2);
            result.OccupationalHazardAmount = Math.Round(wage * EMPLOYER_OCCUPATIONAL_HAZARD, 2);
            result.EmployerSanedAmount = Math.Round(wage * SAUDI_EMPLOYER_SANED, 2);
            result.EmployeeSanedAmount = Math.Round(wage * SAUDI_EMPLOYEE_SANED, 2);

            result.TotalEmployerAmount = Math.Round(wage * (employerTotalRate / 100m), 2);
            result.TotalEmployeeAmount = Math.Round(wage * (employeeTotalRate / 100m), 2);
            result.TotalGosiAmount = result.TotalEmployerAmount + result.TotalEmployeeAmount;
        }

        private void CalculateExpatContribution(GosiContribution result, decimal wage, GosiConfiguration? config)
        {
            var employerRate = config?.ExpatEmployerRate ?? 2.00m;
            var employeeRate = config?.ExpatEmployeeRate ?? 0.00m;

            result.EmployerOccupationalHazardRate = employerRate;
            result.TotalEmployerRate = employerRate;
            result.TotalEmployeeRate = employeeRate;

            // For expats, only occupational hazard applies
            result.OccupationalHazardAmount = Math.Round(wage * (employerRate / 100m), 2);
            result.TotalEmployerAmount = result.OccupationalHazardAmount;
            result.TotalEmployeeAmount = Math.Round(wage * (employeeRate / 100m), 2);
            result.TotalGosiAmount = result.TotalEmployerAmount + result.TotalEmployeeAmount;
        }
    }
}
