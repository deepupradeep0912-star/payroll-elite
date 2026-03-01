using Newtonsoft.Json;

namespace PayrollApp.API.Models
{
    public class Employee
    {
        [JsonProperty("id")]
        public string Id { get; set; } = string.Empty;

        [JsonProperty("employee_number")]
        public string EmployeeNumber { get; set; } = string.Empty;

        [JsonProperty("full_name")]
        public string FullName { get; set; } = string.Empty;

        [JsonProperty("full_name_ar")]
        public string? FullNameAr { get; set; }

        [JsonProperty("nationality")]
        public string Nationality { get; set; } = "Saudi";

        [JsonProperty("iqama_number")]
        public string? IqamaNumber { get; set; }

        [JsonProperty("national_id")]
        public string? NationalId { get; set; }

        [JsonProperty("department")]
        public string? Department { get; set; }

        [JsonProperty("designation")]
        public string? Designation { get; set; }

        [JsonProperty("basic_salary")]
        public decimal BasicSalary { get; set; }

        [JsonProperty("housing_allowance")]
        public decimal HousingAllowance { get; set; }

        [JsonProperty("transport_allowance")]
        public decimal TransportAllowance { get; set; }

        [JsonProperty("other_allowances")]
        public decimal OtherAllowances { get; set; }

        [JsonProperty("date_of_joining")]
        public DateTime? DateOfJoining { get; set; }

        [JsonProperty("is_active")]
        public bool IsActive { get; set; } = true;

        [JsonProperty("created_at")]
        public DateTime? CreatedAt { get; set; }

        [JsonProperty("user_id")]
        public string? UserId { get; set; }

        // Computed
        [JsonIgnore]
        public decimal GrossSalary => BasicSalary + HousingAllowance + TransportAllowance + OtherAllowances;

        [JsonIgnore]
        public bool IsSaudi => Nationality?.Equals("Saudi", StringComparison.OrdinalIgnoreCase) == true;
    }
}
