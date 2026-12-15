using System;

namespace carwash.domain.entities
{
    public class Opportunity
    {
        public int OpportunityId { get; set; }
        public string Title { get; set; } = string.Empty;

        public int? CustomerId { get; set; }
        public Customer? Customer { get; set; }

        public decimal EstimatedAmount { get; set; }
        public string Stage { get; set; } = "Prospecting";
        public int ProbabilityPercent { get; set; } = 50;
        public DateTime? ExpectedCloseDate { get; set; }

        public int? AssignedEmployeeId { get; set; }
        public Employee? AssignedEmployee { get; set; }

        public string? Notes { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
