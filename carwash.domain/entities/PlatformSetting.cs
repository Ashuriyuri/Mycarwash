using System;

namespace carwash.domain.entities
{
    public class PlatformSetting
    {
        public int Id { get; set; }
        public string Key { get; set; } = string.Empty;
        public string Value { get; set; } = string.Empty;
        public string Category { get; set; } = "General"; // Smtp, Reminders, Backup, General
        public string? Description { get; set; }
        public DateTime LastUpdatedUtc { get; set; } = DateTime.UtcNow;
    }
}
