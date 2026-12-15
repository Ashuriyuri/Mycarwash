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
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace carwash.asp.Controllers.SuperAdmin
{
    [ApiController]
    [Route("api/superadmin/tenants")]
    [Authorize(Roles = AuthController.SuperAdminRoleName)]
    [Tags("Super Admin - Tenant Management")]
    public class TenantAccountsController : ControllerBase
    {
        private readonly MasterCrmDbContext _context;
        private readonly UserManager<IdentityUser> _userManager;
        private readonly RoleManager<IdentityRole> _roleManager;
        private readonly IAuditService _auditService;
        private readonly IEmailService _emailService;

        public const string TenantAdminRole = "TenantAdmin";

        public TenantAccountsController(
            MasterCrmDbContext context,
            UserManager<IdentityUser> userManager,
            RoleManager<IdentityRole> roleManager,
            IAuditService auditService,
            IEmailService emailService)
        {
            _context = context;
            _userManager = userManager;
            _roleManager = roleManager;
            _auditService = auditService;
            _emailService = emailService;
        }

        private string GetUserId() => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "SuperAdmin";
        private string GetUserEmail() => User.FindFirstValue(ClaimTypes.Email) ?? "SuperAdmin";
        private string GetClientIp() => HttpContext.Connection.RemoteIpAddress?.ToString() ?? "Unknown";

        [HttpGet]
        public async Task<IActionResult> GetTenants(
            [FromQuery] string? search = null,
            [FromQuery] string? type = null,
            [FromQuery] bool? isActive = null)
        {
            var query = _context.Companies.AsQueryable();

            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim().ToLower();
                query = query.Where(c => c.CompanyName.ToLower().Contains(term) || c.CompanyCode.ToLower().Contains(term));
            }

            if (!string.IsNullOrWhiteSpace(type) && type != "All Plans" && type != "All Types")
            {
                query = query.Where(c => c.CompanyType == type);
            }

            if (isActive.HasValue)
            {
                query = query.Where(c => c.IsActive == isActive.Value);
            }

            var companies = await query.OrderBy(c => c.CompanyId).ToListAsync();

            var tenantDtos = new List<TenantResponseDto>();
            foreach (var c in companies)
            {
                var sub = await _context.TenantSubscriptions
                    .Include(s => s.SubscriptionPlan)
                    .Where(s => s.CompanyId == c.CompanyId)
                    .OrderByDescending(s => s.CreatedAt)
                    .FirstOrDefaultAsync();

                var dbInfo = await _context.CompanyDatabases
                    .FirstOrDefaultAsync(d => d.CompanyId == c.CompanyId);

                var branchCount = await _context.Devices
                    .CountAsync(d => d.CompanyId == c.CompanyId);

                // Admin email resolution
                string adminEmail = c.BusinessEmail ?? "admin@carwashcrm.com";
                var adminUser = await _userManager.FindByEmailAsync(adminEmail);
                if (adminUser == null && !string.IsNullOrWhiteSpace(c.BusinessEmail))
                {
                    adminUser = await _userManager.FindByEmailAsync("admin@carwashcrm.com");
                }

                // Account status mapping: Active, Inactive, Suspended, Archived
                string accountStatus = c.IsActive ? "Active" : "Archived";

                // Subscription status mapping: Active, Expired, Deactivated, Cancelled
                string subStatus = sub?.Status ?? "Inactive";
                if (sub != null && sub.Status == "Active" && sub.EndDate < DateTime.UtcNow)
                {
                    subStatus = "Expired";
                }

                string ownerName = "Juan Dela Cruz";
                if (c.CompanyCode == "TENANT-002")
                {
                    ownerName = "Maria Santos";
                }
                else if (c.CompanyCode != "TENANT-001" && c.CompanyCode != "MICRO01")
                {
                    ownerName = !string.IsNullOrEmpty(c.ContactNumber) ? "Registered Owner" : "Owner";
                }

                tenantDtos.Add(new TenantResponseDto
                {
                    CompanyId = c.CompanyId,
                    CompanyCode = c.CompanyCode,
                    CompanyName = c.CompanyName,
                    OwnerName = ownerName,
                    AdminEmail = adminUser?.Email ?? c.BusinessEmail,
                    CompanyType = c.CompanyType ?? "Micro Company",
                    BusinessEmail = c.BusinessEmail,
                    ContactNumber = c.ContactNumber,
                    BusinessAddress = c.BusinessAddress,
                    IsActive = c.IsActive,
                    AccountStatus = accountStatus,
                    CreatedAt = c.CreatedAt,

                    SubscriptionId = sub?.Id,
                    CurrentPlanName = sub?.SubscriptionPlan?.Name ?? "Basic Plan",
                    CurrentPlanCode = sub?.SubscriptionPlan?.Code ?? "BASIC",
                    SubscriptionStatus = subStatus,
                    PaymentStatus = sub?.PaymentStatus ?? "Paid",
                    SubscriptionStartDate = sub?.StartDate,
                    SubscriptionEndDate = sub?.EndDate,
                    SubscriptionAmount = sub?.Amount ?? 1500.00m,
                    BillingPeriod = sub?.BillingPeriod ?? "Monthly",
                    AllowsBranchManagement = sub?.SubscriptionPlan?.AllowsBranchManagement ?? false,
                    MaxBranches = sub?.SubscriptionPlan?.MaxBranches ?? 1,
                    BranchCount = branchCount,
                    DatabaseServer = dbInfo?.ServerName ?? "CloudSQL-Cluster1",
                    DatabaseName = dbInfo?.DatabaseName ?? $"db_{c.CompanyCode.ToLower()}"
                });
            }

            return Ok(tenantDtos);
        }

        [HttpGet("{id}")]
        public async Task<IActionResult> GetTenantById(int id)
        {
            var company = await _context.Companies.FindAsync(id);
            if (company == null) return NotFound(new { message = "Tenant company not found." });

            await DbSeeder.EnsureEntitlementTableAndDefaultsAsync(_context);
            var sub = await _context.TenantSubscriptions
                .Include(s => s.SubscriptionPlan)
                    .ThenInclude(p => p!.Entitlements)
                .Where(s => s.CompanyId == company.CompanyId)
                .OrderByDescending(s => s.CreatedAt)
                .FirstOrDefaultAsync();

            var dbInfo = await _context.CompanyDatabases
                .FirstOrDefaultAsync(d => d.CompanyId == company.CompanyId);

            var devices = await _context.Devices
                .Where(d => d.CompanyId == company.CompanyId)
                .ToListAsync();

            string adminEmail = company.BusinessEmail ?? "admin@carwashcrm.com";
            var adminUser = await _userManager.FindByEmailAsync(adminEmail);

            string accountStatus = company.IsActive ? "Active" : "Archived";
            string subStatus = sub?.Status ?? "Inactive";
            if (sub != null && sub.Status == "Active" && sub.EndDate < DateTime.UtcNow)
            {
                subStatus = "Expired";
            }

            var planCode = sub?.SubscriptionPlan?.Code ?? "BASIC";
            var modules = CrmModuleKeys.ExpandDisplayModules(sub?.SubscriptionPlan?.Entitlements, planCode);

            string detailOwnerName = company.CompanyCode == "TENANT-002" ? "Maria Santos" : "Juan Dela Cruz";

            var dto = new TenantResponseDto
            {
                CompanyId = company.CompanyId,
                CompanyCode = company.CompanyCode,
                CompanyName = company.CompanyName,
                OwnerName = detailOwnerName,
                AdminEmail = adminUser?.Email ?? company.BusinessEmail,
                CompanyType = company.CompanyType,
                BusinessEmail = company.BusinessEmail,
                ContactNumber = company.ContactNumber,
                BusinessAddress = company.BusinessAddress,
                IsActive = company.IsActive,
                AccountStatus = accountStatus,
                CreatedAt = company.CreatedAt,

                SubscriptionId = sub?.Id,
                CurrentPlanName = sub?.SubscriptionPlan?.Name ?? "Basic Plan",
                CurrentPlanCode = planCode,
                SubscriptionStatus = subStatus,
                PaymentStatus = sub?.PaymentStatus ?? "Paid",
                SubscriptionStartDate = sub?.StartDate,
                SubscriptionEndDate = sub?.EndDate,
                SubscriptionAmount = sub?.Amount ?? 1500.00m,
                BillingPeriod = sub?.BillingPeriod ?? "Monthly",
                AllowsBranchManagement = sub?.SubscriptionPlan?.AllowsBranchManagement ?? false,
                MaxBranches = sub?.SubscriptionPlan?.MaxBranches ?? 1,
                BranchCount = devices.Count,
                DatabaseServer = dbInfo?.ServerName ?? "CloudSQL-Cluster1",
                DatabaseName = dbInfo?.DatabaseName ?? $"db_{company.CompanyCode.ToLower()}",
                Branches = devices.Select(d => d.DeviceName).ToList(),
                AvailableModules = modules
            };

            return Ok(dto);
        }

        [HttpPost]
        public async Task<IActionResult> CreateTenant([FromBody] CreateTenantRequestDto request)
        {
            if (!ModelState.IsValid) return BadRequest(ModelState);

            var normalizedName = request.CompanyName.Trim();
            var normalizedCode = string.IsNullOrWhiteSpace(request.CompanyCode)
                ? (normalizedName.Length >= 4 ? normalizedName.Substring(0, 4).ToUpper() + "01" : "TNT01")
                : request.CompanyCode.Trim().ToUpper();

            // Validate duplicate company name or code
            if (await _context.Companies.AnyAsync(c => c.CompanyName.ToLower() == normalizedName.ToLower()))
            {
                return BadRequest(new { message = $"A tenant with Company Name '{normalizedName}' already exists." });
            }

            if (await _context.Companies.AnyAsync(c => c.CompanyCode == normalizedCode))
            {
                return BadRequest(new { message = $"A tenant with Company Code '{normalizedCode}' already exists." });
            }

            // Find subscription plan
            var planCodeUpper = request.SubscriptionPlanCode.ToUpper();
            var plan = await _context.SubscriptionPlans
                .FirstOrDefaultAsync(p => p.Code == planCodeUpper || p.Name.ToUpper().Contains(planCodeUpper));

            if (plan == null)
            {
                plan = await _context.SubscriptionPlans.FirstOrDefaultAsync(p => p.Code == "BASIC")
                       ?? throw new InvalidOperationException("Default Basic plan not found.");
            }

            // Check duplicate email
            var existingUser = await _userManager.FindByEmailAsync(request.AdminEmail);
            if (existingUser != null)
            {
                return BadRequest(new { message = "The specified Admin Email is already in use by another account." });
            }

            // 1. Create Company
            var company = new Company
            {
                CompanyName = normalizedName,
                CompanyCode = normalizedCode,
                CompanyType = plan.AllowsBranchManagement ? "Multi-Branch Company" : (plan.Code == "PLATINUM" ? "Big Company" : "Micro Company"),
                BusinessEmail = request.AdminEmail.Trim(),
                ContactNumber = request.ContactNumber,
                BusinessAddress = request.BusinessAddress,
                IsActive = true,
                CreatedAt = DateTime.UtcNow
            };
            _context.Companies.Add(company);
            await _context.SaveChangesAsync();

            // 2. Controlled Database Provisioning
            string dbName = $"db_{normalizedCode.ToLower()}_crm";
            if (request.ProvisionDatabase)
            {
                var compDb = new CompanyDatabase
                {
                    CompanyId = company.CompanyId,
                    ServerName = "db80919.public.databaseasp.net",
                    DatabaseName = dbName,
                    IsActive = true
                };
                _context.CompanyDatabases.Add(compDb);
            }

            // 3. Create Tenant Subscription
            var isYearly = request.BillingPeriod.Equals("Yearly", StringComparison.OrdinalIgnoreCase);
            var subAmount = isYearly ? plan.PriceYearly : plan.PriceMonthly;
            var startDate = request.SubscriptionStartDate ?? DateTime.UtcNow;
            var endDate = request.SubscriptionExpirationDate ?? (isYearly ? startDate.AddYears(1) : startDate.AddMonths(1));

            var tenantSub = new TenantSubscription
            {
                CompanyId = company.CompanyId,
                SubscriptionPlanId = plan.Id,
                BillingPeriod = isYearly ? "Yearly" : "Monthly",
                Amount = subAmount,
                StartDate = startDate,
                EndDate = endDate,
                NextBillingDate = endDate,
                Status = "Active",
                PaymentStatus = "Paid",
                CreatedAt = DateTime.UtcNow
            };
            _context.TenantSubscriptions.Add(tenantSub);

            // Initial subscription payment record
            var initialPayment = new SubscriptionPayment
            {
                TenantSubscription = tenantSub,
                CompanyId = company.CompanyId,
                Amount = subAmount,
                DueDate = startDate.AddDays(7),
                PaymentDate = DateTime.UtcNow,
                PaymentStatus = "Paid",
                PaymentMethod = "System Initial",
                PaymentReference = $"PAY-{normalizedCode}",
                CreatedAt = DateTime.UtcNow
            };
            _context.SubscriptionPayments.Add(initialPayment);
            await _context.SaveChangesAsync();

            // 4. Create Tenant Admin Identity Account
            if (!await _roleManager.RoleExistsAsync(TenantAdminRole))
            {
                await _roleManager.CreateAsync(new IdentityRole(TenantAdminRole));
            }

            var tenantAdmin = new IdentityUser
            {
                UserName = request.AdminEmail.Trim(),
                Email = request.AdminEmail.Trim(),
                EmailConfirmed = true
            };

            var userResult = await _userManager.CreateAsync(tenantAdmin, string.IsNullOrWhiteSpace(request.AdminPassword) ? "TenantAdmin123!" : request.AdminPassword);
            if (userResult.Succeeded)
            {
                await _userManager.AddToRoleAsync(tenantAdmin, TenantAdminRole);
                await _userManager.AddClaimsAsync(tenantAdmin, new[]
                {
                    new Claim("CompanyId", company.CompanyId.ToString()),
                    new Claim("CompanyCode", company.CompanyCode),
                    new Claim("CompanyName", company.CompanyName)
                });
            }

            await _auditService.LogActionAsync(
                GetUserId(),
                GetUserEmail(),
                "Tenant Created",
                $"Companies/{company.CompanyId}",
                "Success",
                $"Created tenant '{company.CompanyName}' ({company.CompanyCode}) with plan '{plan.Name}'. Admin: {request.AdminEmail}",
                GetClientIp());

            return CreatedAtAction(nameof(GetTenantById), new { id = company.CompanyId }, new { companyId = company.CompanyId, companyCode = company.CompanyCode, message = "Tenant registered successfully." });
        }

        [HttpPut("{id}")]
        public async Task<IActionResult> UpdateTenant(int id, [FromBody] UpdateTenantRequestDto request)
        {
            if (!ModelState.IsValid) return BadRequest(ModelState);

            var company = await _context.Companies.FindAsync(id);
            if (company == null) return NotFound(new { message = "Tenant company not found." });

            company.CompanyName = request.CompanyName.Trim();
            if (!string.IsNullOrWhiteSpace(request.CompanyType)) company.CompanyType = request.CompanyType;
            if (!string.IsNullOrWhiteSpace(request.BusinessEmail)) company.BusinessEmail = request.BusinessEmail.Trim();
            company.ContactNumber = request.ContactNumber;
            company.BusinessAddress = request.BusinessAddress;

            if (!string.IsNullOrWhiteSpace(request.AccountStatus))
            {
                company.IsActive = request.AccountStatus == "Active";
            }

            await _context.SaveChangesAsync();

            await _auditService.LogActionAsync(
                GetUserId(),
                GetUserEmail(),
                "Tenant Updated",
                $"Companies/{company.CompanyId}",
                "Success",
                $"Updated info for tenant '{company.CompanyName}'",
                GetClientIp());

            return Ok(new { message = "Tenant updated successfully." });
        }

        [HttpPut("{id}/archive")]
        public async Task<IActionResult> ArchiveTenant(int id)
        {
            var company = await _context.Companies.FindAsync(id);
            if (company == null) return NotFound(new { message = "Tenant company not found." });

            company.IsActive = false;
            await _context.SaveChangesAsync();

            await _auditService.LogActionAsync(
                GetUserId(),
                GetUserEmail(),
                "Tenant Archived",
                $"Companies/{company.CompanyId}",
                "Success",
                $"Archived tenant '{company.CompanyName}' (ID: {company.CompanyId}). Data and operational records preserved.",
                GetClientIp());

            return Ok(new { message = $"Tenant '{company.CompanyName}' archived successfully. Records preserved." });
        }

        [HttpPut("{id}/status")]
        public async Task<IActionResult> SetTenantStatus(int id, [FromBody] bool isActive)
        {
            var company = await _context.Companies.FindAsync(id);
            if (company == null) return NotFound(new { message = "Tenant company not found." });

            company.IsActive = isActive;
            await _context.SaveChangesAsync();

            await _auditService.LogActionAsync(
                GetUserId(),
                GetUserEmail(),
                isActive ? "Tenant Activated" : "Tenant Deactivated",
                $"Companies/{company.CompanyId}",
                "Success",
                $"Changed active status to {isActive}",
                GetClientIp());

            return Ok(new { message = $"Tenant status changed to {(isActive ? "Active" : "Inactive")}." });
        }

        [HttpPut("{id}/subscription/toggle")]
        public async Task<IActionResult> ToggleSubscription(int id, [FromBody] UpdateSubscriptionStatusDto request)
        {
            var company = await _context.Companies.FindAsync(id);
            if (company == null) return NotFound(new { message = "Tenant company not found." });

            var sub = await _context.TenantSubscriptions
                .Where(s => s.CompanyId == id)
                .OrderByDescending(s => s.CreatedAt)
                .FirstOrDefaultAsync();

            if (sub == null) return NotFound(new { message = "Subscription record not found for tenant." });

            var targetStatus = request.Status;

            // Reactivation eligibility validation:
            // "Reactivation must not automatically reactivate a suspended or archived tenant. Check the tenant's eligibility and subscription validity."
            if (targetStatus.Equals("Active", StringComparison.OrdinalIgnoreCase))
            {
                if (!company.IsActive)
                {
                    return BadRequest(new
                    {
                        message = $"Cannot reactivate subscription: Tenant account '{company.CompanyName}' is currently Archived or Inactive. Activate the tenant account first."
                    });
                }
            }

            sub.Status = targetStatus;
            await _context.SaveChangesAsync();

            await _auditService.LogActionAsync(
                GetUserId(),
                GetUserEmail(),
                $"Subscription {targetStatus}",
                $"Companies/{company.CompanyId}/Subscription/{sub.Id}",
                "Success",
                $"Changed subscription status of tenant '{company.CompanyName}' to '{targetStatus}'",
                GetClientIp());

            return Ok(new { message = $"Subscription status successfully updated to '{targetStatus}'." });
        }

        [HttpGet("{id}/activity")]
        public async Task<IActionResult> GetTenantActivity(int id)
        {
            var activities = await _context.SuperAdminAuditLogs
                .Where(a => a.TargetRecord.Contains($"Companies/{id}"))
                .OrderByDescending(a => a.TimestampUtc)
                .Take(25)
                .Select(a => new
                {
                    a.Id,
                    a.Action,
                    PerformedByEmail = a.UserEmail,
                    Status = a.Result,
                    a.Details,
                    Timestamp = a.TimestampUtc
                })
                .ToListAsync();

            return Ok(activities);
        }

        [HttpPost("email")]
        public async Task<IActionResult> SendTenantEmail([FromBody] SendEmailDispatchDto request)
        {
            var company = await _context.Companies.FindAsync(request.CompanyId);
            if (company == null) return NotFound(new { message = "Tenant company not found." });

            if (string.IsNullOrWhiteSpace(request.RecipientEmail))
            {
                return BadRequest(new { message = "Recipient email is required." });
            }

            var success = await _emailService.SendEmailAsync(
                company.CompanyId,
                request.RecipientEmail.Trim(),
                request.Subject,
                request.Body,
                request.EmailTemplate,
                GetUserEmail());

            await _auditService.LogActionAsync(
                GetUserId(),
                GetUserEmail(),
                "Tenant Email Dispatched",
                $"Companies/{company.CompanyId}",
                success ? "Success" : "Failed",
                $"Dispatched email '{request.Subject}' to {request.RecipientEmail}",
                GetClientIp());

            if (!success)
            {
                return StatusCode(500, new { message = "Failed to deliver email. Check email notification logs for details." });
            }

            return Ok(new { message = $"Email successfully dispatched to {request.RecipientEmail}." });
        }
    }
}
