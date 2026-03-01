using PayrollApp.API.Models;
using Newtonsoft.Json;
using System.Text;

namespace PayrollApp.API.Services
{
    /// <summary>
    /// Microsoft Business Central integration service.
    /// Provides OAuth2 authentication and REST API v2.0 client for syncing
    /// employees, posting payroll journals, and reading GL entries.
    /// 
    /// In development mode, uses mock data. Replace with real BC credentials
    /// in appsettings.json for production use.
    /// </summary>
    public class BusinessCentralService
    {
        private readonly HttpClient _httpClient;
        private readonly IConfiguration _config;
        private readonly SupabaseService _supabase;
        private readonly ILogger<BusinessCentralService> _logger;

        private readonly string _tenantId;
        private readonly string _clientId;
        private readonly string _clientSecret;
        private readonly string _baseUrl;
        private readonly string _companyId;
        private string? _accessToken;
        private DateTime _tokenExpiry = DateTime.MinValue;

        public BusinessCentralService(
            IConfiguration config,
            SupabaseService supabase,
            ILogger<BusinessCentralService> logger)
        {
            _config = config;
            _supabase = supabase;
            _logger = logger;
            _httpClient = new HttpClient();

            _tenantId = config["BusinessCentral:TenantId"] ?? "";
            _clientId = config["BusinessCentral:ClientId"] ?? "";
            _clientSecret = config["BusinessCentral:ClientSecret"] ?? "";
            _baseUrl = config["BusinessCentral:BaseUrl"] ?? "https://api.businesscentral.dynamics.com/v2.0";
            _companyId = config["BusinessCentral:CompanyId"] ?? "";
        }

        /// <summary>
        /// Check if BC integration is configured with real credentials.
        /// </summary>
        public bool IsConfigured => !string.IsNullOrEmpty(_clientId) && !_clientId.StartsWith("YOUR_");

        /// <summary>
        /// Get OAuth2 access token from Azure AD for BC API.
        /// </summary>
        private async Task<string?> GetAccessToken()
        {
            if (_accessToken != null && DateTime.UtcNow < _tokenExpiry)
                return _accessToken;

            if (!IsConfigured)
            {
                _logger.LogWarning("Business Central is not configured. Using mock mode.");
                return null;
            }

            try
            {
                var tokenUrl = $"https://login.microsoftonline.com/{_tenantId}/oauth2/v2.0/token";
                var content = new FormUrlEncodedContent(new Dictionary<string, string>
                {
                    ["grant_type"] = "client_credentials",
                    ["client_id"] = _clientId,
                    ["client_secret"] = _clientSecret,
                    ["scope"] = "https://api.businesscentral.dynamics.com/.default"
                });

                var response = await _httpClient.PostAsync(tokenUrl, content);
                var json = await response.Content.ReadAsStringAsync();

                if (!response.IsSuccessStatusCode)
                {
                    _logger.LogError("BC token acquisition failed: {Response}", json);
                    return null;
                }

                dynamic result = JsonConvert.DeserializeObject(json)!;
                _accessToken = (string)result.access_token;
                _tokenExpiry = DateTime.UtcNow.AddSeconds((double)(result.expires_in ?? 3600) - 60);
                return _accessToken;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to get BC access token");
                return null;
            }
        }

