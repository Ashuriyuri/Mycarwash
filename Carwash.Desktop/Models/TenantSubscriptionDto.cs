using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Carwash.Desktop.Models
{
    public class TenantSubscriptionDto
    {
        [JsonPropertyName("id")]
        public int Id { get; set; }

        [JsonPropertyName("companyId")]
        public int CompanyId { get; set; }

        [JsonPropertyName("companyCode")]
        public string CompanyCode { get; set; } = string.Empty;

        [JsonPropertyName("companyName")]
        public string CompanyName { get; set; } = string.Empty;

        [JsonPropertyName("ownerName")]
        public string? OwnerName { get; set; }

        [JsonPropertyName("adminEmail")]
        public string? AdminEmail { get; set; }

        [JsonPropertyName("subscriptionPlanId")]
        public int SubscriptionPlanId { get; set; }

        [JsonPropertyName("planName")]
        public string? PlanName { get; set; }

        [JsonPropertyName("planCode")]
        public string PlanCode { get; set; } = string.Empty;

        [JsonPropertyName("billingPeriod")]
        public string BillingPeriod { get; set; } = "Monthly";

        [JsonPropertyName("amount")]
        public decimal Amount { get; set; }

        [JsonPropertyName("startDate")]
        public DateTime? StartDate { get; set; }

        [JsonPropertyName("endDate")]
        public DateTime? EndDate { get; set; }

        [JsonPropertyName("validUntil")]
        public DateTime? ValidUntil { get => EndDate; set => EndDate = value; }

        [JsonPropertyName("nextBillingDate")]
        public DateTime? NextBillingDate { get; set; }

        [JsonPropertyName("status")]
        public string Status { get; set; } = "Active";

        [JsonPropertyName("paymentStatus")]
        public string PaymentStatus { get; set; } = "Pending";

        [JsonPropertyName("maxBranches")]
        public int MaxBranches { get; set; }

        [JsonPropertyName("branchCount")]
        public int BranchCount { get; set; }

        [JsonPropertyName("daysRemaining")]
        public int DaysRemaining { get; set; }

        [JsonPropertyName("isExpiringSoon")]
        public bool IsExpiringSoon { get; set; }

        [JsonPropertyName("isExpired")]
        public bool IsExpired { get; set; }

        [JsonPropertyName("includedModules")]
        public List<string> IncludedModules { get; set; } = new();

        [JsonPropertyName("payments")]
        public List<SubscriptionPaymentDto> Payments { get; set; } = new();

        [JsonPropertyName("createdAt")]
        public DateTime CreatedAt { get; set; }
    }
}
