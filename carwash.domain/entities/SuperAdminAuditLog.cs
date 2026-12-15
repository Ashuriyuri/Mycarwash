using System;

namespace carwash.domain.entities
{
    public class SuperAdminAuditLog
    {
        public int Id { get; set; }
        public string UserId { get; set; } = string.Empty;
        public string UserEmail { get; set; } = string.Empty;
        public string Action { get; set; } = string.Empty;
        public string TargetRecord { get; set; } = string.Empty;
        public string Result { get; set; } = string.Empty;
        public string? Details { get; set; }
        public string? IpAddress { get; set; }
        public DateTime TimestampUtc { get; set; } = DateTime.UtcNow;
    }
}
