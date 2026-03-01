using Newtonsoft.Json;

namespace PayrollApp.API.Models
{
    public class PayrollRecord
    {
        [JsonProperty("id")]
        public string Id { get; set; } = string.Empty;

        [JsonProperty("employee_id")]
        public string EmployeeId { get; set; } = string.Empty;

        [JsonProperty("period_month")]
        public int PeriodMonth { get; set; }

        [JsonProperty("period_year")]
        public int PeriodYear { get; set; }

        [JsonProperty("basic_salary")]
        public decimal BasicSalary { get; set; }

        [JsonProperty("housing_allowance")]
        public decimal HousingAllowance { get; set; }

        [JsonProperty("transport_allowance")]
        public decimal TransportAllowance { get; set; }

        [JsonProperty("other_allowances")]
        public decimal OtherAllowances { get; set; }

        [JsonProperty("gross_salary")]
        public decimal GrossSalary { get; set; }

        [JsonProperty("gosi_employee")]
        public decimal GosiEmployee { get; set; }

        [JsonProperty("gosi_employer")]
        public decimal GosiEmployer { get; set; }

        [JsonProperty("other_deductions")]
        public decimal OtherDeductions { get; set; }

        [JsonProperty("net_salary")]
        public decimal NetSalary { get; set; }

        [JsonProperty("status")]
        public string Status { get; set; } = "draft";

        [JsonProperty("processed_at")]
        public DateTime? ProcessedAt { get; set; }

        [JsonProperty("created_at")]
        public DateTime? CreatedAt { get; set; }

        [JsonProperty("user_id")]
        public string? UserId { get; set; }
    }
}
