namespace PayrollApp.API.Models
{
    public class DashboardStats
    {
        public int TotalEmployees { get; set; }
        public int ActiveEmployees { get; set; }
        public int SaudiEmployees { get; set; }
        public int ExpatEmployees { get; set; }
        public decimal TotalPayrollCost { get; set; }
        public decimal TotalGosiEmployer { get; set; }
        public decimal TotalGosiEmployee { get; set; }
        public decimal AverageSalary { get; set; }
        public string CurrentPeriod { get; set; } = string.Empty;
        public List<DepartmentSummary> DepartmentBreakdown { get; set; } = new();
        public List<MonthlyTrend> MonthlyTrends { get; set; } = new();
    }

    public class DepartmentSummary
    {
        public string Department { get; set; } = string.Empty;
        public int EmployeeCount { get; set; }
        public decimal TotalSalary { get; set; }
    }

    public class MonthlyTrend
    {
        public string Month { get; set; } = string.Empty;
        public decimal PayrollCost { get; set; }
        public decimal GosiCost { get; set; }
    }

    public class PayrollRunRequest
    {
        public int Month { get; set; }
        public int Year { get; set; }
    }

    public class ApiResponse<T>
    {
        public bool Success { get; set; }
        public string Message { get; set; } = string.Empty;
        public T? Data { get; set; }

        public static ApiResponse<T> Ok(T data, string message = "Success")
            => new() { Success = true, Message = message, Data = data };

        public static ApiResponse<T> Fail(string message)
            => new() { Success = false, Message = message };
    }
}
