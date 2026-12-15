using System;

namespace carwash.domain.entities
{
    public class Activity
    {
        public int ActivityId { get; set; }
        public string ActivityType { get; set; } = "Call"; // Call, Inspection, Wash Update, Service Reminder
        public string Subject { get; set; } = string.Empty;
        public string? Description { get; set; }

        public int? CustomerId { get; set; }
        public Customer? Customer { get; set; }

        public int? AssignedEmployeeId { get; set; }
        public Employee? AssignedEmployee { get; set; }

        public int? BranchId { get; set; }
        public Branch? Branch { get; set; }

        public string Status { get; set; } = "Pending"; // Pending, In Progress, Completed, Cancelled
        public DateTime? DueDate { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
