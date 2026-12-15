using carwash.asp.Controllers.Auth;
using System;
using System.Linq;
using System.Threading.Tasks;
using carwash.asp.DTOs.SuperAdmin;
using carwash.infrastructure.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace carwash.asp.Controllers.SuperAdmin
{
    [ApiController]
    [Route("api/superadmin/dashboard")]
    [Authorize(Roles = AuthController.SuperAdminRoleName)]
    [Tags("Super Admin - Dashboard")]
    public class PlatformDashboardController : ControllerBase
    {
        private readonly MasterCrmDbContext _context;

        public PlatformDashboardController(MasterCrmDbContext context)
        {
            _context = context;
        }

        [HttpGet]
        public async Task<IActionResult> GetDashboardSummary()
        {
            var canConnect = await _context.Database.CanConnectAsync();

            var totalTenants = await _context.Companies.CountAsync();
            var activeTenants = await _context.Companies.CountAsync(c => c.IsActive);
            var inactiveTenants = await _context.Companies.CountAsync(c => !c.IsActive);

            var totalSubscriptions = await _context.TenantSubscriptions.CountAsync();
            var activeSubscriptions = await _context.TenantSubscriptions.CountAsync(s => s.Status == "Active");

            var pendingPayments = await _context.SubscriptionPayments.CountAsync(p => p.PaymentStatus == "Pending");
            var duePayments = await _context.SubscriptionPayments.CountAsync(p => p.PaymentStatus == "Due");
            var overduePayments = await _context.SubscriptionPayments.CountAsync(p => p.PaymentStatus == "Overdue");

            var totalRevenue = await _context.SubscriptionPayments
                .Where(p => p.PaymentStatus == "Paid")
                .SumAsync(p => (decimal?)p.Amount) ?? 0m;

            var now = DateTime.UtcNow;
            var thirtyDaysFromNow = now.AddDays(30);
            var upcomingExpirations = await _context.TenantSubscriptions
                .CountAsync(s => s.Status == "Active" && s.EndDate >= now && s.EndDate <= thirtyDaysFromNow);

            var expiredSubscriptions = await _context.TenantSubscriptions
                .CountAsync(s => s.Status == "Expired" || (s.Status == "Active" && s.EndDate < now));

            var basicCount = await _context.TenantSubscriptions
                .CountAsync(s => s.SubscriptionPlan != null && s.SubscriptionPlan.Code == "BASIC");
            var platinumCount = await _context.TenantSubscriptions
                .CountAsync(s => s.SubscriptionPlan != null && s.SubscriptionPlan.Code == "PLATINUM");
            var goldCount = await _context.TenantSubscriptions
                .CountAsync(s => s.SubscriptionPlan != null && s.SubscriptionPlan.Code == "GOLD");

            var totalBranches = await _context.Devices.CountAsync();
            var totalTenantInquiries = await _context.EmailNotificationLogs
                .CountAsync(e => e.TriggeredBy == "TenantAdmin" || e.NotificationType == "TenantInquiry");
            var unreadTenantEmails = await _context.EmailNotificationLogs
                .CountAsync(e => (e.TriggeredBy == "TenantAdmin" || e.NotificationType == "TenantInquiry") && e.Status != "Read");

            var recentAuditLogs = await _context.SuperAdminAuditLogs
                .OrderByDescending(a => a.TimestampUtc)
                .Take(10)
                .Select(a => new AuditLogResponseDto
                {
                    Id = a.Id,
                    UserId = a.UserId,
                    UserEmail = a.UserEmail,
                    Action = a.Action,
                    TargetRecord = a.TargetRecord,
                    Result = a.Result,
                    Details = a.Details,
                    IpAddress = a.IpAddress,
                    TimestampUtc = a.TimestampUtc
                })
                .ToListAsync();

            var recentTenants = await _context.Companies
                .OrderByDescending(c => c.CreatedAt)
                .Take(5)
                .Select(c => new RecentTenantSummaryDto
                {
                    CompanyId = c.CompanyId,
                    CompanyCode = c.CompanyCode,
                    CompanyName = c.CompanyName,
                    CompanyType = c.CompanyType ?? "Micro Company",
                    CreatedAt = c.CreatedAt
                })
                .ToListAsync();

            var recentPayments = await _context.SubscriptionPayments
                .Include(p => p.Company)
                .OrderByDescending(p => p.CreatedAt)
                .Take(5)
                .Select(p => new RecentPaymentSummaryDto
                {
                    PaymentId = p.Id,
                    CompanyName = p.Company != null ? p.Company.CompanyName : "Platform Tenant",
                    Amount = p.Amount,
                    PaymentDate = p.PaymentDate ?? p.CreatedAt,
                    PaymentStatus = p.PaymentStatus,
                    ReferenceNumber = p.PaymentReference
                })
                .ToListAsync();

            var expiringList = await _context.TenantSubscriptions
                .Include(s => s.Company)
                .Include(s => s.SubscriptionPlan)
                .Where(s => s.Status == "Active" && s.EndDate >= now && s.EndDate <= thirtyDaysFromNow)
                .OrderBy(s => s.EndDate)
                .Take(5)
                .Select(s => new ExpiringSubscriptionSummaryDto
                {
                    SubscriptionId = s.Id,
                    CompanyName = s.Company != null ? s.Company.CompanyName : "Tenant",
                    PlanName = s.SubscriptionPlan != null ? s.SubscriptionPlan.Name : "Plan",
                    EndDate = s.EndDate,
                    DaysRemaining = (int)(s.EndDate - now).TotalDays
                })
                .ToListAsync();

            var response = new SuperAdminDashboardResponseDto
            {
                PlatformName = "Carwash CRM",
                PlatformStatus = canConnect ? "Operational" : "Degraded",
                TotalTenants = totalTenants,
                ActiveTenants = activeTenants,
                InactiveTenants = inactiveTenants,
                TotalSubscriptions = totalSubscriptions,
                ActiveSubscriptions = activeSubscriptions,
                PendingPayments = pendingPayments,
                DuePayments = duePayments,
                OverduePayments = overduePayments,
                TotalSubscriptionRevenue = totalRevenue,
                UpcomingSubscriptionExpirations = upcomingExpirations,
                ExpiredSubscriptions = expiredSubscriptions,
                BasicPlansCount = basicCount,
                PlatinumPlansCount = platinumCount,
                GoldPlansCount = goldCount,
                TotalRegisteredBranches = totalBranches,
                TotalTenantInquiries = totalTenantInquiries,
                UnreadTenantEmails = unreadTenantEmails,
                LastUpdatedUtc = DateTime.UtcNow,
                RecentActivities = recentAuditLogs,
                RecentTenants = recentTenants,
                RecentPayments = recentPayments,
                ExpiringSubscriptionsList = expiringList
            };

            return Ok(response);
        }
    }
}
