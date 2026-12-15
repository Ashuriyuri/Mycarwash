using System;

namespace carwash.domain.entities
{
    public class BackupHistory
    {
        public int Id { get; set; }
        public string FileName { get; set; } = string.Empty;
        public string BackupType { get; set; } = "MasterDatabase"; // MasterDatabase, TenantDatabase, FullScript
        public string TargetDatabase { get; set; } = string.Empty;
        public long FileSizeBytes { get; set; }
        public string Status { get; set; } = "Success"; // Success, Failed, Restored
        public string StorageLocation { get; set; } = string.Empty;
        public string CreatedByUserId { get; set; } = "SuperAdmin";
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public string? Details { get; set; }
    }
}
