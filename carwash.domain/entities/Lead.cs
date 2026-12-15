using System;

namespace carwash.domain.entities
{
    public class Lead
    {
        public int LeadId { get; set; }
        public string LeadCode { get; set; } = string.Empty;
        public string CustomerName { get; set; } = string.Empty;
        public string ContactNumber { get; set; } = string.Empty;
        public string? EmailAddress { get; set; }
        public string? VehicleModel { get; set; }
        public decimal EstimatedValue { get; set; }
        public string LeadSource { get; set; } = "Walk-in";
        public string Status { get; set; } = "New";
        public string? Notes { get; set; }

        public int? AssignedEmployeeId { get; set; }
        public Employee? AssignedEmployee { get; set; }

        public int? BranchId { get; set; }
        public Branch? Branch { get; set; }

        public int? ConvertedCustomerId { get; set; }
        public Customer? ConvertedCustomer { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime? UpdatedAt { get; set; }
    }
}
