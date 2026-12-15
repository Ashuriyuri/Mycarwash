using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Carwash.Desktop.Models
{
    public class TenantDto
    {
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

        [JsonPropertyName("companyType")]
        public string? CompanyType { get; set; }

        [JsonPropertyName("contactNumber")]
        public string? ContactNumber { get; set; }

        [JsonPropertyName("businessEmail")]
        public string? BusinessEmail { get; set; }

        [JsonPropertyName("businessAddress")]
        public string? BusinessAddress { get; set; }

        [JsonPropertyName("isActive")]
        public bool IsActive { get; set; }

        [JsonPropertyName("accountStatus")]
        public string AccountStatus { get; set; } = "Active";

        [JsonPropertyName("subscriptionStatus")]
        public string SubscriptionStatus { get; set; } = "Active";

        [JsonPropertyName("currentPlanName")]
        public string? CurrentPlanName { get; set; }

        public string SubscriptionPlan => CurrentPlanName ?? Subscription?.PlanName ?? "Basic Plan";

        [JsonPropertyName("subscriptionId")]
        public int? SubscriptionId { get; set; }

        [JsonPropertyName("subscriptionAmount")]
        public decimal SubscriptionAmount { get; set; }

        [JsonPropertyName("billingPeriod")]
        public string BillingPeriod { get; set; } = "Monthly";

        [JsonPropertyName("subscriptionStartDate")]
        public DateTime? SubscriptionStartDate { get; set; }

        [JsonPropertyName("subscriptionEndDate")]
        public DateTime? SubscriptionEndDate { get; set; }

        [JsonPropertyName("paymentStatus")]
        public string PaymentStatus { get; set; } = "Paid";

        [JsonPropertyName("branchCount")]
        public int BranchCount { get; set; }

        [JsonPropertyName("maxBranches")]
        public int MaxBranches { get; set; }

        [JsonPropertyName("allowsBranchManagement")]
        public bool AllowsBranchManagement { get; set; }

        [JsonPropertyName("databaseServer")]
        public string DatabaseServer { get; set; } = string.Empty;

        [JsonPropertyName("databaseName")]
        public string DatabaseName { get; set; } = string.Empty;

        [JsonPropertyName("branches")]
        public List<string> Branches { get; set; } = new();

        [JsonPropertyName("availableModules")]
        public List<string> AvailableModules { get; set; } = new();

        [JsonPropertyName("createdAt")]
        public DateTime CreatedAt { get; set; }

        // UI helper
        public string Status => AccountStatus;

        // Nested subscription DTO for backward compatibility
        [JsonPropertyName("subscription")]
        public TenantSubscriptionDto? Subscription { get; set; }
    }

    public class TenantAuditLogDto
    {
        [JsonPropertyName("id")]
        public int Id { get; set; }

        [JsonPropertyName("action")]
        public string Action { get; set; } = string.Empty;

        [JsonPropertyName("performedByEmail")]
        public string? PerformedByEmail { get; set; }

        [JsonPropertyName("status")]
        public string Status { get; set; } = "Success";

        [JsonPropertyName("details")]
        public string? Details { get; set; }

        [JsonPropertyName("timestamp")]
        public DateTime Timestamp { get; set; }
    }

    public class EmailLogDto
    {
        [JsonPropertyName("id")]
        public int Id { get; set; }

        [JsonPropertyName("companyId")]
        public int? CompanyId { get; set; }

        [JsonPropertyName("recipientEmail")]
        public string RecipientEmail { get; set; } = string.Empty;

        [JsonPropertyName("subject")]
        public string Subject { get; set; } = string.Empty;

        [JsonPropertyName("body")]
        public string? Body { get; set; }

        [JsonPropertyName("notificationType")]
        public string NotificationType { get; set; } = string.Empty;

        [JsonPropertyName("status")]
        public string Status { get; set; } = "Sent";

        [JsonPropertyName("errorMessage")]
        public string? ErrorMessage { get; set; }

        [JsonPropertyName("sentAt")]
        public DateTime SentAt { get; set; }

        [JsonPropertyName("triggeredBy")]
        public string? TriggeredBy { get; set; }

        [JsonPropertyName("companyName")]
        public string CompanyName { get; set; } = string.Empty;

        [JsonPropertyName("companyCode")]
        public string CompanyCode { get; set; } = string.Empty;

        [JsonPropertyName("direction")]
        public string Direction { get; set; } = "Outgoing";

        [JsonPropertyName("senderEmail")]
        public string SenderEmail { get; set; } = string.Empty;

        [JsonPropertyName("isRead")]
        public bool IsRead { get; set; } = true;
    }
}
