using System;
using System.Collections.Generic;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace carwash.asp.Services
{
    public sealed class TenantAccessResult
    {
        public bool IsAuthorized { get; init; }
        public int CompanyId { get; init; }
        public string PlanCode { get; init; } = "BASIC";
        public string PlanName { get; init; } = "Basic Plan";
        public HashSet<string> EnabledModules { get; init; } = new(StringComparer.OrdinalIgnoreCase);
        public IActionResult? ErrorResult { get; init; }
    }

    public interface ISubscriptionEntitlementService
    {
        Task EnsureInitializedAsync();
        Task<TenantAccessResult> ValidateTenantAccessAsync(
            ClaimsPrincipal user,
            HttpContext httpContext,
            string? requiredModuleKey = null,
            params string[] allowedRoles);
        Task<(string PlanCode, string PlanName, List<string> EnabledModules)> GetCompanyEntitlementsAsync(int companyId);
    }
}
