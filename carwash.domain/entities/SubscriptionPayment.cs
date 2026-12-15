using System;

namespace carwash.domain.entities
{
    public class SubscriptionPayment
    {
        public int Id { get; set; }
        public int TenantSubscriptionId { get; set; }
        public TenantSubscription? TenantSubscription { get; set; }

        public int CompanyId { get; set; }
        public Company? Company { get; set; }

        public decimal Amount { get; set; }
        public DateTime DueDate { get; set; }
        public DateTime? PaymentDate { get; set; }

        public string PaymentStatus { get; set; } = "Pending"; // Paid, Pending, Due, Overdue
        public string? PaymentReference { get; set; }
        public string? PaymentMethod { get; set; }
        public string? Notes { get; set; }
        public string? RecordedByUserId { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
