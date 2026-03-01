using PayrollApp.API.Models;
using Newtonsoft.Json;

namespace PayrollApp.API.Services
{
    /// <summary>
    /// Microsoft Dynamics 365 Finance & Operations integration service.
    /// Provides OAuth2 authentication and OData client for syncing
    /// workers, payroll positions, and earning statements.
    /// 
    /// In development mode, uses mock data. Replace with real D365 credentials
    /// in appsettings.json for production use.
    /// </summary>
    public class D365FinOpsService
    {
        private readonly HttpClient _httpClient;
        private readonly IConfiguration _config;
        private readonly SupabaseService _supabase;
        private readonly ILogger<D365FinOpsService> _logger;

        private readonly string _tenantId;
        private readonly string _clientId;
        private readonly string _clientSecret;
        private readonly string _baseUrl;
        private readonly string _resource;
        private string? _accessToken;
        private DateTime _tokenExpiry = DateTime.MinValue;

        public D365FinOpsService(
            IConfiguration config,
            SupabaseService supabase,
            ILogger<D365FinOpsService> logger)
        {
            _config = config;
            _supabase = supabase;
            _logger = logger;
            _httpClient = new HttpClient();

            _tenantId = config["D365FinOps:TenantId"] ?? "";
            _clientId = config["D365FinOps:ClientId"] ?? "";
            _clientSecret = config["D365FinOps:ClientSecret"] ?? "";
            _baseUrl = config["D365FinOps:BaseUrl"] ?? "";
            _resource = config["D365FinOps:Resource"] ?? "";
        }

        public bool IsConfigured => !string.IsNullOrEmpty(_clientId) && !_clientId.StartsWith("YOUR_");

        /// <summary>
        /// Get OAuth2 access token from Azure AD for D365 OData API.
        /// </summary>
        private async Task<string?> GetAccessToken()
        {
            if (_accessToken != null && DateTime.UtcNow < _tokenExpiry)
                return _accessToken;

            if (!IsConfigured)
            {
                _logger.LogWarning("D365 F&O is not configured. Using mock mode.");
                return null;
            }

            try
            {
                var tokenUrl = $"https://login.microsoftonline.com/{_tenantId}/oauth2/token";
                var content = new FormUrlEncodedContent(new Dictionary<string, string>
                {
                    ["grant_type"] = "client_credentials",
                    ["client_id"] = _clientId,
                    ["client_secret"] = _clientSecret,
                    ["resource"] = _resource
                });

                var response = await _httpClient.PostAsync(tokenUrl, content);
                var json = await response.Content.ReadAsStringAsync();

                if (!response.IsSuccessStatusCode)
                {
                    _logger.LogError("D365 token acquisition failed: {Response}", json);
                    return null;
                }

                dynamic result = JsonConvert.DeserializeObject(json)!;
                _accessToken = (string)result.access_token;
                _tokenExpiry = DateTime.UtcNow.AddSeconds((double)(result.expires_in ?? 3600) - 60);
                return _accessToken;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to get D365 access token");
                return null;
            }
        }

