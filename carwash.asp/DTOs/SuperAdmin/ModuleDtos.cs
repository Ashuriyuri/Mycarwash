using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace carwash.asp.DTOs.SuperAdmin
{
    // Tenant DTOs
    public class CreateTenantRequestDto
    {
        [Required(ErrorMessage = "Company Name is required.")]
        [MaxLength(200)]
        public string CompanyName { get; set; } = string.Empty;

        public string? CompanyCode { get; set; }

        public string? OwnerName { get; set; }

        public string CompanyType { get; set; } = "Micro Company"; // Micro Company, Big Company, Multi-Branch Company

        [EmailAddress(ErrorMessage = "Invalid Business Email.")]
        public string? BusinessEmail { get; set; }

        public string? ContactNumber { get; set; }
        public string? BusinessAddress { get; set; }

        // Initial Subscription
        [Required(ErrorMessage = "Subscription Plan is required.")]
        public string SubscriptionPlanCode { get; set; } = "BASIC"; // BASIC, PLATINUM, GOLD

        public string BillingPeriod { get; set; } = "Monthly"; // Monthly, Yearly
        public DateTime? SubscriptionStartDate { get; set; }
        public DateTime? SubscriptionExpirationDate { get; set; }
        public bool ProvisionDatabase { get; set; } = true;

        // Initial Tenant Admin Credentials
        [Required(ErrorMessage = "Tenant Admin Email is required.")]
        [EmailAddress]
        public string AdminEmail { get; set; } = string.Empty;

        public string AdminPassword { get; set; } = "TenantAdmin123!";
    }

    public class UpdateTenantRequestDto
    {
        [Required]
        [MaxLength(200)]
        public string CompanyName { get; set; } = string.Empty;

        public string? OwnerName { get; set; }
        public string? CompanyType { get; set; }
        public string? BusinessEmail { get; set; }
        public string? ContactNumber { get; set; }
        public string? BusinessAddress { get; set; }
        public string? AccountStatus { get; set; }
    }

    public class TenantResponseDto
    {
        public int CompanyId { get; set; }
        public string CompanyCode { get; set; } = string.Empty;
        public string CompanyName { get; set; } = string.Empty;
        public string? OwnerName { get; set; }
        public string? AdminEmail { get; set; }
        public string? CompanyType { get; set; }
        public string? BusinessEmail { get; set; }
        public string? ContactNumber { get; set; }
        public string? BusinessAddress { get; set; }
        public bool IsActive { get; set; }
        public string AccountStatus { get; set; } = "Active"; // Active, Inactive, Suspended, Archived
        public DateTime CreatedAt { get; set; }

        public int? SubscriptionId { get; set; }
        public string CurrentPlanName { get; set; } = "None";
        public string CurrentPlanCode { get; set; } = "NONE";
        public string SubscriptionStatus { get; set; } = "Inactive"; // Active, Expired, Deactivated, Cancelled
        public string PaymentStatus { get; set; } = "Pending";
        public DateTime? SubscriptionStartDate { get; set; }
        public DateTime? SubscriptionEndDate { get; set; }
        public decimal SubscriptionAmount { get; set; }
        public string BillingPeriod { get; set; } = "Monthly";
        public bool AllowsBranchManagement { get; set; }
        public int MaxBranches { get; set; }
        public int BranchCount { get; set; }

        public string DatabaseServer { get; set; } = string.Empty;
        public string DatabaseName { get; set; } = string.Empty;
        public bool DatabaseProvisioned { get; set; } = true;

        public List<string> Branches { get; set; } = new();
        public List<string> AvailableModules { get; set; } = new();
    }

    public class SendEmailDispatchDto
    {
        public int CompanyId { get; set; }
        public string RecipientEmail { get; set; } = string.Empty;
        public string EmailTemplate { get; set; } = "Custom";
        public string Subject { get; set; } = string.Empty;
        public string Body { get; set; } = string.Empty;
    }

    public class SuperAdminSendEmailDto
    {
        public int? CompanyId { get; set; }
        public bool BroadcastAllActive { get; set; }
        public string? RecipientEmail { get; set; }
        public string EmailTemplate { get; set; } = "Custom";
        public string Subject { get; set; } = string.Empty;
        public string Body { get; set; } = string.Empty;
    }

    public class MarkEmailReadDto
    {
        public bool IsRead { get; set; } = true;
    }

    // Subscription Plan DTOs
    public class SubscriptionPlanDto
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Code { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public decimal PriceMonthly { get; set; }
        public decimal PriceYearly { get; set; }
        public string Duration { get; set; } = "Monthly";
        public int MaxBranches { get; set; }
        public bool AllowsBranchManagement { get; set; }
        public List<string> IncludedModules { get; set; } = new();
        public List<string> ConfigurableEntitlements { get; set; } = new();
        public bool IsActive { get; set; }
    }

    public class CreateSubscriptionPlanDto
    {
        [Required]
        [MaxLength(100)]
        public string Name { get; set; } = string.Empty;

        [Required]
        [MaxLength(50)]
        public string Code { get; set; } = string.Empty;

        public string Description { get; set; } = string.Empty;
        public decimal PriceMonthly { get; set; }
        public decimal PriceYearly { get; set; }
        public string Duration { get; set; } = "Monthly";
        public int MaxBranches { get; set; } = 1;
        public bool AllowsBranchManagement { get; set; }
        public List<string>? IncludedModules { get; set; }
        public List<string>? ConfigurableEntitlements { get; set; }
        public bool IsActive { get; set; } = true;
    }

    public class UpdateSubscriptionPlanDto
    {
        [Required]
        [MaxLength(100)]
        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public decimal PriceMonthly { get; set; }
        public decimal PriceYearly { get; set; }
        public string Duration { get; set; } = "Monthly";
        public int MaxBranches { get; set; }
        public bool AllowsBranchManagement { get; set; }
        public List<string>? IncludedModules { get; set; }
        public List<string>? ConfigurableEntitlements { get; set; }
        public bool? IsActive { get; set; }
    }

    public class UpdateSubscriptionStatusDto
    {
        public string Status { get; set; } = "Active"; // Active, Expired, Deactivated, Cancelled
        public DateTime? EndDate { get; set; }
    }

    public class AssignSubscriptionDto
    {
        public int CompanyId { get; set; }
        public int SubscriptionPlanId { get; set; }
        public string BillingPeriod { get; set; } = "Monthly";
    }

    // Subscription Overview DTO
    public class SubscriptionOverviewDto
    {
        public int TotalSubscriptions { get; set; }
        public int ActiveSubscriptions { get; set; }
        public int ExpiringSoonSubscriptions { get; set; } // within 30 days
        public int ExpiredSubscriptions { get; set; }
        public int DeactivatedSubscriptions { get; set; }
        public decimal MonthlyRecurringRevenue { get; set; }
        public decimal TotalCollectedRevenue { get; set; }
        public int BasicPlansCount { get; set; }
        public int PlatinumPlansCount { get; set; }
        public int GoldPlansCount { get; set; }
        public int PendingPaymentsCount { get; set; }
    }

    // Tenant Subscription Detailed DTO
    public class TenantSubscriptionResponseDto
    {
        public int Id { get; set; }
        public int CompanyId { get; set; }
        public string CompanyCode { get; set; } = string.Empty;
        public string CompanyName { get; set; } = string.Empty;
        public string? OwnerName { get; set; }
        public string? AdminEmail { get; set; }
        public int SubscriptionPlanId { get; set; }
        public string PlanName { get; set; } = string.Empty;
        public string PlanCode { get; set; } = string.Empty;
        public string BillingPeriod { get; set; } = "Monthly";
        public decimal Amount { get; set; }
        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
        public DateTime NextBillingDate { get; set; }
        public string Status { get; set; } = "Active"; // Active, Expired, Deactivated, Cancelled
        public string PaymentStatus { get; set; } = "Pending"; // Paid, Pending, Due, Overdue
        public int MaxBranches { get; set; }
        public int BranchCount { get; set; }
        public int DaysRemaining { get; set; }
        public bool IsExpiringSoon { get; set; } // <= 7 days
        public bool IsExpired { get; set; }
        public List<string> IncludedModules { get; set; } = new();
        public List<SubscriptionPaymentResponseDto> Payments { get; set; } = new();
        public DateTime CreatedAt { get; set; }
    }

    // Create Tenant Subscription (Controlled process - establishes valid DB relationship without manual 'Assign' button)
    public class CreateTenantSubscriptionRequestDto
    {
        [Required]
        public int CompanyId { get; set; }

        [Required]
        public int SubscriptionPlanId { get; set; }

        public string BillingPeriod { get; set; } = "Monthly"; // Monthly, Yearly
        public decimal? Amount { get; set; }
        public DateTime? StartDate { get; set; }
        public DateTime? EndDate { get; set; }
        public string PaymentStatus { get; set; } = "Paid"; // Paid, Pending
        public string? PaymentMethod { get; set; } = "Cash";
        public string? PaymentReference { get; set; }
        public string? Notes { get; set; }
    }

    // Update Tenant Subscription (Preserves historical payments)
    public class UpdateTenantSubscriptionRequestDto
    {
        public string? BillingPeriod { get; set; }
        public decimal? Amount { get; set; }
        public DateTime? StartDate { get; set; }
        public DateTime? EndDate { get; set; }
        public DateTime? NextBillingDate { get; set; }
        public string? Status { get; set; }
        public string? PaymentStatus { get; set; }
        public string? Notes { get; set; }
    }

    // Payment Monitoring DTOs
    public class RecordPaymentRequestDto
    {
        public int TenantSubscriptionId { get; set; }
        public decimal Amount { get; set; }
        public DateTime? PaymentDate { get; set; }
        public DateTime? DueDate { get; set; }
        public string PaymentStatus { get; set; } = "Paid";
        public string PaymentMethod { get; set; } = "BankTransfer"; // BankTransfer, Card, Cash, GCash, Stripe, Check
        public string? PaymentReference { get; set; }
        public string? Notes { get; set; }
    }

    public class SubscriptionPaymentResponseDto
    {
        public int Id { get; set; }
        public int TenantSubscriptionId { get; set; }
        public int CompanyId { get; set; }
        public string CompanyName { get; set; } = string.Empty;
        public string CompanyEmail { get; set; } = string.Empty;
        public string SubscriptionPlan { get; set; } = string.Empty;
        public decimal Amount { get; set; }
        public string BillingPeriod { get; set; } = "Monthly";
        public DateTime DueDate { get; set; }
        public DateTime? PaymentDate { get; set; }
        public string PaymentStatus { get; set; } = "Pending";
        public string? PaymentReference { get; set; }
        public string? PaymentMethod { get; set; }
    }

    // Email Notification DTOs
    public class SendEmailReminderRequestDto
    {
        public int CompanyId { get; set; }
        public string Subject { get; set; } = "Carwash CRM – Subscription Payment Reminder";
        public string? CustomMessage { get; set; }
    }

    // Terms and Conditions DTOs
    public class CreateTermsRequestDto
    {
        [Required]
        [MaxLength(200)]
        public string Title { get; set; } = string.Empty;

        [Required]
        public string Content { get; set; } = string.Empty;

        [Required]
        public string Version { get; set; } = "1.0";

        public DateTime EffectiveDate { get; set; } = DateTime.UtcNow;
    }

    // Setting DTO
    public class UpdateSettingDto
    {
        [Required]
        public string Key { get; set; } = string.Empty;

        [Required]
        public string Value { get; set; } = string.Empty;
    }
}
