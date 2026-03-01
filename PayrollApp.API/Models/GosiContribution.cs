namespace PayrollApp.API.Models
{
    public class GosiContribution
    {
        public string EmployeeId { get; set; } = string.Empty;
        public string EmployeeName { get; set; } = string.Empty;
        public string Nationality { get; set; } = string.Empty;
        public decimal BasicSalary { get; set; }
        public decimal HousingAllowance { get; set; }
        public decimal ContributoryWage { get; set; }
        public decimal MaxContributoryWage { get; set; } = 45000m;

        // Rate breakdowns
        public decimal EmployerRetirementRate { get; set; }
        public decimal EmployeeRetirementRate { get; set; }
        public decimal EmployerOccupationalHazardRate { get; set; }
        public decimal EmployerSanedRate { get; set; }
        public decimal EmployeeSanedRate { get; set; }
        public decimal TotalEmployerRate { get; set; }
        public decimal TotalEmployeeRate { get; set; }

        // Calculated amounts
        public decimal EmployerRetirementAmount { get; set; }
        public decimal EmployeeRetirementAmount { get; set; }
        public decimal OccupationalHazardAmount { get; set; }
        public decimal EmployerSanedAmount { get; set; }
        public decimal EmployeeSanedAmount { get; set; }
        public decimal TotalEmployerAmount { get; set; }
        public decimal TotalEmployeeAmount { get; set; }
        public decimal TotalGosiAmount { get; set; }
    }

    public class GosiConfiguration
    {
        public string Id { get; set; } = string.Empty;
        public DateTime EffectiveDate { get; set; }
        public decimal SaudiEmployerRate { get; set; } = 11.75m;
        public decimal SaudiEmployeeRate { get; set; } = 9.75m;
        public decimal ExpatEmployerRate { get; set; } = 2.00m;
        public decimal ExpatEmployeeRate { get; set; } = 0.00m;
        public decimal MaxContributoryWage { get; set; } = 45000m;
        public bool IsActive { get; set; } = true;
    }

    public class GosiReportSummary
    {
        public int PeriodMonth { get; set; }
        public int PeriodYear { get; set; }
        public int TotalEmployees { get; set; }
        public int SaudiEmployees { get; set; }
        public int ExpatEmployees { get; set; }
        public decimal TotalEmployerContribution { get; set; }
        public decimal TotalEmployeeContribution { get; set; }
        public decimal GrandTotal { get; set; }
        public List<GosiContribution> Details { get; set; } = new();
    }
}
