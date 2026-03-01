using PayrollApp.API.Models;
using Newtonsoft.Json;
using System.Text;

namespace PayrollApp.API.Services
{
    /// <summary>
    /// Handles user authentication via Supabase GoTrue (Auth).
    /// </summary>
    public class AuthService
    {
        private readonly HttpClient _httpClient;
        private readonly string _supabaseUrl;
        private readonly string _anonKey;
        private readonly ILogger<AuthService> _logger;
        private readonly SupabaseService _supabaseService;

        public AuthService(IConfiguration configuration, ILogger<AuthService> logger, SupabaseService supabaseService)
        {
            _supabaseUrl = configuration["Supabase:Url"] ?? "";
            _anonKey = configuration["Supabase:AnonKey"] ?? "";
            _logger = logger;
            _supabaseService = supabaseService;

            _httpClient = new HttpClient();
            _httpClient.DefaultRequestHeaders.Add("apikey", _anonKey);
        }

        private string AuthUrl => $"{_supabaseUrl}/auth/v1";

        public async Task<AuthResponse> Login(LoginRequest request, string? ipAddress = null, string? userAgent = null)
        {
            try
            {
                var payload = JsonConvert.SerializeObject(new
                {
                    email = request.Email,
                    password = request.Password
                });
                var content = new StringContent(payload, Encoding.UTF8, "application/json");

                var response = await _httpClient.PostAsync($"{AuthUrl}/token?grant_type=password", content);
                var json = await response.Content.ReadAsStringAsync();

                if (!response.IsSuccessStatusCode)
                {
                    _logger.LogWarning("Login failed for {Email}: {Response}", request.Email, json);

                    // Log failed attempt
                    await LogLoginHistory(null, request.Email, "failed", ipAddress, userAgent);

                    var error = JsonConvert.DeserializeAnonymousType(json, new { error_description = "", msg = "" });
                    return new AuthResponse
                    {
                        Success = false,
                        ErrorMessage = error?.error_description ?? error?.msg ?? "Login failed"
                    };
                }

                dynamic result = JsonConvert.DeserializeObject(json)!;
                string userId = result.user?.id;

                // Log successful attempt
                await LogLoginHistory(userId, request.Email, "success", ipAddress, userAgent);

                return new AuthResponse
                {
                    Success = true,
                    Token = result.access_token,
                    RefreshToken = result.refresh_token,
                    UserId = userId,
                    Email = result.user?.email,
                    FullName = result.user?.user_metadata?.full_name,
                    ExpiresAt = DateTime.UtcNow.AddSeconds((double)(result.expires_in ?? 3600))
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Login error for {Email}", request.Email);
                return new AuthResponse { Success = false, ErrorMessage = "An unexpected error occurred" };
            }
        }

        private async Task LogLoginHistory(string? userId, string email, string status, string? ipAddress, string? userAgent)
        {
            try
            {
                var history = new LoginHistory
                {
                    UserId = string.IsNullOrEmpty(userId) ? null : Guid.Parse(userId),
                    Email = email,
                    Status = status,
                    IpAddress = ipAddress,
                    UserAgent = userAgent,
                    LoginTime = DateTime.UtcNow
                };

                await _supabaseService.Insert("login_history", history);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to log login history for {Email}", email);
                // Don't fail the login if logging fails
            }
        }

        public async Task<AuthResponse> Register(RegisterRequest request)
        {
            try
            {
                var payload = JsonConvert.SerializeObject(new
                {
                    email = request.Email,
                    password = request.Password,
                    data = new { full_name = request.FullName ?? request.Email.Split('@')[0] }
                });
                var content = new StringContent(payload, Encoding.UTF8, "application/json");

                var response = await _httpClient.PostAsync($"{AuthUrl}/signup", content);
                var json = await response.Content.ReadAsStringAsync();

                if (!response.IsSuccessStatusCode)
                {
                    _logger.LogWarning("Registration failed for {Email}: {Response}", request.Email, json);
                    var error = JsonConvert.DeserializeAnonymousType(json, new { msg = "" });
                    return new AuthResponse
                    {
                        Success = false,
                        ErrorMessage = error?.msg ?? "Registration failed"
                    };
                }

                dynamic result = JsonConvert.DeserializeObject(json)!;
                return new AuthResponse
                {
                    Success = true,
                    Token = result.access_token,
                    RefreshToken = result.refresh_token,
                    UserId = result.id?.ToString() ?? result.user?.id?.ToString(),
                    Email = request.Email,
                    FullName = request.FullName
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Registration error for {Email}", request.Email);
                return new AuthResponse { Success = false, ErrorMessage = "An unexpected error occurred" };
            }
        }

        public async Task<bool> Logout(string accessToken)
        {
            try
            {
                var request = new HttpRequestMessage(HttpMethod.Post, $"{AuthUrl}/logout");
                request.Headers.Add("Authorization", $"Bearer {accessToken}");
                var response = await _httpClient.SendAsync(request);
                return response.IsSuccessStatusCode;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Logout error");
                return false;
            }
        }
    }
}
