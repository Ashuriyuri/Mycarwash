using carwash.asp.Controllers.Auth;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using carwash.asp.DTOs.SuperAdmin;
using carwash.domain.entities;
using carwash.infrastructure.Data;
using carwash.infrastructure.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace carwash.asp.Controllers.SuperAdmin
{
    [ApiController]
    [Route("api/superadmin/subscriptions")]
    [Authorize(Roles = AuthController.SuperAdminRoleName)]
    [Tags("Super Admin - Subscription Management")]
    public class SubscriptionsController : ControllerBase
    {
        private readonly MasterCrmDbContext _context;
        private readonly IAuditService _auditService;

        public SubscriptionsController(MasterCrmDbContext context, IAuditService auditService)
        {
            _context = context;
            _auditService = auditService;
        }

        private string GetUserId() => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "SuperAdmin";
        private string GetUserEmail() => User.FindFirstValue(ClaimTypes.Email) ?? "SuperAdmin";
        private string GetClientIp() => HttpContext.Connection.RemoteIpAddress?.ToString() ?? "Unknown";

        // =====================================================================
        // 1. SUBSCRIPTION OVERVIEW
        // =====================================================================
        [HttpGet("overview")]
        public async Task<IActionResult> GetOverview()
        {
            var subs = await _context.TenantSubscriptions
                .Include(s => s.SubscriptionPlan)
                .ToListAsync();

            var now = DateTime.UtcNow;
            var thirtyDaysFromNow = now.AddDays(30);

            var totalSubs = subs.Count;
            var activeSubs = subs.Count(s => s.Status == "Active" && s.EndDate >= now);
            var expiringSoon = subs.Count(s => s.Status == "Active" && s.EndDate > now && s.EndDate <= thirtyDaysFromNow);
            var expired = subs.Count(s => s.Status == "Expired" || (s.Status == "Active" && s.EndDate < now));
            var deactivated = subs.Count(s => s.Status == "Deactivated" || s.Status == "Cancelled");

            var monthlyRevenue = subs.Where(s => s.Status == "Active")
                .Sum(s => s.BillingPeriod.Equals("Yearly", StringComparison.OrdinalIgnoreCase) ? (s.Amount / 12m) : s.Amount);

            var totalPayments = await _context.SubscriptionPayments
                .Where(p => p.PaymentStatus == "Paid")
                .SumAsync(p => p.Amount);

            var pendingPayments = await _context.SubscriptionPayments
                .CountAsync(p => p.PaymentStatus == "Pending" || p.PaymentStatus == "Due" || p.PaymentStatus == "Overdue");

            var basicCount = subs.Count(s => s.SubscriptionPlan?.Code == "BASIC");
            var platCount = subs.Count(s => s.SubscriptionPlan?.Code == "PLATINUM");
            var goldCount = subs.Count(s => s.SubscriptionPlan?.Code == "GOLD");

            var overview = new SubscriptionOverviewDto
            {
                TotalSubscriptions = totalSubs,
                ActiveSubscriptions = activeSubs,
                ExpiringSoonSubscriptions = expiringSoon,
                ExpiredSubscriptions = expired,
                DeactivatedSubscriptions = deactivated,
                MonthlyRecurringRevenue = monthlyRevenue,
                TotalCollectedRevenue = totalPayments,
                BasicPlansCount = basicCount,
                PlatinumPlansCount = platCount,
                GoldPlansCount = goldCount,
                PendingPaymentsCount = pendingPayments
            };

            return Ok(overview);
        }

        // =====================================================================
        // 2. SUBSCRIPTION PLANS (Basic, Platinum, Gold)
        // =====================================================================
        [HttpGet("plans")]
        public async Task<IActionResult> GetPlans()
        {
            await DbSeeder.EnsureEntitlementTableAndDefaultsAsync(_context);
            var plans = await _context.SubscriptionPlans
                .Include(p => p.Entitlements)
                .OrderBy(p => p.PriceMonthly)
                .ToListAsync();

            var result = plans.Select(p => MapPlanDto(p)).ToList();
            return Ok(result);
        }

        [HttpPost("plans")]
        public async Task<IActionResult> CreatePlan([FromBody] CreateSubscriptionPlanDto request)
        {
            if (!ModelState.IsValid) return BadRequest(ModelState);

            var code = request.Code.Trim().ToUpper();
            if (await _context.SubscriptionPlans.AnyAsync(p => p.Code == code))
            {
                return BadRequest(new { message = $"A plan with code '{code}' already exists." });
            }

            var plan = new SubscriptionPlan
            {
                Name = request.Name.Trim(),
                Code = code,
                Description = request.Description,
                PriceMonthly = request.PriceMonthly,
                PriceYearly = request.PriceYearly > 0 ? request.PriceYearly : (request.PriceMonthly * 10),
                MaxBranches = request.MaxBranches,
                AllowsBranchManagement = request.AllowsBranchManagement,
                IsActive = request.IsActive,
                CreatedAt = DateTime.UtcNow
            };

            _context.SubscriptionPlans.Add(plan);
            await _context.SaveChangesAsync();

            await _auditService.LogActionAsync(
                GetUserId(),
                GetUserEmail(),
                "Subscription Plan Created",
                $"SubscriptionPlans/{plan.Id}",
                "Success",
                $"Created plan '{plan.Name}' ({plan.Code}) - Price: Ã¢â€šÂ±{plan.PriceMonthly:N2}/mo",
                GetClientIp());

            return Ok(MapPlanDto(plan));
        }

        [HttpPut("plans/{id}")]
        public async Task<IActionResult> UpdatePlan(int id, [FromBody] UpdateSubscriptionPlanDto request)
        {
            if (!ModelState.IsValid) return BadRequest(ModelState);

            await DbSeeder.EnsureEntitlementTableAndDefaultsAsync(_context);
            var plan = await _context.SubscriptionPlans
                .Include(p => p.Entitlements)
                .FirstOrDefaultAsync(p => p.Id == id);
            if (plan == null) return NotFound(new { message = "Plan not found." });

            plan.Name = request.Name.Trim();
            plan.Description = request.Description;
            plan.PriceMonthly = request.PriceMonthly;
            plan.PriceYearly = request.PriceYearly > 0 ? request.PriceYearly : (request.PriceMonthly * 10);
            plan.MaxBranches = request.MaxBranches;
            plan.AllowsBranchManagement = request.AllowsBranchManagement;
            if (request.IsActive.HasValue)
            {
                plan.IsActive = request.IsActive.Value;
            }

            if (request.IncludedModules != null && request.IncludedModules.Count > 0 && plan.Entitlements.Count > 0)
            {
                var selectedSet = new HashSet<string>(request.IncludedModules, StringComparer.OrdinalIgnoreCase);
                foreach (var ent in plan.Entitlements)
                {
                    if (selectedSet.Contains(ent.ModuleName) || selectedSet.Contains(ent.ModuleKey))
                    {
                        ent.IsEnabled = true;
                        ent.UpdatedAt = DateTime.UtcNow;
                    }
                    else if (selectedSet.Any(s => s.Equals(ent.ModuleName, StringComparison.OrdinalIgnoreCase)) == false &&
                             !ent.ModuleKey.Equals(CrmModuleKeys.Dashboard, StringComparison.OrdinalIgnoreCase))
                    {
                        ent.IsEnabled = false;
                        ent.UpdatedAt = DateTime.UtcNow;
                    }
                }
            }

            await _context.SaveChangesAsync();

            await _auditService.LogActionAsync(
                GetUserId(),
                GetUserEmail(),
                "Subscription Plan Updated",
                $"SubscriptionPlans/{plan.Id}",
                "Success",
                $"Updated plan '{plan.Name}' ({plan.Code})",
                GetClientIp());

            return Ok(MapPlanDto(plan));
        }

        [HttpPut("plans/{id}/status")]
        public async Task<IActionResult> TogglePlanStatus(int id, [FromBody] bool isActive)
        {
            var plan = await _context.SubscriptionPlans.FindAsync(id);
            if (plan == null) return NotFound(new { message = "Plan not found." });

            plan.IsActive = isActive;
            await _context.SaveChangesAsync();

            await _auditService.LogActionAsync(
                GetUserId(),
                GetUserEmail(),
                isActive ? "Plan Activated" : "Plan Deactivated",
                $"SubscriptionPlans/{plan.Id}",
                "Success",
                $"Changed plan active state to {isActive}",
                GetClientIp());

            return Ok(new { message = $"Plan {(isActive ? "activated" : "deactivated")} successfully." });
        }

        // =====================================================================
        // 3. TENANT SUBSCRIPTIONS (List, Details, Controlled Create, Edit, Toggle)
        // =====================================================================
        [HttpGet]
        public async Task<IActionResult> GetSubscriptions(
            [FromQuery] string? search = null,
            [FromQuery] int? planId = null,
            [FromQuery] string? status = null,
            [FromQuery] bool? expiringSoon = null,
            [FromQuery] bool? expired = null)
        {
            await DbSeeder.EnsureEntitlementTableAndDefaultsAsync(_context);
            var query = _context.TenantSubscriptions
                .Include(s => s.Company)
                .Include(s => s.SubscriptionPlan)
                    .ThenInclude(p => p!.Entitlements)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim().ToLower();
                query = query.Where(s => s.Company != null &&
                    (s.Company.CompanyName.ToLower().Contains(term) ||
                     s.Company.CompanyCode.ToLower().Contains(term)));
            }

            if (planId.HasValue && planId.Value > 0)
            {
                query = query.Where(s => s.SubscriptionPlanId == planId.Value);
            }

            if (!string.IsNullOrWhiteSpace(status) && status != "All Statuses" && status != "All")
            {
                query = query.Where(s => s.Status.ToLower() == status.ToLower());
            }

            var now = DateTime.UtcNow;
            if (expiringSoon == true)
            {
                var soonLimit = now.AddDays(7);
                query = query.Where(s => s.Status == "Active" && s.EndDate > now && s.EndDate <= soonLimit);
            }

            if (expired == true)
            {
                query = query.Where(s => s.Status == "Expired" || (s.Status == "Active" && s.EndDate < now));
            }

            var list = await query
                .OrderByDescending(s => s.CreatedAt)
                .ToListAsync();

            var result = new List<TenantSubscriptionResponseDto>();
            foreach (var s in list)
            {
                var branchCount = await _context.Devices.CountAsync(d => d.CompanyId == s.CompanyId);
                result.Add(MapSubscriptionDto(s, branchCount));
            }

            return Ok(result);
        }

        [HttpGet("{id}")]
        public async Task<IActionResult> GetSubscriptionById(int id)
        {
            var sub = await _context.TenantSubscriptions
                .Include(s => s.Company)
                .Include(s => s.SubscriptionPlan)
                .FirstOrDefaultAsync(s => s.Id == id);

            if (sub == null) return NotFound(new { message = "Tenant subscription not found." });

            var branchCount = await _context.Devices.CountAsync(d => d.CompanyId == sub.CompanyId);
            var dto = MapSubscriptionDto(sub, branchCount);

            // Include full historical payment records
            var payments = await _context.SubscriptionPayments
                .Where(p => p.TenantSubscriptionId == sub.Id)
                .OrderByDescending(p => p.CreatedAt)
                .Select(p => new SubscriptionPaymentResponseDto
                {
                    Id = p.Id,
                    TenantSubscriptionId = p.TenantSubscriptionId,
                    CompanyId = p.CompanyId,
                    CompanyName = sub.Company != null ? sub.Company.CompanyName : "",
                    CompanyEmail = sub.Company != null ? (sub.Company.BusinessEmail ?? "") : "",
                    SubscriptionPlan = sub.SubscriptionPlan != null ? sub.SubscriptionPlan.Name : "Standard",
                    Amount = p.Amount,
                    BillingPeriod = sub.BillingPeriod,
                    DueDate = p.DueDate,
                    PaymentDate = p.PaymentDate,
                    PaymentStatus = p.PaymentStatus,
                    PaymentReference = p.PaymentReference,
                    PaymentMethod = p.PaymentMethod
                })
                .ToListAsync();

            dto.Payments = payments;
            return Ok(dto);
        }

        /// <summary>
        /// Controlled subscription creation process.
        /// Associates the subscription with an existing tenant via proper DB foreign keys.
        /// Does NOT require an arbitrary 'Assign to Tenant' button.
        /// </summary>
        [HttpPost]
        public async Task<IActionResult> CreateSubscription([FromBody] CreateTenantSubscriptionRequestDto request)
        {
            if (!ModelState.IsValid) return BadRequest(ModelState);

            var company = await _context.Companies.FindAsync(request.CompanyId);
            if (company == null) return NotFound(new { message = $"Tenant company #{request.CompanyId} not found." });

            var plan = await _context.SubscriptionPlans.FindAsync(request.SubscriptionPlanId);
            if (plan == null) return NotFound(new { message = $"Subscription plan #{request.SubscriptionPlanId} not found." });

            var isYearly = request.BillingPeriod.Equals("Yearly", StringComparison.OrdinalIgnoreCase);
            var amount = request.Amount ?? (isYearly ? plan.PriceYearly : plan.PriceMonthly);
            var startDate = request.StartDate ?? DateTime.UtcNow;
            var endDate = request.EndDate ?? (isYearly ? startDate.AddYears(1) : startDate.AddMonths(1));

            // Deactivate previous active subscriptions for this tenant
            var existingSubs = await _context.TenantSubscriptions
                .Where(s => s.CompanyId == company.CompanyId && s.Status == "Active")
                .ToListAsync();

            foreach (var es in existingSubs)
            {
                es.Status = "Cancelled";
            }

            var newSub = new TenantSubscription
            {
                CompanyId = company.CompanyId,
                SubscriptionPlanId = plan.Id,
                BillingPeriod = isYearly ? "Yearly" : "Monthly",
                Amount = amount,
                StartDate = startDate,
                EndDate = endDate,
                NextBillingDate = endDate,
                Status = "Active",
                PaymentStatus = request.PaymentStatus,
                CreatedAt = DateTime.UtcNow
            };
            _context.TenantSubscriptions.Add(newSub);
            await _context.SaveChangesAsync();

            // Record initial payment record preserving historical ledger
            var payment = new SubscriptionPayment
            {
                TenantSubscriptionId = newSub.Id,
                CompanyId = company.CompanyId,
                Amount = amount,
                DueDate = startDate.AddDays(7),
                PaymentDate = request.PaymentStatus == "Paid" ? startDate : null,
                PaymentStatus = request.PaymentStatus,
                PaymentMethod = request.PaymentMethod ?? "Cash",
                PaymentReference = request.PaymentReference,
                Notes = request.Notes ?? "Initial subscription payment recorded at activation",
                CreatedAt = DateTime.UtcNow
            };
            _context.SubscriptionPayments.Add(payment);
            await _context.SaveChangesAsync();

            await _auditService.LogActionAsync(
                GetUserId(),
                GetUserEmail(),
                "Subscription Created",
                $"TenantSubscriptions/{newSub.Id}",
                "Success",
                $"Created subscription for '{company.CompanyName}' on '{plan.Name}' (Ã¢â€šÂ±{amount:N2}). Status: Active",
                GetClientIp());

            var branchCount = await _context.Devices.CountAsync(d => d.CompanyId == company.CompanyId);
            return Ok(MapSubscriptionDto(newSub, branchCount));
        }

        /// <summary>
        /// Updates permitted subscription info (dates, amount, billing period, status).
        /// PRESERVES historical payment records.
        /// </summary>
        [HttpPut("{id}")]
        public async Task<IActionResult> UpdateSubscription(int id, [FromBody] UpdateTenantSubscriptionRequestDto request)
        {
            var sub = await _context.TenantSubscriptions
                .Include(s => s.Company)
                .Include(s => s.SubscriptionPlan)
                .FirstOrDefaultAsync(s => s.Id == id);

            if (sub == null) return NotFound(new { message = "Tenant subscription not found." });

            if (!string.IsNullOrWhiteSpace(request.BillingPeriod))
            {
                sub.BillingPeriod = request.BillingPeriod;
            }

            if (request.Amount.HasValue && request.Amount.Value > 0)
            {
                sub.Amount = request.Amount.Value;
            }

            if (request.StartDate.HasValue)
            {
                sub.StartDate = request.StartDate.Value;
            }

            if (request.EndDate.HasValue)
            {
                sub.EndDate = request.EndDate.Value;
                sub.NextBillingDate = request.EndDate.Value;
            }

            if (request.NextBillingDate.HasValue)
            {
                sub.NextBillingDate = request.NextBillingDate.Value;
            }

            if (!string.IsNullOrWhiteSpace(request.Status))
            {
                sub.Status = request.Status;
            }

            if (!string.IsNullOrWhiteSpace(request.PaymentStatus))
            {
                sub.PaymentStatus = request.PaymentStatus;
            }

            // Historical payments are explicitly preserved (no removal of SubscriptionPayments)
            await _context.SaveChangesAsync();

            await _auditService.LogActionAsync(
                GetUserId(),
                GetUserEmail(),
                "Subscription Updated",
                $"TenantSubscriptions/{sub.Id}",
                "Success",
                $"Updated subscription #{sub.Id} for tenant '{sub.Company?.CompanyName}'. Expiration: {sub.EndDate:yyyy-MM-dd}",
                GetClientIp());

            var branchCount = await _context.Devices.CountAsync(d => d.CompanyId == sub.CompanyId);
            return Ok(MapSubscriptionDto(sub, branchCount));
        }

        /// <summary>
        /// Deactivates a subscription. Preserves the tenant and its data.
        /// </summary>
        [HttpPut("{id}/deactivate")]
        public async Task<IActionResult> DeactivateSubscription(int id)
        {
            var sub = await _context.TenantSubscriptions
                .Include(s => s.Company)
                .FirstOrDefaultAsync(s => s.Id == id);

            if (sub == null) return NotFound(new { message = "Subscription not found." });

            sub.Status = "Deactivated";
            await _context.SaveChangesAsync();

            await _auditService.LogActionAsync(
                GetUserId(),
                GetUserEmail(),
                "Subscription Deactivated",
                $"TenantSubscriptions/{sub.Id}",
                "Success",
                $"Deactivated subscription #{sub.Id} for tenant '{sub.Company?.CompanyName}'. Tenant data preserved.",
                GetClientIp());

            return Ok(new { message = "Subscription deactivated successfully. Tenant data preserved." });
        }

        /// <summary>
        /// Reactivates an eligible subscription.
        /// Validates tenant is not Suspended or Archived.
        /// </summary>
        [HttpPut("{id}/reactivate")]
        public async Task<IActionResult> ReactivateSubscription(int id)
        {
            var sub = await _context.TenantSubscriptions
                .Include(s => s.Company)
                .Include(s => s.SubscriptionPlan)
                .FirstOrDefaultAsync(s => s.Id == id);

            if (sub == null) return NotFound(new { message = "Subscription not found." });

            // Eligibility check: tenant must be active
            if (sub.Company != null && !sub.Company.IsActive)
            {
                return BadRequest(new { message = "Cannot reactivate subscription for an archived or inactive tenant account." });
            }

            sub.Status = "Active";

            // If expiration date has already passed, extend by 1 billing cycle from now
            if (sub.EndDate <= DateTime.UtcNow)
            {
                var isYearly = sub.BillingPeriod.Equals("Yearly", StringComparison.OrdinalIgnoreCase);
                sub.StartDate = DateTime.UtcNow;
                sub.EndDate = isYearly ? DateTime.UtcNow.AddYears(1) : DateTime.UtcNow.AddMonths(1);
                sub.NextBillingDate = sub.EndDate;
            }

            await _context.SaveChangesAsync();

            await _auditService.LogActionAsync(
                GetUserId(),
                GetUserEmail(),
                "Subscription Reactivated",
                $"TenantSubscriptions/{sub.Id}",
                "Success",
                $"Reactivated subscription #{sub.Id} for tenant '{sub.Company?.CompanyName}'. Active until {sub.EndDate:yyyy-MM-dd}.",
                GetClientIp());

            return Ok(new { message = "Subscription reactivated successfully.", expiresAt = sub.EndDate });
        }

        // =====================================================================
        // 4. PAYMENT RECORDS & HISTORY
        // =====================================================================
        [HttpGet("payments")]
        public async Task<IActionResult> GetPayments(
            [FromQuery] string? search = null,
            [FromQuery] string? status = null,
            [FromQuery] int? subscriptionId = null,
            [FromQuery] int? companyId = null)
        {
            var query = _context.SubscriptionPayments
                .Include(p => p.TenantSubscription)
                .ThenInclude(s => s!.SubscriptionPlan)
                .Include(p => p.Company)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim().ToLower();
                query = query.Where(p => p.Company != null &&
                    (p.Company.CompanyName.ToLower().Contains(term) ||
                     p.Company.CompanyCode.ToLower().Contains(term) ||
                     (p.PaymentReference != null && p.PaymentReference.ToLower().Contains(term))));
            }

            if (!string.IsNullOrWhiteSpace(status) && status != "All Statuses" && status != "All")
            {
                query = query.Where(p => p.PaymentStatus.ToLower() == status.ToLower());
            }

            if (subscriptionId.HasValue && subscriptionId.Value > 0)
            {
                query = query.Where(p => p.TenantSubscriptionId == subscriptionId.Value);
            }

            if (companyId.HasValue && companyId.Value > 0)
            {
                query = query.Where(p => p.CompanyId == companyId.Value);
            }

            var payments = await query
                .OrderByDescending(p => p.CreatedAt)
                .Select(p => new SubscriptionPaymentResponseDto
                {
                    Id = p.Id,
                    TenantSubscriptionId = p.TenantSubscriptionId,
                    CompanyId = p.CompanyId,
                    CompanyName = p.Company != null ? p.Company.CompanyName : "",
                    CompanyEmail = p.Company != null ? (p.Company.BusinessEmail ?? "") : "",
                    SubscriptionPlan = p.TenantSubscription != null && p.TenantSubscription.SubscriptionPlan != null
                        ? p.TenantSubscription.SubscriptionPlan.Name
                        : "Basic Plan",
                    Amount = p.Amount,
                    BillingPeriod = p.TenantSubscription != null ? p.TenantSubscription.BillingPeriod : "Monthly",
                    DueDate = p.DueDate,
                    PaymentDate = p.PaymentDate,
                    PaymentStatus = p.PaymentStatus,
                    PaymentReference = p.PaymentReference,
                    PaymentMethod = p.PaymentMethod
                })
                .ToListAsync();

            return Ok(payments);
        }

        [HttpPost("{id}/payments")]
        public async Task<IActionResult> RecordPayment(int id, [FromBody] RecordPaymentRequestDto request)
        {
            var sub = await _context.TenantSubscriptions
                .Include(s => s.Company)
                .FirstOrDefaultAsync(s => s.Id == id);

            if (sub == null) return NotFound(new { message = "Tenant subscription not found." });

            var payment = new SubscriptionPayment
            {
                TenantSubscriptionId = sub.Id,
                CompanyId = sub.CompanyId,
                Amount = request.Amount > 0 ? request.Amount : sub.Amount,
                DueDate = request.DueDate ?? DateTime.UtcNow,
                PaymentDate = request.PaymentDate ?? DateTime.UtcNow,
                PaymentStatus = string.IsNullOrWhiteSpace(request.PaymentStatus) ? "Paid" : request.PaymentStatus,
                PaymentMethod = request.PaymentMethod ?? "Cash",
                PaymentReference = request.PaymentReference,
                Notes = request.Notes,
                RecordedByUserId = GetUserId(),
                CreatedAt = DateTime.UtcNow
            };

            _context.SubscriptionPayments.Add(payment);

            // If payment is paid, update subscription payment status
            if (payment.PaymentStatus.Equals("Paid", StringComparison.OrdinalIgnoreCase))
            {
                sub.PaymentStatus = "Paid";
            }

            await _context.SaveChangesAsync();

            await _auditService.LogActionAsync(
                GetUserId(),
                GetUserEmail(),
                "Payment Recorded",
                $"SubscriptionPayments/{payment.Id}",
                "Success",
                $"Recorded {payment.PaymentStatus} payment of Ã¢â€šÂ±{payment.Amount:N2} via {payment.PaymentMethod} for '{sub.Company?.CompanyName}'.",
                GetClientIp());

            return Ok(new { message = "Payment recorded successfully.", paymentId = payment.Id });
        }

        // =====================================================================
        // 5. SUBSCRIPTION HISTORY
        // =====================================================================
        [HttpGet("history")]
        public async Task<IActionResult> GetSubscriptionHistory()
        {
            var logs = await _context.SuperAdminAuditLogs
                .Where(l => l.TargetRecord.Contains("Subscription") ||
                            l.Action.Contains("Subscription") ||
                            l.Action.Contains("Payment") ||
                            l.Action.Contains("Plan"))
                .OrderByDescending(l => l.TimestampUtc)
                .Take(100)
                .Select(l => new
                {
                    Id = l.Id,
                    Timestamp = l.TimestampUtc,
                    UserEmail = l.UserEmail,
                    Action = l.Action,
                    Target = l.TargetRecord,
                    Result = l.Result,
                    Details = l.Details
                })
                .ToListAsync();

            return Ok(logs);
        }

        // =====================================================================
        // HELPER MAPPERS
        // =====================================================================
        private static SubscriptionPlanDto MapPlanDto(SubscriptionPlan p)
        {
            var modules = CrmModuleKeys.ExpandDisplayModules(p.Entitlements, p.Code);

            var entitlements = p.Code switch
            {
                "BASIC" => new List<string> { "1 Branch Maximum", "Single Station", "Essential Carwash CRM", "Standard Support" },
                "PLATINUM" => new List<string> { "1 High-Capacity Branch", "Full CRM (Leads, Promos, Referrals, Follow-ups)", "5-Module Business Intelligence Suite", "Customer Retentions & VIP Loyalty" },
                "GOLD" => new List<string> { "Up to 3 Operational Branches", "Full Platinum CRM + BI Suite", "Real-time Inter-branch Sync", "24/7 Dedicated Support" },
                _ => new List<string> { $"{p.MaxBranches} Branch Limit" }
            };

            var duration = p.Code == "BASIC" ? "Monthly (30 Days)" : "Monthly / Yearly (Configurable)";

            return new SubscriptionPlanDto
            {
                Id = p.Id,
                Name = p.Name,
                Code = p.Code,
                Description = p.Description,
                PriceMonthly = p.PriceMonthly,
                PriceYearly = p.PriceYearly,
                Duration = duration,
                MaxBranches = p.MaxBranches,
                AllowsBranchManagement = p.AllowsBranchManagement,
                IncludedModules = modules,
                ConfigurableEntitlements = entitlements,
                IsActive = p.IsActive
            };
        }

        private static TenantSubscriptionResponseDto MapSubscriptionDto(TenantSubscription s, int branchCount)
        {
            var now = DateTime.UtcNow;
            var isExpired = s.Status == "Expired" || (s.Status == "Active" && s.EndDate < now);
            var daysRemaining = (int)Math.Max(0, Math.Ceiling((s.EndDate - now).TotalDays));
            var isExpiringSoon = s.Status == "Active" && daysRemaining <= 7 && !isExpired;

            var status = s.Status;
            if (status == "Active" && isExpired) status = "Expired";

            string planCode = s.SubscriptionPlan?.Code ?? "BASIC";
            var modules = CrmModuleKeys.ExpandDisplayModules(s.SubscriptionPlan?.Entitlements, planCode);

            string ownerName = (s.Company?.CompanyCode == "TENANT-002") ? "Maria Santos" : "Juan Dela Cruz";

            return new TenantSubscriptionResponseDto
            {
                Id = s.Id,
                CompanyId = s.CompanyId,
                CompanyCode = s.Company?.CompanyCode ?? $"TENANT-{s.CompanyId}",
                CompanyName = s.Company?.CompanyName ?? "Unknown Tenant",
                OwnerName = ownerName,
                AdminEmail = s.Company?.BusinessEmail ?? "admin@carwashcrm.com",
                SubscriptionPlanId = s.SubscriptionPlanId,
                PlanName = s.SubscriptionPlan?.Name ?? "Basic Plan",
                PlanCode = s.SubscriptionPlan?.Code ?? "BASIC",
                BillingPeriod = s.BillingPeriod,
                Amount = s.Amount,
                StartDate = s.StartDate,
                EndDate = s.EndDate,
                NextBillingDate = s.NextBillingDate,
                Status = status,
                PaymentStatus = s.PaymentStatus,
                MaxBranches = s.SubscriptionPlan?.MaxBranches ?? 1,
                BranchCount = branchCount,
                DaysRemaining = daysRemaining,
                IsExpiringSoon = isExpiringSoon,
                IsExpired = isExpired,
                IncludedModules = modules,
                CreatedAt = s.CreatedAt
            };
        }
    }
}