        /// <summary>
        /// Sync workers FROM D365 Finance & Operations to local database.
        /// </summary>
        public async Task<D365SyncResult> SyncWorkersFromD365(string userId)
        {
            var result = new D365SyncResult();

            try
            {
                if (!IsConfigured)
                {
                    // Mock mode
                    _logger.LogInformation("D365 Mock Mode: Simulating worker sync");
                    var mockWorkers = GenerateMockD365Workers();

                    foreach (var emp in mockWorkers)
                    {
                        emp.UserId = userId;
                        await _supabase.Insert("employees", emp);
                        result.WorkersSynced++;
                    }

                    result.Success = true;
                    result.Message = $"Mock sync: {result.WorkersSynced} workers imported from D365 F&O";
                    await LogSync("D365FinOps", "pull", "success", result.WorkersSynced, null, userId);
                    return result;
                }

                // Real D365 OData call
                var token = await GetAccessToken();
                if (token == null)
                {
                    result.Message = "Failed to authenticate with D365 Finance & Operations";
                    await LogSync("D365FinOps", "pull", "failed", 0, result.Message, userId);
                    return result;
                }

                var odataUrl = $"{_baseUrl}/data/Workers?$select=PersonnelNumber,Name,PrimaryContactEmail&cross-company=true";
                _httpClient.DefaultRequestHeaders.Clear();
                _httpClient.DefaultRequestHeaders.Add("Authorization", $"Bearer {token}");
                _httpClient.DefaultRequestHeaders.Add("OData-MaxVersion", "4.0");
                _httpClient.DefaultRequestHeaders.Add("OData-Version", "4.0");

                var response = await _httpClient.GetAsync(odataUrl);
                var json = await response.Content.ReadAsStringAsync();

                if (response.IsSuccessStatusCode)
                {
                    dynamic data = JsonConvert.DeserializeObject(json)!;
                    foreach (var worker in data.value)
                    {
                        var employee = MapD365WorkerToLocal(worker, userId);
                        await _supabase.Insert("employees", employee);
                        result.WorkersSynced++;
                    }

                    result.Success = true;
                    result.Message = $"Synced {result.WorkersSynced} workers from D365 F&O";
                }
                else
                {
                    result.Message = $"D365 OData error: {response.StatusCode}";
                    result.Errors.Add(json);
                }

                await LogSync("D365FinOps", "pull", result.Success ? "success" : "failed",
                    result.WorkersSynced, result.Success ? null : result.Message, userId);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "D365 worker sync failed");
                result.Message = $"Sync failed: {ex.Message}";
                result.Errors.Add(ex.Message);
                await LogSync("D365FinOps", "pull", "failed", 0, ex.Message, userId);
            }

            return result;
        }

        /// <summary>
        /// Push payroll data TO D365 Finance & Operations.
        /// </summary>
        /// <summary>
        /// Push payroll data TO D365 Finance & Operations.
        /// </summary>
        public async Task<D365SyncResult> PushPayrollToD365(List<PayrollRecord> records, string userId)
        {
            return await PushPayrollToD365Internal(records, null, userId);
        }

        /// <summary>
        /// Push STAGING payroll inputs TO D365 Finance & Operations.
        /// </summary>
        public async Task<D365SyncResult> PushStagingToD365(List<PayrollInputD365> inputs, string userId)
        {
            return await PushPayrollToD365Internal(null, inputs, userId);
        }

