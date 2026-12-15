using carwash.asp.Controllers.Auth;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using carwash.asp.DTOs.SuperAdmin;
using carwash.infrastructure.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace carwash.asp.Controllers.SuperAdmin
{
    [ApiController]
    [Route("api/superadmin/profile")]
    [Tags("Super Admin - Profile")]
    [Authorize(Roles = AuthController.SuperAdminRoleName)]
    public class SuperAdminProfileController : ControllerBase
    {
        private readonly UserManager<IdentityUser> _userManager;
        private readonly IAuditService _auditService;

        public SuperAdminProfileController(
            UserManager<IdentityUser> userManager,
            IAuditService auditService)
        {
            _userManager = userManager;
            _auditService = auditService;
        }

        private string GetClientIp() =>
            HttpContext.Connection.RemoteIpAddress?.ToString() ?? "Unknown";

        /// <summary>
        /// Retrieves the current Super Admin profile details.
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> GetProfile()
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(userId))
            {
                return Unauthorized(new { message = "User identifier claim not found in token." });
            }

            var user = await _userManager.FindByIdAsync(userId);
            if (user == null)
            {
                return NotFound(new { message = "Super Admin user not found." });
            }

            var roles = await _userManager.GetRolesAsync(user);

            var response = new SuperAdminProfileResponseDto
            {
                UserId = user.Id,
                UserName = user.UserName,
                Email = user.Email,
                PhoneNumber = user.PhoneNumber,
                EmailConfirmed = user.EmailConfirmed,
                TwoFactorEnabled = user.TwoFactorEnabled,
                LockoutEnabled = user.LockoutEnabled,
                AccountStatus = user.LockoutEnd.HasValue && user.LockoutEnd > System.DateTimeOffset.UtcNow ? "Locked" : "Active",
                Roles = roles
            };

            return Ok(response);
        }

        /// <summary>
        /// Updates profile information (e.g., PhoneNumber). Role modifications are strictly disallowed.
        /// </summary>
        [HttpPut]
        public async Task<IActionResult> UpdateProfile([FromBody] SuperAdminUpdateProfileDto request)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(userId))
            {
                return Unauthorized(new { message = "User identifier claim not found." });
            }

            var user = await _userManager.FindByIdAsync(userId);
            if (user == null)
            {
                return NotFound(new { message = "Super Admin user not found." });
            }

            user.PhoneNumber = request.PhoneNumber;

            var updateResult = await _userManager.UpdateAsync(user);
            if (!updateResult.Succeeded)
            {
                return BadRequest(new
                {
                    message = "Failed to update profile.",
                    errors = updateResult.Errors.Select(e => e.Description)
                });
            }

            await _auditService.LogActionAsync(
                user.Id,
                user.Email ?? "Unknown",
                "SuperAdmin Profile Updated",
                $"AspNetUsers/{user.Id}",
                "Success",
                $"Updated phone number to: {request.PhoneNumber ?? "(none)"}",
                GetClientIp());

            return Ok(new
            {
                message = "Profile updated successfully.",
                phoneNumber = user.PhoneNumber
            });
        }

        /// <summary>
        /// Changes the Super Admin's password using secure Identity hashing.
        /// </summary>
        [HttpPost("change-password")]
        public async Task<IActionResult> ChangePassword([FromBody] SuperAdminChangePasswordDto request)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(userId))
            {
                return Unauthorized(new { message = "User identifier claim not found." });
            }

            var user = await _userManager.FindByIdAsync(userId);
            if (user == null)
            {
                return NotFound(new { message = "Super Admin user not found." });
            }

            var changeResult = await _userManager.ChangePasswordAsync(user, request.CurrentPassword, request.NewPassword);
            if (!changeResult.Succeeded)
            {
                await _auditService.LogActionAsync(
                    user.Id,
                    user.Email ?? "Unknown",
                    "SuperAdmin Password Change",
                    $"AspNetUsers/{user.Id}",
                    "Failed",
                    "Password change rejected by Identity policy.",
                    GetClientIp());

                return BadRequest(new
                {
                    message = "Password change failed.",
                    errors = changeResult.Errors.Select(e => e.Description)
                });
            }

            // Remove MustChangePassword claim if present
            var claims = await _userManager.GetClaimsAsync(user);
            var mcpClaims = claims.Where(c => c.Type == "MustChangePassword").ToList();
            foreach (var claim in mcpClaims)
            {
                await _userManager.RemoveClaimAsync(user, claim);
            }

            await _auditService.LogActionAsync(
                user.Id,
                user.Email ?? "Unknown",
                "SuperAdmin Password Change",
                $"AspNetUsers/{user.Id}",
                "Success",
                "Password changed successfully.",
                GetClientIp());

            return Ok(new { message = "Password changed successfully." });
        }
    }
}
