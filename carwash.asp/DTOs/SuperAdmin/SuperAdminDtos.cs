using System.ComponentModel.DataAnnotations;

namespace carwash.asp.DTOs.SuperAdmin
{
    public class SuperAdminInitRequestDto
    {
        [Required(ErrorMessage = "Email is required.")]
        [EmailAddress(ErrorMessage = "Invalid email format.")]
        public string Email { get; set; } = string.Empty;

        [Required(ErrorMessage = "Password is required.")]
        [MinLength(8, ErrorMessage = "Password must be at least 8 characters long.")]
        public string Password { get; set; } = string.Empty;

        [Required(ErrorMessage = "Confirm Password is required.")]
        [Compare(nameof(Password), ErrorMessage = "Passwords do not match.")]
        public string ConfirmPassword { get; set; } = string.Empty;
    }

    public class SuperAdminLoginRequestDto
    {
        [Required(ErrorMessage = "Email is required.")]
        [EmailAddress(ErrorMessage = "Invalid email format.")]
        public string Email { get; set; } = string.Empty;

        [Required(ErrorMessage = "Password is required.")]
        public string Password { get; set; } = string.Empty;
    }

    public class SuperAdminLoginResponseDto
    {
        public string Token { get; set; } = string.Empty;
        public string TokenType { get; set; } = "Bearer";
        public DateTime ExpiresAtUtc { get; set; }
        public string UserId { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string Role { get; set; } = "SuperAdmin";
        public bool MustChangePassword { get; set; } = false;
        public int? CompanyId { get; set; }
        public string? CompanyCode { get; set; }
        public string? CompanyName { get; set; }
        public string? PlanCode { get; set; }
        public string? PlanName { get; set; }
        public string? DatabaseName { get; set; }
        public string? BranchName { get; set; }
        public List<string> EnabledModules { get; set; } = new();
    }

    public class SuperAdminProfileResponseDto
    {
        public string UserId { get; set; } = string.Empty;
        public string? UserName { get; set; }
        public string? Email { get; set; }
        public string? PhoneNumber { get; set; }
        public bool EmailConfirmed { get; set; }
        public bool TwoFactorEnabled { get; set; }
        public bool LockoutEnabled { get; set; }
        public string AccountStatus { get; set; } = "Active";
        public IList<string> Roles { get; set; } = new List<string>();
    }

    public class SuperAdminUpdateProfileDto
    {
        [Phone(ErrorMessage = "Invalid phone number format.")]
        public string? PhoneNumber { get; set; }
    }

    public class SuperAdminChangePasswordDto
    {
        [Required(ErrorMessage = "Current password is required.")]
        public string CurrentPassword { get; set; } = string.Empty;

        [Required(ErrorMessage = "New password is required.")]
        [MinLength(8, ErrorMessage = "New password must be at least 8 characters long.")]
        public string NewPassword { get; set; } = string.Empty;

        [Required(ErrorMessage = "Confirm new password is required.")]
        [Compare(nameof(NewPassword), ErrorMessage = "Passwords do not match.")]
        public string ConfirmNewPassword { get; set; } = string.Empty;
    }

    public class SuperAdminDashboardResponseDto
    {
        public string PlatformName { get; set; } = "Carwash CRM";
        public string PlatformStatus { get; set; } = "Operational";
        public int TotalTenants { get; set; }
        public int ActiveTenants { get; set; }
        public int InactiveTenants { get; set; }
        public int TotalSubscriptions { get; set; }
        public int ActiveSubscriptions { get; set; }
        public int PendingPayments { get; set; }
        public int DuePayments { get; set; }
        public int OverduePayments { get; set; }
        public decimal TotalSubscriptionRevenue { get; set; }
        public int UpcomingSubscriptionExpirations { get; set; }
        public int ExpiredSubscriptions { get; set; }
        public int BasicPlansCount { get; set; }
        public int PlatinumPlansCount { get; set; }
        public int GoldPlansCount { get; set; }
        public int TotalRegisteredBranches { get; set; }
        public int TotalTenantInquiries { get; set; }
        public int UnreadTenantEmails { get; set; }
        public DateTime LastUpdatedUtc { get; set; } = DateTime.UtcNow;
        public List<AuditLogResponseDto> RecentActivities { get; set; } = new List<AuditLogResponseDto>();
        public List<RecentTenantSummaryDto> RecentTenants { get; set; } = new List<RecentTenantSummaryDto>();
        public List<RecentPaymentSummaryDto> RecentPayments { get; set; } = new List<RecentPaymentSummaryDto>();
        public List<ExpiringSubscriptionSummaryDto> ExpiringSubscriptionsList { get; set; } = new List<ExpiringSubscriptionSummaryDto>();
    }

    public class RecentTenantSummaryDto
    {
        public int CompanyId { get; set; }
        public string CompanyCode { get; set; } = string.Empty;
        public string CompanyName { get; set; } = string.Empty;
        public string CompanyType { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
    }

    public class RecentPaymentSummaryDto
    {
        public int PaymentId { get; set; }
        public string CompanyName { get; set; } = string.Empty;
        public decimal Amount { get; set; }
        public DateTime PaymentDate { get; set; }
        public string PaymentStatus { get; set; } = string.Empty;
        public string? ReferenceNumber { get; set; }
    }

    public class ExpiringSubscriptionSummaryDto
    {
        public int SubscriptionId { get; set; }
        public string CompanyName { get; set; } = string.Empty;
        public string PlanName { get; set; } = string.Empty;
        public DateTime EndDate { get; set; }
        public int DaysRemaining { get; set; }
    }

    public class AuditLogResponseDto
    {
        public int Id { get; set; }
        public string UserId { get; set; } = string.Empty;
        public string UserEmail { get; set; } = string.Empty;
        public string Action { get; set; } = string.Empty;
        public string TargetRecord { get; set; } = string.Empty;
        public string Result { get; set; } = string.Empty;
        public string? Details { get; set; }
        public string? IpAddress { get; set; }
        public DateTime TimestampUtc { get; set; }
    }
}
