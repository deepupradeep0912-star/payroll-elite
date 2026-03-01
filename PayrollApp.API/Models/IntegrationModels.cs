using Newtonsoft.Json;

namespace PayrollApp.API.Models
{
    public class IntegrationLog
    {
        [JsonProperty("id")]
        public string Id { get; set; } = string.Empty;

        [JsonProperty("integration_type")]
        public string IntegrationType { get; set; } = string.Empty; // "BusinessCentral" or "D365FinOps"

        [JsonProperty("direction")]
        public string Direction { get; set; } = string.Empty; // "push" or "pull"

        [JsonProperty("status")]
        public string Status { get; set; } = string.Empty; // "success", "failed", "in_progress"

        [JsonProperty("records_synced")]
        public int RecordsSynced { get; set; }

        [JsonProperty("error_message")]
        public string? ErrorMessage { get; set; }

        [JsonProperty("synced_at")]
        public DateTime? SyncedAt { get; set; }

        [JsonProperty("user_id")]
        public string? UserId { get; set; }
    }

    public class BcSyncResult
    {
        public bool Success { get; set; }
        public string Message { get; set; } = string.Empty;
        public int EmployeesSynced { get; set; }
        public int JournalsPosted { get; set; }
        public List<string> Errors { get; set; } = new();
        public DateTime SyncedAt { get; set; } = DateTime.UtcNow;
    }

    public class D365SyncResult
    {
        public bool Success { get; set; }
        public string Message { get; set; } = string.Empty;
        public int WorkersSynced { get; set; }
        public int PayrollRecordsSynced { get; set; }
        public List<string> Errors { get; set; } = new();
        public DateTime SyncedAt { get; set; } = DateTime.UtcNow;
    }

    public class IntegrationStatus
    {
        public string IntegrationType { get; set; } = string.Empty;
        public bool IsConnected { get; set; }
        public DateTime? LastSyncAt { get; set; }
        public string LastSyncStatus { get; set; } = "never";
        public int TotalSyncs { get; set; }
    }
}
