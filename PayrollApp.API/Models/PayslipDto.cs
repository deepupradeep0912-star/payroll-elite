namespace PayrollApp.API.Models
{
    public class PayslipDto
    {
        public string PayrollId { get; set; } = string.Empty;
        public string EmployeeId { get; set; } = string.Empty;
        public string EmployeeNumber { get; set; } = string.Empty;
        public string EmployeeName { get; set; } = string.Empty;
        public string? EmployeeNameAr { get; set; }
        public string Department { get; set; } = string.Empty;
        public string Designation { get; set; } = string.Empty;
        public string Nationality { get; set; } = string.Empty;
        public int PeriodMonth { get; set; }
        public int PeriodYear { get; set; }
        public string PeriodLabel { get; set; } = string.Empty;

        // Earnings
        public decimal BasicSalary { get; set; }
        public decimal HousingAllowance { get; set; }
        public decimal TransportAllowance { get; set; }
        public decimal OtherAllowances { get; set; }
        public decimal GrossSalary { get; set; }

        // Deductions
        public decimal GosiEmployee { get; set; }
        public decimal GosiEmployer { get; set; }
        public decimal OtherDeductions { get; set; }
        public decimal TotalDeductions { get; set; }

        // Net
        public decimal NetSalary { get; set; }

        public string Status { get; set; } = "draft";
        public DateTime? ProcessedAt { get; set; }
        public string CompanyName { get; set; } = "Your Company";
    }
}
