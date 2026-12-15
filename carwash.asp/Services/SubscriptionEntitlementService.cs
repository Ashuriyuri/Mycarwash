using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using carwash.domain.entities;
using carwash.infrastructure.Data;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace carwash.asp.Services
{
    public class SubscriptionEntitlementService : ISubscriptionEntitlementService
    {
        private readonly MasterCrmDbContext _masterContext;
        private static readonly SemaphoreSlim _initLock = new(1, 1);
        private static bool _initialized;

        public SubscriptionEntitlementService(MasterCrmDbContext masterContext)
        {
            _masterContext = masterContext;
        }

        public async Task EnsureInitializedAsync()
        {
            if (_initialized) return;

            await _initLock.WaitAsync();
            try
            {
                if (_initialized) return;
                await DbSeeder.EnsureEntitlementTableAndDefaultsAsync(_masterContext);
                _initialized = true;
            }
            finally
            {
                _initLock.Release();
            }
        }

        public async Task<(string PlanCode, string PlanName, List<string> EnabledModules)> GetCompanyEntitlementsAsync(int companyId)
        {
            await EnsureInitializedAsync();

            var activeSub = await _masterContext.TenantSubscriptions
                .Include(s => s.SubscriptionPlan)
                    .ThenInclude(p => p!.Entitlements)
                .AsNoTracking()
                .Where(s => s.CompanyId == companyId && s.Status == "Active")
                .OrderByDescending(s => s.CreatedAt)
                .FirstOrDefaultAsync();

            string planCode = activeSub?.SubscriptionPlan?.Code ?? "BASIC";
            string planName = activeSub?.SubscriptionPlan?.Name ?? "Basic Plan";
            var enabledSet = ExtractEnabledModuleKeys(activeSub?.SubscriptionPlan?.Entitlements, planCode);
            return (planCode, planName, enabledSet.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList());
        }

        public async Task<TenantAccessResult> ValidateTenantAccessAsync(
            ClaimsPrincipal user,
            HttpContext httpContext,
            string? requiredModuleKey = null,
            params string[] allowedRoles)
        {
            await EnsureInitializedAsync();

            if (user.Identity == null || !user.Identity.IsAuthenticated)
            {
                return new TenantAccessResult
                {
                    IsAuthorized = false,
                    ErrorResult = new UnauthorizedObjectResult(new { message = "Authentication required." })
                };
            }

            bool isSuperAdmin = user.IsInRole("SuperAdmin");
            if (!isSuperAdmin && allowedRoles != null && allowedRoles.Length > 0)
            {
                bool roleMatched = allowedRoles.Any(r =>
                    user.IsInRole(r) ||
                    (r.Equals("Admin", StringComparison.OrdinalIgnoreCase) && user.IsInRole("TenantAdmin")) ||
                    (r.Equals("TenantAdmin", StringComparison.OrdinalIgnoreCase) && user.IsInRole("Admin")));

                if (!roleMatched)
                {
                    return new TenantAccessResult
                    {
                        IsAuthorized = false,
                        ErrorResult = new ObjectResult(new { error = "ROLE_FORBIDDEN", message = "Your account role is not authorized to perform this action." })
                        {
                            StatusCode = StatusCodes.Status403Forbidden
                        }
                    };
                }
            }

            int companyId;
            if (isSuperAdmin)
            {
                if (httpContext.Request.Query.TryGetValue("companyId", out var qCid) && int.TryParse(qCid, out var parsedCid) && parsedCid > 0)
                {
                    companyId = parsedCid;
                }
                else
                {
                    var claimCid = user.FindFirst("CompanyId")?.Value;
                    if (int.TryParse(claimCid, out var cCid) && cCid > 0)
                    {
                        companyId = cCid;
                    }
                    else
                    {
                        var t1 = await _masterContext.Companies.AsNoTracking()
                            .Where(c => c.CompanyCode == "TENANT-001" || c.CompanyCode == "MICRO01")
                            .Select(c => c.CompanyId)
                            .FirstOrDefaultAsync();
                        companyId = t1 > 0 ? t1 : 4;
                    }
                }
            }
            else
            {
                // Strict tenant isolation: non-SuperAdmin tokens may NEVER override CompanyId via query parameters
                var claim = user.FindFirst("CompanyId")?.Value;
                if (!int.TryParse(claim, out companyId) || companyId <= 0)
                {
                    return new TenantAccessResult
                    {
                        IsAuthorized = false,
                        ErrorResult = new ObjectResult(new { error = "TENANT_CLAIM_MISSING", message = "Tenant identity claim is missing or invalid." })
                        {
                            StatusCode = StatusCodes.Status403Forbidden
                        }
                    };
                }
            }

            var company = await _masterContext.Companies.AsNoTracking().FirstOrDefaultAsync(c => c.CompanyId == companyId);
            if (company == null || !company.IsActive)
            {
                return new TenantAccessResult
                {
                    IsAuthorized = false,
                    CompanyId = companyId,
                    ErrorResult = new ObjectResult(new { error = "TENANT_INACTIVE", message = "Tenant organization is inactive or does not exist." })
                    {
                        StatusCode = StatusCodes.Status403Forbidden
                    }
                };
            }

            var activeSub = await _masterContext.TenantSubscriptions
                .Include(s => s.SubscriptionPlan)
                    .ThenInclude(p => p!.Entitlements)
                .AsNoTracking()
                .Where(s => s.CompanyId == companyId && s.Status == "Active")
                .OrderByDescending(s => s.CreatedAt)
                .FirstOrDefaultAsync();

            if (activeSub?.SubscriptionPlan == null || activeSub.EndDate < DateTime.UtcNow)
            {
                return new TenantAccessResult
                {
                    IsAuthorized = false,
                    CompanyId = companyId,
                    ErrorResult = new ObjectResult(new
                    {
                        error = "SUBSCRIPTION_INACTIVE",
                        message = "An active subscription is required to access this module. Please contact Super Admin."
                    })
                    {
                        StatusCode = StatusCodes.Status403Forbidden
                    }
                };
            }

            string planCode = activeSub.SubscriptionPlan.Code;
            string planName = activeSub.SubscriptionPlan.Name;
            var enabledModules = ExtractEnabledModuleKeys(activeSub.SubscriptionPlan.Entitlements, planCode);

            if (!string.IsNullOrWhiteSpace(requiredModuleKey) && !enabledModules.Contains(requiredModuleKey))
            {
                return new TenantAccessResult
                {
                    IsAuthorized = false,
                    CompanyId = companyId,
                    PlanCode = planCode,
                    PlanName = planName,
                    EnabledModules = enabledModules,
                    ErrorResult = new ObjectResult(new
                    {
                        error = "MODULE_NOT_ENTITLED",
                        module = requiredModuleKey,
                        planCode,
                        planName,
                        message = $"The '{requiredModuleKey}' module is not included in your {planName}. Upgrade to the Platinum Plan to unlock this feature."
                    })
                    {
                        StatusCode = StatusCodes.Status403Forbidden
                    }
                };
            }

            return new TenantAccessResult
            {
                IsAuthorized = true,
                CompanyId = companyId,
                PlanCode = planCode,
                PlanName = planName,
                EnabledModules = enabledModules
            };
        }

        private static HashSet<string> ExtractEnabledModuleKeys(IEnumerable<SubscriptionPlanEntitlement>? entitlements, string planCode)
        {
            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (entitlements != null)
            {
                foreach (var e in entitlements)
                {
                    if (e.IsEnabled && !string.IsNullOrWhiteSpace(e.ModuleKey))
                    {
                        set.Add(e.ModuleKey);
                    }
                }
            }

            if (set.Count == 0)
            {
                bool isGold = planCode.Equals("GOLD", StringComparison.OrdinalIgnoreCase);
                bool isPlat = planCode.Equals("PLATINUM", StringComparison.OrdinalIgnoreCase)
                    || planCode.Equals("PREMIUM", StringComparison.OrdinalIgnoreCase);

                foreach (var def in CrmModuleKeys.GetDefaultDefinitions())
                {
                    if (isGold ? def.GoldEnabled : (isPlat ? def.PlatinumEnabled : def.BasicEnabled))
                    {
                        set.Add(def.Key);
                    }
                }
            }

            return set;
        }
    }
}