        private async Task<D365SyncResult> PushPayrollToD365Internal(List<PayrollRecord>? records, List<PayrollInputD365>? inputs, string userId)
        {
            var result = new D365SyncResult();
            int count = records?.Count ?? inputs?.Count ?? 0;

            try
            {
                if (!IsConfigured)
                {
                    result.Success = true;
                    result.PayrollRecordsSynced = count;
                    result.Message = $"Mock sync: {count} records pushed to D365 F&O (Earning Statements)";
                    await LogSync("D365FinOps", "push", "success", count, null, userId);
                    return result;
                }

                var token = await GetAccessToken();
                if (token == null)
                {
                    result.Message = "Failed to authenticate with D365 Finance & Operations";
                    return result;
                }

                _httpClient.DefaultRequestHeaders.Clear();
                _httpClient.DefaultRequestHeaders.Add("Authorization", $"Bearer {token}");
                _httpClient.DefaultRequestHeaders.Add("OData-MaxVersion", "4.0");
                _httpClient.DefaultRequestHeaders.Add("OData-Version", "4.0");
                string pushUrl = $"{_baseUrl}/data/PayrollEarningStatements";

                // Real implementation: POST to /data/PayrollEarningStatements or custom entity
                // Logic to handle either PayrollRecord or PayrollInputD365
                if (records != null)
                {
                    foreach (var record in records)
                    {
                        var payload = new
                        {
                            PersonnelNumber = record.EmployeeId,
                            EarningCode = "BASIC",
                            Amount = record.BasicSalary,
                            EarningDate = DateTime.UtcNow.ToString("yyyy-MM-dd")
                        };
                        var content = new StringContent(JsonConvert.SerializeObject(payload), System.Text.Encoding.UTF8, "application/json");
                        var response = await _httpClient.PostAsync(pushUrl, content);
                        if (response.IsSuccessStatusCode)
                        {
                            result.PayrollRecordsSynced++;
                        }
                    }
                }
                else if (inputs != null)
                {
                    foreach (var input in inputs)
                    {
                        var payload = new
                        {
                            PersonnelNumber = input.EmployeeNumber,
                            EarningCode = "STAGING",
                            Quantity = input.WorkingHours > 0 ? input.WorkingHours : input.WorkingDays,
                            EarningDate = new DateTime(input.PeriodYear, input.PeriodMonth, 1).ToString("yyyy-MM-dd")
                        };
                        var content = new StringContent(JsonConvert.SerializeObject(payload), System.Text.Encoding.UTF8, "application/json");
                        var response = await _httpClient.PostAsync(pushUrl, content);
                        if (response.IsSuccessStatusCode)
                        {
                            result.PayrollRecordsSynced++;
                        }
                    }
                }

                result.Success = true;
                result.Message = $"Pushed {result.PayrollRecordsSynced} records to D365 F&O";
                await LogSync("D365FinOps", "push", "success", result.PayrollRecordsSynced, null, userId);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "D365 payroll push failed");
                result.Message = $"Push failed: {ex.Message}";
                await LogSync("D365FinOps", "push", "failed", 0, ex.Message, userId);
            }

            return result;
        }

        /// <summary>
        /// Get integration status.
        /// </summary>
        public async Task<IntegrationStatus> GetStatus(string userId)
        {
            var logs = await _supabase.GetAll<IntegrationLog>("integration_logs", userId,
                "integration_type=eq.D365FinOps&order=synced_at.desc&limit=1");

            var lastLog = logs.FirstOrDefault();
            return new IntegrationStatus
            {
                IntegrationType = "D365FinOps",
                IsConnected = IsConfigured,
                LastSyncAt = lastLog?.SyncedAt,
                LastSyncStatus = lastLog?.Status ?? "never",
                TotalSyncs = logs.Count
            };
        }

        // ── Private helpers ─────────────────────────────────────

        private List<Employee> GenerateMockD365Workers()
        {
            return new List<Employee>
            {
                new() { EmployeeNumber = "D365-001", FullName = "Khalid Al-Otaibi", FullNameAr = "خالد العتيبي", Nationality = "Saudi", NationalId = "1065432109", Department = "Manufacturing", Designation = "Production Manager", BasicSalary = 16000, HousingAllowance = 4000, TransportAllowance = 500 },
                new() { EmployeeNumber = "D365-002", FullName = "Sara Al-Dosari", FullNameAr = "سارة الدوسري", Nationality = "Saudi", NationalId = "1054321098", Department = "Quality", Designation = "QA Specialist", BasicSalary = 11000, HousingAllowance = 2750, TransportAllowance = 400 },
                new() { EmployeeNumber = "D365-003", FullName = "Ali Hussain", Nationality = "Pakistani", IqamaNumber = "2567890123", Department = "Logistics", Designation = "Warehouse Supervisor", BasicSalary = 7000, HousingAllowance = 1750, TransportAllowance = 350 },
                new() { EmployeeNumber = "D365-004", FullName = "Nora Al-Mutairi", FullNameAr = "نورة المطيري", Nationality = "Saudi", NationalId = "1043210987", Department = "Finance", Designation = "Financial Analyst", BasicSalary = 13000, HousingAllowance = 3250, TransportAllowance = 450 },
            };
        }

        private Employee MapD365WorkerToLocal(dynamic worker, string userId)
        {
            return new Employee
            {
                EmployeeNumber = $"D365-{worker.PersonnelNumber}",
                FullName = worker.Name?.ToString() ?? "",
                BasicSalary = 0,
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
