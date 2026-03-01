using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System.Text;

namespace PayrollApp.API.Services
{
    /// <summary>
    /// Wraps Supabase REST API calls for database CRUD operations.
    /// Uses direct HTTP calls to Supabase PostgREST endpoints.
    /// </summary>
    public class SupabaseService
    {
        private readonly HttpClient _httpClient;
        private readonly string _supabaseUrl;
        private readonly string _serviceRoleKey;
        private readonly ILogger<SupabaseService> _logger;

        public SupabaseService(IConfiguration configuration, ILogger<SupabaseService> logger)
        {
            _supabaseUrl = configuration["Supabase:Url"] ?? throw new ArgumentException("Supabase URL is required");
            _serviceRoleKey = configuration["Supabase:ServiceRoleKey"] ?? throw new ArgumentException("Supabase ServiceRoleKey is required");
            _logger = logger;

            _httpClient = new HttpClient();
            _httpClient.DefaultRequestHeaders.Add("apikey", _serviceRoleKey);
            _httpClient.DefaultRequestHeaders.Add("Authorization", $"Bearer {_serviceRoleKey}");
            _httpClient.DefaultRequestHeaders.Add("Prefer", "return=representation");
        }

        private string RestUrl => $"{_supabaseUrl}/rest/v1";

        // ── Generic CRUD ────────────────────────────────────────

        public async Task<List<T>> GetAll<T>(string table, string? userId = null, string? filter = null)
        {
            var url = $"{RestUrl}/{table}?select=*";
            if (!string.IsNullOrEmpty(userId))
                url += $"&user_id=eq.{userId}";
            if (!string.IsNullOrEmpty(filter))
                url += $"&{filter}";
            url += "&order=created_at.desc";

            var response = await _httpClient.GetAsync(url);
            var json = await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogError("Supabase GET {Table} failed: {Response}", table, json);
                return new List<T>();
            }

            return JsonConvert.DeserializeObject<List<T>>(json) ?? new List<T>();
        }

        public async Task<T?> GetById<T>(string table, string id) where T : class
        {
            var url = $"{RestUrl}/{table}?id=eq.{id}&select=*";
            var response = await _httpClient.GetAsync(url);
            var json = await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogError("Supabase GET {Table}/{Id} failed: {Response}", table, id, json);
                return null;
            }

            var items = JsonConvert.DeserializeObject<List<T>>(json);
            return items?.FirstOrDefault();
        }

        public async Task<T?> Insert<T>(string table, T item) where T : class
        {
            var json = JsonConvert.SerializeObject(item, new JsonSerializerSettings
            {
                NullValueHandling = NullValueHandling.Ignore
            });
            var content = new StringContent(json, Encoding.UTF8, "application/json");

            var response = await _httpClient.PostAsync($"{RestUrl}/{table}", content);
            var responseJson = await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogError("Supabase INSERT {Table} failed: {Response}", table, responseJson);
                return null;
            }

            var items = JsonConvert.DeserializeObject<List<T>>(responseJson);
            return items?.FirstOrDefault();
        }

        public async Task<T?> Update<T>(string table, string id, T item) where T : class
        {
            var json = JsonConvert.SerializeObject(item, new JsonSerializerSettings
            {
                NullValueHandling = NullValueHandling.Ignore
            });
            var content = new StringContent(json, Encoding.UTF8, "application/json");

            var request = new HttpRequestMessage(HttpMethod.Patch, $"{RestUrl}/{table}?id=eq.{id}")
            {
                Content = content
            };

            var response = await _httpClient.SendAsync(request);
            var responseJson = await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogError("Supabase UPDATE {Table}/{Id} failed: {Response}", table, id, responseJson);
                return null;
            }

            var items = JsonConvert.DeserializeObject<List<T>>(responseJson);
            return items?.FirstOrDefault();
        }

        public async Task<bool> Delete(string table, string id)
        {
            var request = new HttpRequestMessage(HttpMethod.Delete, $"{RestUrl}/{table}?id=eq.{id}");
            var response = await _httpClient.SendAsync(request);

            if (!response.IsSuccessStatusCode)
            {
                var responseJson = await response.Content.ReadAsStringAsync();
                _logger.LogError("Supabase DELETE {Table}/{Id} failed: {Response}", table, id, responseJson);
                return false;
            }

            return true;
        }

        // ── RPC Calls ──────────────────────────────────────────

        public async Task<JToken?> Rpc(string functionName, object? parameters = null)
        {
            var json = parameters != null
                ? JsonConvert.SerializeObject(parameters)
                : "{}";
            var content = new StringContent(json, Encoding.UTF8, "application/json");

            var response = await _httpClient.PostAsync($"{RestUrl}/rpc/{functionName}", content);
            var responseJson = await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogError("Supabase RPC {Function} failed: {Response}", functionName, responseJson);
                return null;
            }

            return JToken.Parse(responseJson);
        }
    }
}
