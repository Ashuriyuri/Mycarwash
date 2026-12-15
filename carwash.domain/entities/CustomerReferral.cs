using System;

namespace carwash.domain.entities
{
    public class CustomerReferral
    {
        public int ReferralId { get; set; }

        public int ReferrerCustomerId { get; set; }
        public Customer? ReferrerCustomer { get; set; }

        public string ReferredCustomerName { get; set; } = string.Empty;
        public string? ReferredCustomerPhone { get; set; }

        public int? ReferredCustomerId { get; set; }
        public Customer? ReferredCustomer { get; set; }

        public string? RewardDescription { get; set; }
        public string Status { get; set; } = "Pending"; // Pending, Qualified, Rewarded
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
