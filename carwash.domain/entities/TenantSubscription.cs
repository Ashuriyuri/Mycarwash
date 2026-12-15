using System;

namespace carwash.domain.entities
{
    public class TenantSubscription
    {
        public int Id { get; set; }
        public int CompanyId { get; set; }
        public Company? Company { get; set; }

        public int SubscriptionPlanId { get; set; }
        public SubscriptionPlan? SubscriptionPlan { get; set; }

        public string BillingPeriod { get; set; } = "Monthly"; // Monthly, Yearly
        public decimal Amount { get; set; }
        public DateTime StartDate { get; set; } = DateTime.UtcNow;
        public DateTime EndDate { get; set; } = DateTime.UtcNow.AddMonths(1);
        public DateTime NextBillingDate { get; set; } = DateTime.UtcNow.AddMonths(1);

        public string Status { get; set; } = "Active"; // Active, Pending, Expired, Cancelled
        public string PaymentStatus { get; set; } = "Pending"; // Paid, Pending, Due, Overdue

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
