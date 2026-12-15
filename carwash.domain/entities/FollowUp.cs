using System;

namespace carwash.domain.entities
{
    public class FollowUp
    {
        public int FollowUpId { get; set; }
        public string Subject { get; set; } = string.Empty;
        public string? Notes { get; set; }

        public int? CustomerId { get; set; }
        public Customer? Customer { get; set; }

        public int? AssignedEmployeeId { get; set; }
        public Employee? AssignedEmployee { get; set; }

        public int? BranchId { get; set; }
        public Branch? Branch { get; set; }

        public DateTime ScheduledDate { get; set; }
        public string Status { get; set; } = "Scheduled"; // Scheduled, Completed, Overdue
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