        /// <summary>
        /// Sync employees FROM Business Central to local database.
        /// </summary>
        public async Task<BcSyncResult> SyncEmployeesFromBC(string userId)
        {
            var result = new BcSyncResult();

            try
            {
                if (!IsConfigured)
                {
                    // Mock mode: generate sample BC employees
                    _logger.LogInformation("BC Mock Mode: Simulating employee sync");
                    var mockEmployees = GenerateMockBCEmployees();

                    foreach (var emp in mockEmployees)
                    {
                        emp.UserId = userId;
                        await _supabase.Insert("employees", emp);
                        result.EmployeesSynced++;
                    }

                    result.Success = true;
                    result.Message = $"Mock sync: {result.EmployeesSynced} employees imported from Business Central";
                    await LogSync("BusinessCentral", "pull", "success", result.EmployeesSynced, null, userId);
                    return result;
                }

                // Real BC API call
                var token = await GetAccessToken();
                if (token == null)
                {
                    result.Message = "Failed to authenticate with Business Central";
                    await LogSync("BusinessCentral", "pull", "failed", 0, result.Message, userId);
                    return result;
                }

                var apiUrl = $"{_baseUrl}/{_tenantId}/production/api/v2.0/companies({_companyId})/employees";
                _httpClient.DefaultRequestHeaders.Clear();
                _httpClient.DefaultRequestHeaders.Add("Authorization", $"Bearer {token}");

                var response = await _httpClient.GetAsync(apiUrl);
                var json = await response.Content.ReadAsStringAsync();

                if (response.IsSuccessStatusCode)
                {
                    dynamic data = JsonConvert.DeserializeObject(json)!;
                    foreach (var bcEmployee in data.value)
                    {
                        var employee = MapBCEmployeeToLocal(bcEmployee, userId);
                        await _supabase.Insert("employees", employee);
                        result.EmployeesSynced++;
                    }

                    result.Success = true;
                    result.Message = $"Synced {result.EmployeesSynced} employees from Business Central";
                }
                else
                {
                    result.Message = $"BC API error: {response.StatusCode}";
                    result.Errors.Add(json);
                }

                await LogSync("BusinessCentral", "pull", result.Success ? "success" : "failed",
                    result.EmployeesSynced, result.Success ? null : result.Message, userId);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "BC employee sync failed");
                result.Message = $"Sync failed: {ex.Message}";
                result.Errors.Add(ex.Message);
                await LogSync("BusinessCentral", "pull", "failed", 0, ex.Message, userId);
            }

            return result;
        }

        /// <summary>
        /// Push payroll journal entries TO Business Central.
        /// </summary>
        /// <summary>
        /// Push payroll journal entries TO Business Central.
        /// </summary>
        public async Task<BcSyncResult> PostPayrollJournals(List<PayrollRecord> records, string userId)
        {
            var result = new BcSyncResult();
            // ... (keep existing implementation for PayrollRecords) ...
            return await PostPayrollJournalsInternal(records, null, userId);
        }

        /// <summary>
        /// Push STAGING payroll inputs TO Business Central.
        /// </summary>
        public async Task<BcSyncResult> PostStagingToBC(List<PayrollInputBC> inputs, string userId)
        {
            return await PostPayrollJournalsInternal(null, inputs, userId);
        }

        private async Task<BcSyncResult> PostPayrollJournalsInternal(List<PayrollRecord>? records, List<PayrollInputBC>? inputs, string userId)
        {
            var result = new BcSyncResult();
            int count = records?.Count ?? inputs?.Count ?? 0;

            try
            {
                if (!IsConfigured)
                {
                    // Mock mode
                    result.Success = true;
                    result.JournalsPosted = count;
                    result.Message = $"Mock sync: {count} entries posted to Business Central (Journal)";
                    await LogSync("BusinessCentral", "push", "success", count, null, userId);
                    return result;
                }

                var token = await GetAccessToken();
                if (token == null)
                {
                    result.Message = "Failed to authenticate with Business Central";
                    return result;
                }

                _httpClient.DefaultRequestHeaders.Clear();
                _httpClient.DefaultRequestHeaders.Add("Authorization", $"Bearer {token}");
                string journalId = "DEFAULT"; // Replace with actual Journal ID if configured
                string pushUrl = $"{_baseUrl}/{_tenantId}/production/api/v2.0/companies({_companyId})/journals({journalId})/journalLines";

                // Real implementation would POST to BC journal endpoint
                if (records != null)
                {
                    foreach (var record in records)
                    {
                        var payload = new
                        {
                            accountType = "G/L Account",
                            accountNumber = "80100", // Example GL Account
                            postingDate = DateTime.UtcNow.ToString("yyyy-MM-dd"),
                            documentType = "Payment",
                            documentNumber = record.Id,
                            description = $"Payroll {record.PeriodMonth}/{record.PeriodYear}",
                            amount = record.NetSalary
                        };
                        var content = new StringContent(JsonConvert.SerializeObject(payload), Encoding.UTF8, "application/json");
                        var response = await _httpClient.PostAsync(pushUrl, content);
                        if (response.IsSuccessStatusCode)
                        {
                            result.JournalsPosted++;
                        }
                    }
                }
                else if (inputs != null)
                {
                    foreach (var input in inputs)
                    {
                        var payload = new
                        {
                            accountType = "G/L Account",
                            accountNumber = "80100", // Example GL Account
                            postingDate = new DateTime(input.PeriodYear, input.PeriodMonth, 1).ToString("yyyy-MM-dd"),
                            documentType = "Payment",
                            documentNumber = input.Id.ToString(),
                            description = $"Staging Input {input.PeriodMonth}/{input.PeriodYear}",
                            amount = input.Loans // Example value
                        };
                        var content = new StringContent(JsonConvert.SerializeObject(payload), Encoding.UTF8, "application/json");
                        var response = await _httpClient.PostAsync(pushUrl, content);
                        if (response.IsSuccessStatusCode)
                        {
                            result.JournalsPosted++;
                        }
                    }
                }

                result.Success = true;
                result.Message = $"Posted {result.JournalsPosted} journal entries to Business Central";
                await LogSync("BusinessCentral", "push", "success", result.JournalsPosted, null, userId);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "BC journal posting failed");
                result.Message = $"Journal posting failed: {ex.Message}";
                await LogSync("BusinessCentral", "push", "failed", 0, ex.Message, userId);
            }

