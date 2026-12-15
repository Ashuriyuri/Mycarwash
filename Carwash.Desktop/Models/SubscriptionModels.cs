using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Carwash.Desktop.Models
{
    public class SubscriptionOverviewDto
    {
        [JsonPropertyName("totalSubscriptions")]
        public int TotalSubscriptions { get; set; }

        [JsonPropertyName("activeSubscriptions")]
        public int ActiveSubscriptions { get; set; }

        [JsonPropertyName("expiringSoonSubscriptions")]
        public int ExpiringSoonSubscriptions { get; set; }

        [JsonPropertyName("expiredSubscriptions")]
        public int ExpiredSubscriptions { get; set; }

        [JsonPropertyName("deactivatedSubscriptions")]
        public int DeactivatedSubscriptions { get; set; }

        [JsonPropertyName("monthlyRecurringRevenue")]
        public decimal MonthlyRecurringRevenue { get; set; }

        [JsonPropertyName("totalCollectedRevenue")]
        public decimal TotalCollectedRevenue { get; set; }

        [JsonPropertyName("basicPlansCount")]
        public int BasicPlansCount { get; set; }

        [JsonPropertyName("platinumPlansCount")]
        public int PlatinumPlansCount { get; set; }

        [JsonPropertyName("goldPlansCount")]
        public int GoldPlansCount { get; set; }

        [JsonPropertyName("pendingPaymentsCount")]
        public int PendingPaymentsCount { get; set; }
    }

    public class SubscriptionPlanDto
    {
        [JsonPropertyName("id")]
        public int Id { get; set; }

        [JsonPropertyName("name")]
        public string Name { get; set; } = string.Empty;

        [JsonPropertyName("code")]
        public string Code { get; set; } = string.Empty;

        [JsonPropertyName("description")]
        public string Description { get; set; } = string.Empty;

        [JsonPropertyName("priceMonthly")]
        public decimal PriceMonthly { get; set; }

        [JsonPropertyName("priceYearly")]
        public decimal PriceYearly { get; set; }

        [JsonPropertyName("duration")]
        public string Duration { get; set; } = "Monthly";

        [JsonPropertyName("maxBranches")]
        public int MaxBranches { get; set; }

        [JsonPropertyName("allowsBranchManagement")]
        public bool AllowsBranchManagement { get; set; }

        [JsonPropertyName("includedModules")]
        public List<string> IncludedModules { get; set; } = new();

        [JsonPropertyName("configurableEntitlements")]
        public List<string> ConfigurableEntitlements { get; set; } = new();

        [JsonPropertyName("isActive")]
        public bool IsActive { get; set; }
    }

    public class SubscriptionPaymentDto
    {
        [JsonPropertyName("id")]
        public int Id { get; set; }

        [JsonPropertyName("tenantSubscriptionId")]
        public int TenantSubscriptionId { get; set; }

        [JsonPropertyName("companyId")]
        public int CompanyId { get; set; }

        [JsonPropertyName("companyName")]
        public string CompanyName { get; set; } = string.Empty;

        [JsonPropertyName("companyEmail")]
        public string CompanyEmail { get; set; } = string.Empty;

        [JsonPropertyName("subscriptionPlan")]
        public string SubscriptionPlan { get; set; } = string.Empty;

        [JsonPropertyName("amount")]
        public decimal Amount { get; set; }

        [JsonPropertyName("billingPeriod")]
        public string BillingPeriod { get; set; } = "Monthly";

        [JsonPropertyName("dueDate")]
        public DateTime DueDate { get; set; }

        [JsonPropertyName("paymentDate")]
        public DateTime? PaymentDate { get; set; }

        [JsonPropertyName("paymentStatus")]
        public string PaymentStatus { get; set; } = "Paid";

        [JsonPropertyName("paymentReference")]
        public string? PaymentReference { get; set; }

        [JsonPropertyName("paymentMethod")]
        public string? PaymentMethod { get; set; }

        [JsonPropertyName("notes")]
        public string? Notes { get; set; }
    }

    public class SubscriptionAuditHistoryDto
    {
        [JsonPropertyName("id")]
        public int Id { get; set; }

        [JsonPropertyName("timestamp")]
        public DateTime Timestamp { get; set; }

        [JsonPropertyName("userEmail")]
        public string UserEmail { get; set; } = string.Empty;

        [JsonPropertyName("action")]
        public string Action { get; set; } = string.Empty;

        [JsonPropertyName("target")]
        public string Target { get; set; } = string.Empty;

        [JsonPropertyName("result")]
        public string Result { get; set; } = string.Empty;

        [JsonPropertyName("details")]
        public string Details { get; set; } = string.Empty;
    }
}
