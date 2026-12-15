using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using carwash.asp.Controllers.Auth;
using carwash.asp.Services;
using carwash.domain.entities;
using carwash.infrastructure.Data;
using carwash.infrastructure.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace carwash.asp.Controllers.SuperAdmin
{
    [ApiController]
    [Route("api/superadmin/bi")]
    [Authorize(Roles = AuthController.SuperAdminRoleName)]
    [Tags("Super Admin - Business Intelligence")]
    public class SuperAdminBiController : ControllerBase
    {
        private readonly MasterCrmDbContext _master;
        private readonly ITenantDbContextFactory _tenantFactory;
        private readonly IAuditService _auditService;

        public SuperAdminBiController(
            MasterCrmDbContext master,
            ITenantDbContextFactory tenantFactory,
            IAuditService auditService)
        {
            _master = master;
            _tenantFactory = tenantFactory;
            _auditService = auditService;
        }

        private sealed class TenantTelemetry
        {
            public int CompanyId { get; set; }
            public string CompanyCode { get; set; } = string.Empty;
            public string CompanyName { get; set; } = string.Empty;
            public string BusinessEmail { get; set; } = string.Empty;
            public string PlanName { get; set; } = "Basic";
            public decimal MonthlyPrice { get; set; }
            public string SubStatus { get; set; } = "Active";
            public DateTime? EndDate { get; set; }
            public int ActiveCustomers { get; set; }
            public int TotalBookings { get; set; }
            public int PaidCompletedBookings { get; set; }
            public decimal GrossWashVolume { get; set; }
            public int ActiveBranches { get; set; }
            public double AvgFeedbackRating { get; set; }
            public int FeedbackCount { get; set; }
        }

        private async Task<List<TenantTelemetry>> CollectTenantTelemetryAsync()
        {
            var companies = await _master.Companies.AsNoTracking().OrderBy(c => c.CompanyId).ToListAsync();
            var subs = await _master.TenantSubscriptions
                .Include(s => s.SubscriptionPlan)
                .AsNoTracking()
                .ToListAsync();

            var list = new List<TenantTelemetry>();
            foreach (var comp in companies)
            {
                var latestSub = subs
                    .Where(s => s.CompanyId == comp.CompanyId)
                    .OrderByDescending(s => s.Status == "Active")
                    .ThenByDescending(s => s.EndDate)
                    .FirstOrDefault();

                var item = new TenantTelemetry
                {
                    CompanyId = comp.CompanyId,
                    CompanyCode = comp.CompanyCode,
                    CompanyName = comp.CompanyName,
                    BusinessEmail = comp.BusinessEmail ?? string.Empty,
                    PlanName = latestSub?.SubscriptionPlan?.Name ?? "Basic Plan",
                    MonthlyPrice = latestSub?.SubscriptionPlan?.PriceMonthly ?? 0m,
                    SubStatus = latestSub?.Status ?? (comp.IsActive ? "Active" : "Inactive"),
                    EndDate = latestSub?.EndDate
                };

                try
                {
                    using var tdb = await _tenantFactory.CreateDbContextAsync(comp.CompanyId);
                    item.ActiveCustomers = await tdb.Customers.AsNoTracking().CountAsync(c => c.IsActive);
                    item.TotalBookings = await tdb.Bookings.AsNoTracking().CountAsync();
                    var paidCompleted = await tdb.Bookings.AsNoTracking()
                        .Where(b => b.BookingStatus == "Completed" && b.Payments.Any(p => p.PaymentStatus == "Paid"))
                        .Select(b => b.TotalAmount)
                        .ToListAsync();
                    item.PaidCompletedBookings = paidCompleted.Count;
                    item.GrossWashVolume = paidCompleted.Sum();
                    item.ActiveBranches = Math.Max(1, await tdb.Branches.AsNoTracking().CountAsync(br => br.IsActive));
                    var ratings = await tdb.CustomerFeedbacks.AsNoTracking()
                        .Where(f => f.IsActive)
                        .Select(f => f.Rating)
                        .ToListAsync();
                    item.FeedbackCount = ratings.Count;
                    item.AvgFeedbackRating = ratings.Count > 0 ? Math.Round(ratings.Average(), 2) : 5.0;
                }
                catch
                {
                    item.ActiveBranches = 1;
                    item.AvgFeedbackRating = 5.0;
                }

                list.Add(item);
            }

            return list;
        }

        [HttpGet("overview")]
        public async Task<IActionResult> GetOverview()
        {
            var now = DateTime.UtcNow;
            var telemetry = await CollectTenantTelemetryAsync();
            var subs = await _master.TenantSubscriptions.Include(s => s.SubscriptionPlan).AsNoTracking().ToListAsync();
            var payments = await _master.SubscriptionPayments.AsNoTracking().ToListAsync();

            int activeTenants = telemetry.Count(t => t.SubStatus.Equals("Active", StringComparison.OrdinalIgnoreCase));
            decimal mrr = subs
                .Where(s => s.Status.Equals("Active", StringComparison.OrdinalIgnoreCase))
                .Sum(s => s.SubscriptionPlan?.PriceMonthly ?? 0m);
            decimal arr = mrr * 12m;

            var paidPayments = payments.Where(p => p.PaymentStatus.Equals("Paid", StringComparison.OrdinalIgnoreCase)).ToList();
            decimal totalCollected = paidPayments.Sum(p => p.Amount);
            int totalInvoices = payments.Count;
            double collectionRate = totalInvoices > 0 ? Math.Round(paidPayments.Count * 100.0 / totalInvoices, 1) : 100.0;

            int expiringSoon = subs.Count(s =>
                s.Status.Equals("Active", StringComparison.OrdinalIgnoreCase) &&
                s.EndDate >= now &&
                s.EndDate <= now.AddDays(30));

            int platformWashTransactions = telemetry.Sum(t => t.TotalBookings);
            decimal platformGmv = telemetry.Sum(t => t.GrossWashVolume);
            int platformCustomers = telemetry.Sum(t => t.ActiveCustomers);

            // Chart 1: 12-Month Subscription Revenue Trend (Line/Area)
            var monthlyTrend = new List<object>();
            for (int i = 11; i >= 0; i--)
            {
                var monthStart = new DateTime(now.Year, now.Month, 1).AddMonths(-i);
                var monthEnd = monthStart.AddMonths(1);
                decimal rev = paidPayments
                    .Where(p => (p.PaymentDate ?? p.CreatedAt) >= monthStart && (p.PaymentDate ?? p.CreatedAt) < monthEnd)
                    .Sum(p => p.Amount);
                monthlyTrend.Add(new
                {
                    label = monthStart.ToString("MMM yy"),
                    value = rev
                });
            }

            // Chart 2: Tenant Tier Distribution (Donut/Pie)
            var tierDistribution = telemetry
                .GroupBy(t => t.PlanName)
                .Select(g => new
                {
                    label = g.Key,
                    count = g.Count(),
                    mrr = g.Sum(x => x.MonthlyPrice)
                })
                .OrderByDescending(x => x.mrr)
                .ToList();

            // Chart 3: Cross-Tenant Wash Volume & GMV Comparison (Vertical Bar)
            var tenantComparison = telemetry
                .Select(t => new
                {
                    companyCode = t.CompanyCode,
                    label = t.CompanyName,
                    planName = t.PlanName,
                    bookings = t.TotalBookings,
                    paidBookings = t.PaidCompletedBookings,
                    gmv = t.GrossWashVolume,
                    customers = t.ActiveCustomers,
                    branches = t.ActiveBranches,
                    avgRating = t.AvgFeedbackRating
                })
                .OrderByDescending(x => x.gmv)
                .ToList();

            // Chart 4: Payment Collection Health (Horizontal Bar)
            int paidCount = payments.Count(p => p.PaymentStatus.Equals("Paid", StringComparison.OrdinalIgnoreCase));
            int pendingCount = payments.Count(p => p.PaymentStatus.Equals("Pending", StringComparison.OrdinalIgnoreCase));
            int dueCount = payments.Count(p => p.PaymentStatus.Equals("Due", StringComparison.OrdinalIgnoreCase));
            int overdueCount = payments.Count(p => p.PaymentStatus.Equals("Overdue", StringComparison.OrdinalIgnoreCase));

            var paymentHealth = new List<object>
            {
                new { label = "Paid Invoices", value = paidCount, amount = paidPayments.Sum(p => p.Amount) },
                new { label = "Pending Invoices", value = pendingCount, amount = payments.Where(p => p.PaymentStatus == "Pending").Sum(p => p.Amount) },
                new { label = "Due Invoices", value = dueCount, amount = payments.Where(p => p.PaymentStatus == "Due").Sum(p => p.Amount) },
                new { label = "Overdue Invoices", value = overdueCount, amount = payments.Where(p => p.PaymentStatus == "Overdue").Sum(p => p.Amount) }
            };

            return Ok(new
            {
                kpis = new
                {
                    mrr,
                    arr,
                    totalCollected,
                    collectionRate,
                    activeTenants,
                    totalTenants = telemetry.Count,
                    expiringSoon,
                    platformWashTransactions,
                    platformGmv,
                    platformCustomers
                },
                monthlySubscriptionRevenue = monthlyTrend,
                tierDistribution,
                tenantComparison,
                paymentHealth
            });
        }

        [HttpGet("reports")]
        public async Task<IActionResult> GetReports()
        {
            var now = DateTime.UtcNow;
            var telemetry = await CollectTenantTelemetryAsync();
            var subs = await _master.TenantSubscriptions
                .Include(s => s.Company)
                .Include(s => s.SubscriptionPlan)
                .AsNoTracking()
                .ToListAsync();
            var payments = await _master.SubscriptionPayments
                .Include(p => p.TenantSubscription)
                .ThenInclude(s => s!.Company)
                .Include(p => p.TenantSubscription)
                .ThenInclude(s => s!.SubscriptionPlan)
                .AsNoTracking()
                .OrderByDescending(p => p.PaymentDate ?? p.CreatedAt)
                .ToListAsync();

            var tenantAdoptionReport = telemetry.Select(t => new
            {
                companyCode = t.CompanyCode,
                companyName = t.CompanyName,
                planName = t.PlanName,
                branches = t.ActiveBranches,
                activeCustomers = t.ActiveCustomers,
                totalBookings = t.TotalBookings,
                grossWashVolume = t.GrossWashVolume,
                avgRating = t.AvgFeedbackRating,
                status = t.SubStatus
            }).OrderByDescending(x => x.grossWashVolume).ToList();

            var tierPerformanceReport = telemetry
                .GroupBy(t => t.PlanName)
                .Select(g => new
                {
                    planName = g.Key,
                    tenantCount = g.Count(),
                    totalBranches = g.Sum(x => x.ActiveBranches),
                    monthlyMrr = g.Sum(x => x.MonthlyPrice),
                    annualArr = g.Sum(x => x.MonthlyPrice) * 12m,
                    totalBookings = g.Sum(x => x.TotalBookings),
                    totalGmv = g.Sum(x => x.GrossWashVolume)
                })
                .OrderByDescending(x => x.monthlyMrr)
                .ToList();

            var billingHealthReport = subs.Select(s =>
            {
                var subPays = payments.Where(p => p.TenantSubscriptionId == s.Id).ToList();
                decimal paidTotal = subPays.Where(p => p.PaymentStatus == "Paid").Sum(p => p.Amount);
                int daysRemaining = (int)Math.Ceiling((s.EndDate - now).TotalDays);
                return new
                {
                    companyCode = s.Company?.CompanyCode ?? "-",
                    companyName = s.Company?.CompanyName ?? "-",
                    planName = s.SubscriptionPlan?.Name ?? "-",
                    status = s.Status,
                    startDate = s.StartDate.ToString("MMM dd, yyyy"),
                    endDate = s.EndDate.ToString("MMM dd, yyyy"),
                    daysRemaining,
                    paidInvoices = subPays.Count(p => p.PaymentStatus == "Paid"),
                    totalPaid = paidTotal
                };
            }).OrderBy(x => x.daysRemaining).ToList();

            return Ok(new
            {
                generatedAtUtc = now,
                tenantAdoptionReport,
                tierPerformanceReport,
                billingHealthReport
            });
        }

        [HttpGet("actions")]
        public async Task<IActionResult> GetActions()
        {
            var now = DateTime.UtcNow;
            var telemetry = await CollectTenantTelemetryAsync();
            var payments = await _master.SubscriptionPayments
                .Include(p => p.TenantSubscription)
                .ThenInclude(s => s!.Company)
                .AsNoTracking()
                .Where(p => p.PaymentStatus != "Paid")
                .ToListAsync();

            var actions = new List<object>();

            foreach (var pay in payments)
            {
                actions.Add(new
                {
                    actionType = "PAYMENT_FOLLOWUP",
                    priority = pay.PaymentStatus == "Overdue" ? "High" : "Medium",
                    category = "Billing Collection",
                    targetId = pay.TenantSubscription?.CompanyId ?? 0,
                    targetName = pay.TenantSubscription?.Company?.CompanyName ?? "Tenant",
                    targetEmail = pay.TenantSubscription?.Company?.BusinessEmail ?? "",
                    insight = $"Invoice {pay.PaymentReference} (₱{pay.Amount:N2}) is currently {pay.PaymentStatus}",
                    recommendedAction = "Send Payment Reminder to Tenant Admin"
                });
            }

            foreach (var t in telemetry)
            {
                if (t.EndDate.HasValue && t.EndDate.Value <= now.AddDays(45))
                {
                    int daysLeft = Math.Max(0, (int)Math.Ceiling((t.EndDate.Value - now).TotalDays));
                    actions.Add(new
                    {
                        actionType = "RENEWAL_REMINDER",
                        priority = daysLeft <= 15 ? "High" : "Medium",
                        category = "Retention & Renewal",
                        targetId = t.CompanyId,
                        targetName = t.CompanyName,
                        targetEmail = t.BusinessEmail,
                        insight = $"{t.PlanName} expires in {daysLeft} day(s) ({t.EndDate.Value:MMM dd, yyyy})",
                        recommendedAction = "Send Renewal Reminder & Invoice Notice"
                    });
                }

                if (t.PlanName.Contains("Basic", StringComparison.OrdinalIgnoreCase) && t.TotalBookings >= 150)
                {
                    actions.Add(new
                    {
                        actionType = "UPGRADE_PROPOSAL",
                        priority = "Medium",
                        category = "Expansion & Upsell",
                        targetId = t.CompanyId,
                        targetName = t.CompanyName,
                        targetEmail = t.BusinessEmail,
                        insight = $"High wash volume ({t.TotalBookings:N0} bookings, ₱{t.GrossWashVolume:N0} GMV) on Basic Plan",
                        recommendedAction = "Send Platinum / Gold BI Upgrade Offer"
                    });
                }
                else if (t.PlanName.Contains("Platinum", StringComparison.OrdinalIgnoreCase) && t.TotalBookings >= 180)
                {
                    actions.Add(new
                    {
                        actionType = "UPGRADE_PROPOSAL",
                        priority = "Low",
                        category = "Expansion & Upsell",
                        targetId = t.CompanyId,
                        targetName = t.CompanyName,
                        targetEmail = t.BusinessEmail,
                        insight = $"Strong Platinum adoption ({t.TotalBookings:N0} bookings, {t.ActiveCustomers:N0} customers)",
                        recommendedAction = "Propose Gold Multi-Branch Expansion Plan"
                    });
                }
            }

            return Ok(actions);
        }

        public sealed class ExecutePlatformBiActionDto
        {
            public string ActionType { get; set; } = string.Empty;
            public int TargetId { get; set; }
            public string? Notes { get; set; }
        }

        [HttpPost("actions/execute")]
        public async Task<IActionResult> ExecuteAction([FromBody] ExecutePlatformBiActionDto dto)
        {
            if (dto == null || dto.TargetId <= 0)
            {
                return BadRequest(new { message = "Invalid target tenant." });
            }

            var comp = await _master.Companies.AsNoTracking().FirstOrDefaultAsync(c => c.CompanyId == dto.TargetId);
            if (comp == null)
            {
                return NotFound(new { message = "Tenant company not found." });
            }

            string subject;
            string body;
            string notifType;

            switch ((dto.ActionType ?? string.Empty).ToUpperInvariant())
            {
                case "PAYMENT_FOLLOWUP":
                    subject = $"Subscription Payment Reminder - {comp.CompanyName}";
                    body = $"Hello {comp.CompanyName} Admin,\n\nThis is a friendly reminder regarding your pending Mycarwash CRM subscription invoice. Please settle your balance to ensure uninterrupted service.\n\nThank you,\nMycarwash Platform Billing";
                    notifType = "PaymentReminder";
                    break;
                case "RENEWAL_REMINDER":
                    subject = $"Upcoming Subscription Renewal - {comp.CompanyName}";
                    body = $"Hello {comp.CompanyName} Admin,\n\nYour Mycarwash CRM subscription is approaching its renewal date. Renew early to keep all CRM, BI, and branch operations active without interruption.\n\nBest regards,\nMycarwash Platform Team";
                    notifType = "RenewalReminder";
                    break;
                default:
                    subject = $"Grow {comp.CompanyName} with Advanced BI & Multi-Branch CRM";
                    body = $"Hello {comp.CompanyName} Admin,\n\nYour carwash operations have reached strong transaction volume! Upgrade to our Platinum BI or Gold Multi-Branch plan to unlock automated retention, executive graphs, and branch scaling.\n\nBest regards,\nMycarwash Enterprise Team";
                    notifType = "UpgradeOffer";
                    break;
            }

            _master.EmailNotificationLogs.Add(new EmailNotificationLog
            {
                CompanyId = comp.CompanyId,
                RecipientEmail = comp.BusinessEmail ?? string.Empty,
                Subject = subject,
                Body = body,
                NotificationType = notifType,
                Status = "Sent",
                TriggeredBy = "SuperAdmin",
                SentAt = DateTime.UtcNow
            });
            await _master.SaveChangesAsync();

            await _auditService.LogActionAsync(
                User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "SuperAdmin",
                User.FindFirstValue(ClaimTypes.Email) ?? "superadmin@carwash.com",
                $"Platform BI Action ({dto.ActionType})",
                $"Companies/{comp.CompanyId}",
                "Success",
                $"Dispatched '{subject}' to {comp.BusinessEmail}.",
                HttpContext.Connection.RemoteIpAddress?.ToString() ?? "Unknown");

            return Ok(new
            {
                success = true,
                message = $"Action executed: '{subject}' sent to {comp.CompanyName} ({comp.BusinessEmail}) and logged in Tenant Mailbox."
            });
        }
    }
}
