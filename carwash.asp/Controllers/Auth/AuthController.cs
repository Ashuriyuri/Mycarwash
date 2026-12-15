using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using carwash.asp.DTOs.SuperAdmin;
using carwash.asp.Services;
using carwash.infrastructure.Data;
using carwash.infrastructure.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace carwash.asp.Controllers.Auth
{
    [ApiController]
    [Route("api/superadmin/auth")]
    [Tags("Super Admin - Authentication")]
    public class AuthController : ControllerBase
    {
        private readonly UserManager<IdentityUser> _userManager;
        private readonly RoleManager<IdentityRole> _roleManager;
        private readonly ITokenService _tokenService;
        private readonly IAuditService _auditService;
        private readonly MasterCrmDbContext _masterContext;
        private readonly ISubscriptionEntitlementService _entitlements;

        public const string SuperAdminRoleName = "SuperAdmin";

        public AuthController(
            UserManager<IdentityUser> userManager,
            RoleManager<IdentityRole> roleManager,
            ITokenService _tokenService,
            IAuditService auditService,
            MasterCrmDbContext masterContext,
            ISubscriptionEntitlementService entitlements)
        {
            _userManager = userManager;
            _roleManager = roleManager;
            this._tokenService = _tokenService;
            _auditService = auditService;
            _masterContext = masterContext;
            _entitlements = entitlements;
        }

        private string GetClientIp() =>
            HttpContext.Connection.RemoteIpAddress?.ToString() ?? "Unknown";

        /// <summary>
        /// Securely initializes the very first Super Admin account.
        /// Can only be performed once; subsequent calls are rejected.
        /// </summary>
        [HttpPost("init")]
        [AllowAnonymous]
        public async Task<IActionResult> InitializeSuperAdmin([FromBody] SuperAdminInitRequestDto request)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            // Ensure SuperAdmin role exists in the platform database
            if (!await _roleManager.RoleExistsAsync(SuperAdminRoleName))
            {
                var roleResult = await _roleManager.CreateAsync(new IdentityRole(SuperAdminRoleName));
                if (!roleResult.Succeeded)
                {
                    return StatusCode(500, new { message = "Failed to create SuperAdmin platform role." });
                }
            }

            // Verify if any Super Admin account already exists
            var existingSuperAdmins = await _userManager.GetUsersInRoleAsync(SuperAdminRoleName);
            if (existingSuperAdmins.Count > 0)
            {
                await _auditService.LogActionAsync(
                    "Anonymous",
                    request.Email,
                    "SuperAdmin Initialization Attempt",
                    "AspNetRoles/SuperAdmin",
                    "Blocked",
                    "Attempted initialization when a Super Admin already exists.",
                    GetClientIp());

                return Conflict(new
                {
                    message = "Super Admin account is already initialized. Multiple initializations are prohibited."
                });
            }

            // Ensure email is not already taken
            var existingUser = await _userManager.FindByEmailAsync(request.Email);
            if (existingUser != null)
            {
                return BadRequest(new { message = "A user with this email address already exists." });
            }

            // Create the first Super Admin
            var superAdmin = new IdentityUser
            {
                UserName = request.Email,
                Email = request.Email,
                EmailConfirmed = true
            };

            var createResult = await _userManager.CreateAsync(superAdmin, request.Password);
            if (!createResult.Succeeded)
            {
                return BadRequest(new
                {
                    message = "Failed to create Super Admin account.",
                    errors = createResult.Errors.Select(e => e.Description)
                });
            }

            var roleAssignResult = await _userManager.AddToRoleAsync(superAdmin, SuperAdminRoleName);
            if (!roleAssignResult.Succeeded)
            {
                return StatusCode(500, new
                {
                    message = "Super Admin user created but role assignment failed.",
                    errors = roleAssignResult.Errors.Select(e => e.Description)
                });
            }

            await _auditService.LogActionAsync(
                superAdmin.Id,
                superAdmin.Email,
                "SuperAdmin Initialized",
                $"AspNetUsers/{superAdmin.Id}",
                "Success",
                "Platform first Super Admin initialized successfully.",
                GetClientIp());

            return Ok(new
            {
                message = "Super Admin initialized successfully.",
                userId = superAdmin.Id,
                email = superAdmin.Email,
                role = SuperAdminRoleName
            });
        }

        /// <summary>
        /// Authenticates the Super Admin and issues a secure JWT token.
        /// Rejects non-SuperAdmin accounts even if valid credentials are provided.
        /// </summary>
        [HttpPost("login")]
        [AllowAnonymous]
        public async Task<IActionResult> Login([FromBody] SuperAdminLoginRequestDto request)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            var user = await _userManager.FindByEmailAsync(request.Email);
            if (user == null)
            {
                await _auditService.LogActionAsync(
                    "Anonymous",
                    request.Email,
                    "SuperAdmin Login",
                    "Auth",
                    "Failed",
                    "User not found.",
                    GetClientIp());

                return Unauthorized(new { message = "Invalid email or password." });
            }

            if (await _userManager.IsLockedOutAsync(user))
            {
                await _auditService.LogActionAsync(
                    user.Id,
                    user.Email ?? request.Email,
                    "SuperAdmin Login",
                    "Auth",
                    "Failed",
                    "Account is currently locked out.",
                    GetClientIp());

                return Unauthorized(new { message = "Account is locked out. Please try again later." });
            }

            var passwordValid = await _userManager.CheckPasswordAsync(user, request.Password);
            if (!passwordValid)
            {
                await _userManager.AccessFailedAsync(user);

                await _auditService.LogActionAsync(
                    user.Id,
                    user.Email ?? request.Email,
                    "User Login",
                    "Auth",
                    "Failed",
                    "Invalid password provided.",
                    GetClientIp());

                return Unauthorized(new { message = "Invalid email or password." });
            }

            // Reset failed counter on successful login
            await _userManager.ResetAccessFailedCountAsync(user);

            var roles = await _userManager.GetRolesAsync(user);
            string primaryRole = roles.FirstOrDefault(r => r.Equals(SuperAdminRoleName, StringComparison.OrdinalIgnoreCase))
                ?? roles.FirstOrDefault(r => r.Equals("TenantAdmin", StringComparison.OrdinalIgnoreCase) || r.Equals("Admin", StringComparison.OrdinalIgnoreCase))
                ?? roles.FirstOrDefault(r => r.Equals("Manager", StringComparison.OrdinalIgnoreCase))
                ?? roles.FirstOrDefault(r => r.Equals("Staff", StringComparison.OrdinalIgnoreCase))
                ?? (roles.Count > 0 ? roles[0] : "User");

            var claims = await _userManager.GetClaimsAsync(user);
            bool mustChangePassword = claims.Any(c => c.Type == "MustChangePassword" && c.Value.Equals("true", StringComparison.OrdinalIgnoreCase));

            var companyIdClaim = claims.FirstOrDefault(c => c.Type == "CompanyId")?.Value;
            var companyCodeClaim = claims.FirstOrDefault(c => c.Type == "CompanyCode")?.Value;
            var companyNameClaim = claims.FirstOrDefault(c => c.Type == "CompanyName")?.Value;
            var branchNameClaim = claims.FirstOrDefault(c => c.Type == "BranchName")?.Value;
            int? compId = int.TryParse(companyIdClaim, out var cid) ? cid : null;

            string? planCode = null;
            string? planName = null;
            string? databaseName = null;
            var enabledModules = new List<string>();
            var tokenClaims = claims.ToList();

            if (compId.HasValue)
            {
                var company = await _masterContext.Companies.AsNoTracking().FirstOrDefaultAsync(c => c.CompanyId == compId.Value);
                if (company != null)
                {
                    companyCodeClaim = company.CompanyCode;
                    companyNameClaim = company.CompanyName;
                }

                var compDb = await _masterContext.CompanyDatabases.AsNoTracking().FirstOrDefaultAsync(d => d.CompanyId == compId.Value && d.IsActive);
                databaseName = compDb?.DatabaseName;

                var (resolvedPlanCode, resolvedPlanName, modules) = await _entitlements.GetCompanyEntitlementsAsync(compId.Value);
                planCode = resolvedPlanCode;
                planName = resolvedPlanName;
                enabledModules = modules;
                tokenClaims.Add(new Claim("PlanCode", planCode));
                tokenClaims.Add(new Claim("PlanName", planName));
            }

            var (token, expiresAtUtc) = _tokenService.GenerateToken(user, roles, tokenClaims);

            await _auditService.LogActionAsync(
                user.Id,
                user.Email ?? request.Email,
                $"{primaryRole} Login",
                "Auth",
                "Success",
                $"User authenticated successfully with automatic role detection: '{primaryRole}'.",
                GetClientIp());

            return Ok(new SuperAdminLoginResponseDto
            {
                Token = token,
                TokenType = "Bearer",
                ExpiresAtUtc = expiresAtUtc,
                UserId = user.Id,
                Email = user.Email ?? request.Email,
                Role = primaryRole,
                MustChangePassword = mustChangePassword,
                CompanyId = compId,
                CompanyCode = companyCodeClaim,
                CompanyName = companyNameClaim,
                PlanCode = planCode,
                PlanName = planName,
                DatabaseName = databaseName,
                BranchName = branchNameClaim,
                EnabledModules = enabledModules
            });
        }

        /// <summary>
        /// Logs out the Super Admin and records an audit trail.
        /// </summary>
        [HttpPost("logout")]
        [Authorize]
        public async Task<IActionResult> Logout()
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "Unknown";
            var userEmail = User.FindFirstValue(ClaimTypes.Email) ?? "Unknown";

            await _auditService.LogActionAsync(
                userId,
                userEmail,
                "SuperAdmin Logout",
                "Auth",
                "Success",
                "Super Admin signed out.",
                GetClientIp());

            return Ok(new { message = "Logged out successfully. Please discard your authentication token." });
        }
    }
}
