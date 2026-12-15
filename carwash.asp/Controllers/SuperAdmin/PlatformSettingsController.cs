using carwash.asp.Controllers.Auth;
using System;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using carwash.asp.DTOs.SuperAdmin;
using carwash.infrastructure.Data;
using carwash.infrastructure.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace carwash.asp.Controllers.SuperAdmin
{
    [ApiController]
    [Route("api/superadmin/settings")]
    [Authorize(Roles = AuthController.SuperAdminRoleName)]
    [Tags("Super Admin - Platform Settings")]
    public class PlatformSettingsController : ControllerBase
    {
        private readonly MasterCrmDbContext _context;
        private readonly IAuditService _auditService;

        public PlatformSettingsController(MasterCrmDbContext context, IAuditService auditService)
        {
            _context = context;
            _auditService = auditService;
        }

        private string GetUserId() => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "SuperAdmin";
        private string GetUserEmail() => User.FindFirstValue(ClaimTypes.Email) ?? "SuperAdmin";
        private string GetClientIp() => HttpContext.Connection.RemoteIpAddress?.ToString() ?? "Unknown";

        [HttpGet]
        public async Task<IActionResult> GetSettings()
        {
            var settings = await _context.PlatformSettings.OrderBy(s => s.Category).ThenBy(s => s.Key).ToListAsync();
            return Ok(settings);
        }

        [HttpPut]
        public async Task<IActionResult> UpdateSetting([FromBody] UpdateSettingDto request)
        {
            var setting = await _context.PlatformSettings.FirstOrDefaultAsync(s => s.Key == request.Key);
            if (setting == null)
            {
                return NotFound(new { message = $"Setting with key '{request.Key}' not found." });
            }

            setting.Value = request.Value;
            setting.LastUpdatedUtc = DateTime.UtcNow;
            await _context.SaveChangesAsync();

            await _auditService.LogActionAsync(
                GetUserId(),
                GetUserEmail(),
                "Platform Setting Updated",
                $"PlatformSettings/{setting.Id}",
                "Success",
                $"Updated setting '{setting.Key}'",
                GetClientIp());

            return Ok(new { message = $"Setting '{setting.Key}' updated successfully." });
        }
    }
}
