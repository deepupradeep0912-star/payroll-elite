using Newtonsoft.Json;

namespace PayrollApp.API.Models
{
    public class LoginHistory
    {
        [JsonProperty("id")]
        public Guid? Id { get; set; }

        [JsonProperty("user_id")]
        public Guid? UserId { get; set; }

        [JsonProperty("email")]
        public string Email { get; set; } = string.Empty;

        [JsonProperty("login_time")]
        public DateTime LoginTime { get; set; } = DateTime.UtcNow;

        [JsonProperty("ip_address")]
        public string? IpAddress { get; set; }

        [JsonProperty("status")]
        public string Status { get; set; } = "success";

        [JsonProperty("user_agent")]
        public string? UserAgent { get; set; }
    }
}