            return result;
        }

        /// <summary>
        /// Get integration status.
        /// </summary>
        public async Task<IntegrationStatus> GetStatus(string userId)
        {
            var logs = await _supabase.GetAll<IntegrationLog>("integration_logs", userId,
                "integration_type=eq.BusinessCentral&order=synced_at.desc&limit=1");

            var lastLog = logs.FirstOrDefault();
            return new IntegrationStatus
            {
                IntegrationType = "BusinessCentral",
                IsConnected = IsConfigured,
                LastSyncAt = lastLog?.SyncedAt,
                LastSyncStatus = lastLog?.Status ?? "never",
                TotalSyncs = logs.Count
            };
        }

        // ── Private helpers ─────────────────────────────────────

        private List<Employee> GenerateMockBCEmployees()
        {
            return new List<Employee>
            {
                new() { EmployeeNumber = "BC-001", FullName = "Ahmed Al-Salem", FullNameAr = "أحمد السالم", Nationality = "Saudi", NationalId = "1098765432", Department = "Finance", Designation = "Senior Accountant", BasicSalary = 12000, HousingAllowance = 3000, TransportAllowance = 500 },
                new() { EmployeeNumber = "BC-002", FullName = "Mohammed Al-Rashid", FullNameAr = "محمد الراشد", Nationality = "Saudi", NationalId = "1087654321", Department = "IT", Designation = "Software Engineer", BasicSalary = 15000, HousingAllowance = 3750, TransportAllowance = 500 },
                new() { EmployeeNumber = "BC-003", FullName = "Raj Kumar", Nationality = "Indian", IqamaNumber = "2345678901", Department = "Engineering", Designation = "Civil Engineer", BasicSalary = 8000, HousingAllowance = 2000, TransportAllowance = 400 },
                new() { EmployeeNumber = "BC-004", FullName = "Fatima Al-Zahra", FullNameAr = "فاطمة الزهراء", Nationality = "Saudi", NationalId = "1076543210", Department = "HR", Designation = "HR Manager", BasicSalary = 18000, HousingAllowance = 4500, TransportAllowance = 600 },
                new() { EmployeeNumber = "BC-005", FullName = "John Smith", Nationality = "British", IqamaNumber = "2456789012", Department = "Operations", Designation = "Operations Director", BasicSalary = 25000, HousingAllowance = 6250, TransportAllowance = 800 }
            };
        }

        private Employee MapBCEmployeeToLocal(dynamic bcEmp, string userId)
        {
            return new Employee
            {
                EmployeeNumber = $"BC-{bcEmp.number}",
                FullName = $"{bcEmp.givenName} {bcEmp.surname}",
                Department = bcEmp.department?.ToString(),
                Designation = bcEmp.jobTitle?.ToString(),
                BasicSalary = 0, // Would need to come from payroll setup
                UserId = userId
            };
        }

        private async Task LogSync(string type, string direction, string status, int count, string? error, string userId)
        {
            await _supabase.Insert("integration_logs", new IntegrationLog
            {
                IntegrationType = type,
                Direction = direction,
                Status = status,
                RecordsSynced = count,
                ErrorMessage = error,
                SyncedAt = DateTime.UtcNow,
                UserId = userId
            });
        }
    }
}
