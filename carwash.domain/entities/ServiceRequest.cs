using System;

namespace carwash.domain.entities
{
    public class ServiceRequest
    {
        public int ServiceRequestId { get; set; }
        public string RequestCode { get; set; } = string.Empty;

        public int CustomerId { get; set; }
        public Customer? Customer { get; set; }

        public DateTime PreferredDate { get; set; }
        public string? Description { get; set; }
        public string Status { get; set; } = "Pending"; // Pending, Approved, In Progress, Resolved, Cancelled

        public int? AssignedEmployeeId { get; set; }
        public Employee? AssignedEmployee { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
