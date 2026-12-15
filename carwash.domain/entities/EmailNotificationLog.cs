using System;

namespace carwash.domain.entities
{
    public class EmailNotificationLog
    {
        public int Id { get; set; }
        public int? CompanyId { get; set; }
        public string RecipientEmail { get; set; } = string.Empty;
        public string Subject { get; set; } = string.Empty;
        public string Body { get; set; } = string.Empty;
        public string NotificationType { get; set; } = "ManualReminder"; // UpcomingReminder, DueReminder, OverdueReminder, ManualReminder
        public string Status { get; set; } = "Sent"; // Sent, Failed, Accepted
        public DateTime SentAt { get; set; } = DateTime.UtcNow;
        public string? ErrorMessage { get; set; }
        public string TriggeredBy { get; set; } = "SuperAdmin";
    }
}
