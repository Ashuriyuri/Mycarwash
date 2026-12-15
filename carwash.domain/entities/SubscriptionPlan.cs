using System;
using System.Collections.Generic;

namespace carwash.domain.entities
{
    public class SubscriptionPlan
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Code { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public decimal PriceMonthly { get; set; }
        public decimal PriceYearly { get; set; }
        public int MaxBranches { get; set; }
        public bool AllowsBranchManagement { get; set; }
        public bool IsActive { get; set; } = true;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public ICollection<SubscriptionPlanEntitlement> Entitlements { get; set; } = new List<SubscriptionPlanEntitlement>();
    }
}
