using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using carwash.asp.Controllers.Auth;
using carwash.asp.Services;
using carwash.infrastructure.Data;
using carwash.infrastructure.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace carwash.asp.Controllers.SuperAdmin
{
    [ApiController]
    [Route("api/superadmin/archive")]
    [Authorize(Roles = AuthController.SuperAdminRoleName)]
    [Tags("Super Admin - Archive Center")]
    public class SuperAdminArchiveController : ControllerBase
    {
        private readonly MasterCrmDbContext _master;
        private readonly IAuditService _auditService;

        public SuperAdminArchiveController(MasterCrmDbContext master, IAuditService auditService)
        {
            _master = master;
            _auditService = auditService;
        }

        public sealed class PlatformArchivedItemDto
        {
            public string CategoryKey { get; set; } = string.Empty;
            public string CategoryLabel { get; set; } = string.Empty;
            public int RecordId { get; set; }
            public string RecordCode { get; set; } = string.Empty;
            public string Title { get; set; } = string.Empty;
            public string Details { get; set; } = string.Empty;
            public DateTime RecordDate { get; set; }
        }

        [HttpGet]
        public async Task<IActionResult> GetArchivedItems([FromQuery] string? category = "All")
        {
            string filter = (category ?? "All").Trim();
            bool wantAll = string.IsNullOrWhiteSpace(filter) || filter.Equals("All", StringComparison.OrdinalIgnoreCase);
            var items = new List<PlatformArchivedItemDto>();

            if (wantAll || filter.Equals("Tenants", StringComparison.OrdinalIgnoreCase))
            {
                var rows = await _master.Companies.AsNoTracking()
                    .Where(c => !c.IsActive)
                    .OrderByDescending(c => c.CreatedAt)
                    .ToListAsync();
                foreach (var c in rows)
                {
                    items.Add(new PlatformArchivedItemDto
                    {
                        CategoryKey = "Tenants",
                        CategoryLabel = "Tenant Accounts",
                        RecordId = c.CompanyId,
                        RecordCode = c.CompanyCode,
                        Title = c.CompanyName,
                        Details = $"{c.BusinessEmail} | {c.ContactNumber}",
                        RecordDate = c.CreatedAt
                    });
                }
            }

            if (wantAll || filter.Equals("Plans", StringComparison.OrdinalIgnoreCase))
            {
                var rows = await _master.SubscriptionPlans.AsNoTracking()
                    .Where(p => !p.IsActive)
                    .OrderBy(p => p.Id)
                    .ToListAsync();
                foreach (var p in rows)
                {
                    items.Add(new PlatformArchivedItemDto
                    {
                        CategoryKey = "Plans",
                        CategoryLabel = "Subscription Plans",
                        RecordId = p.Id,
                        RecordCode = p.Code,
                        Title = p.Name,
                        Details = $"₱{p.PriceMonthly:N0}/mo | ₱{p.PriceYearly:N0}/yr | {p.MaxBranches} branch(es)",
                        RecordDate = p.CreatedAt
                    });
                }
            }

            if (wantAll || filter.Equals("Subscriptions", StringComparison.OrdinalIgnoreCase))
            {
                var rows = await _master.TenantSubscriptions.AsNoTracking()
                    .Include(s => s.Company)
                    .Include(s => s.SubscriptionPlan)
                    .Where(s => s.Status == "Deactivated" || s.Status == "Cancelled" || s.Status == "Expired")
                    .OrderByDescending(s => s.CreatedAt)
                    .ToListAsync();
                foreach (var s in rows)
                {
                    items.Add(new PlatformArchivedItemDto
                    {
                        CategoryKey = "Subscriptions",
                        CategoryLabel = "Tenant Subscriptions",
                        RecordId = s.Id,
                        RecordCode = $"SUB-{s.Id:D3}",
                        Title = $"{s.Company?.CompanyName ?? "Tenant"} - {s.SubscriptionPlan?.Name ?? "Plan"}",
                        Details = $"Status: {s.Status} | ₱{s.Amount:N2} ({s.BillingPeriod})",
                        RecordDate = s.EndDate
                    });
                }
            }

            if (wantAll || filter.Equals("Terms", StringComparison.OrdinalIgnoreCase))
            {
                var rows = await _master.TermsAndConditions.AsNoTracking()
                    .Where(t => t.Status == "Archived")
                    .OrderByDescending(t => t.CreatedAt)
                    .ToListAsync();
                foreach (var t in rows)
                {
                    items.Add(new PlatformArchivedItemDto
                    {
                        CategoryKey = "Terms",
                        CategoryLabel = "Terms & Conditions",
                        RecordId = t.Id,
                        RecordCode = $"v{t.Version}",
                        Title = t.Title,
                        Details = $"Effective: {t.EffectiveDate:MMM dd, yyyy}",
                        RecordDate = t.CreatedAt
                    });
                }
            }

            return Ok(items.OrderByDescending(x => x.RecordDate).ToList());
        }

        [HttpPost("{categoryKey}/{id}/restore")]
        public async Task<IActionResult> RestoreArchivedItem(string categoryKey, int id)
        {
            string key = (categoryKey ?? string.Empty).Trim();
            string restoredLabel;

            switch (key.ToLowerInvariant())
            {
                case "tenants":
                    var comp = await _master.Companies.FindAsync(id);
                    if (comp == null) return NotFound(new { message = "Tenant account not found." });
                    comp.IsActive = true;
                    restoredLabel = $"Tenant '{comp.CompanyName}' ({comp.CompanyCode})";
                    break;

                case "plans":
                    var plan = await _master.SubscriptionPlans.FindAsync(id);
                    if (plan == null) return NotFound(new { message = "Subscription plan not found." });
                    plan.IsActive = true;
                    restoredLabel = $"Subscription Plan '{plan.Name}'";
                    break;

                case "subscriptions":
                    var sub = await _master.TenantSubscriptions.FindAsync(id);
                    if (sub == null) return NotFound(new { message = "Subscription not found." });
                    sub.Status = "Active";
                    if (sub.EndDate < DateTime.UtcNow) sub.EndDate = DateTime.UtcNow.AddMonths(1);
                    restoredLabel = $"Subscription SUB-{sub.Id:D3}";
                    break;

                case "terms":
                    var term = await _master.TermsAndConditions.FindAsync(id);
                    if (term == null) return NotFound(new { message = "Terms record not found." });
                    term.Status = "Draft";
                    restoredLabel = $"Terms '{term.Title}' (v{term.Version})";
                    break;

                default:
                    return BadRequest(new { message = $"Unknown archive category '{categoryKey}'." });
            }

            await _master.SaveChangesAsync();

            await _auditService.LogActionAsync(
                User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "SuperAdmin",
                User.FindFirstValue(ClaimTypes.Email) ?? "superadmin@carwash.com",
                "Platform Archive Restored",
                $"{key}/{id}",
                "Success",
                $"Restored {restoredLabel} from Super Admin Archive Center.",
                HttpContext.Connection.RemoteIpAddress?.ToString() ?? "Unknown");

            return Ok(new
            {
                success = true,
                message = $"{restoredLabel} has been restored successfully."
            });
        }
    }
}
