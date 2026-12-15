using carwash.asp.Controllers.Auth;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using carwash.infrastructure.Data;
using carwash.infrastructure.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace carwash.asp.Controllers.SuperAdmin
{
    [ApiController]
    [Route("api/superadmin/backup-restore")]
    [Authorize(Roles = AuthController.SuperAdminRoleName)]
    [Tags("Super Admin - Backup and Restore")]
    public class BackupRestoreController : ControllerBase
    {
        private readonly MasterCrmDbContext _context;
        private readonly IBackupService _backupService;
        private readonly IAuditService _auditService;

        public BackupRestoreController(
            MasterCrmDbContext context,
            IBackupService backupService,
            IAuditService auditService)
        {
            _context = context;
            _backupService = backupService;
            _auditService = auditService;
        }

        private string GetUserId() => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "SuperAdmin";
        private string GetUserEmail() => User.FindFirstValue(ClaimTypes.Email) ?? "SuperAdmin";
        private string GetClientIp() => HttpContext.Connection.RemoteIpAddress?.ToString() ?? "Unknown";

        [HttpGet("history")]
        public async Task<IActionResult> GetBackupHistory()
        {
            var history = await _context.BackupHistories
                .OrderByDescending(b => b.CreatedAt)
                .ToListAsync();

            return Ok(history);
        }

        [HttpPost("backup")]
        public async Task<IActionResult> CreateBackup([FromQuery] string targetDb = "MasterCrm", [FromQuery] string type = "FullScript")
        {
            var result = await _backupService.CreateBackupAsync(targetDb, type, GetUserEmail());

            await _auditService.LogActionAsync(
                GetUserId(),
                GetUserEmail(),
                "Database Backup Created",
                $"BackupHistories/{result.Id}",
                "Success",
                $"Backup created: {result.FileName} ({result.FileSizeBytes} bytes)",
                GetClientIp());

            return Ok(result);
        }

        [HttpPost("restore/{id}")]
        public async Task<IActionResult> RestoreBackup(int id, [FromQuery] bool confirmRestore = false)
        {
            // Safety requirement: Require explicit confirmation before restoring
            if (!confirmRestore)
            {
                return BadRequest(new { message = "Restoration aborted: Explicit confirmation (confirmRestore=true) is required." });
            }

            var success = await _backupService.ValidateAndRestoreAsync(id, GetUserEmail());
            if (!success)
            {
                await _auditService.LogActionAsync(
                    GetUserId(),
                    GetUserEmail(),
                    "Database Restore Failed",
                    $"BackupHistories/{id}",
                    "Failed",
                    "Restoration failed file integrity validation.",
                    GetClientIp());

                return BadRequest(new { message = "Restoration failed: Backup file could not be verified or is corrupt." });
            }

            await _auditService.LogActionAsync(
                GetUserId(),
                GetUserEmail(),
                "Database Restored",
                $"BackupHistories/{id}",
                "Success",
                $"Restored backup ID {id}",
                GetClientIp());

            return Ok(new { message = "Backup validated and restoration successfully executed (Pre-restore safety snapshot saved)." });
        }

        [HttpGet("download/{id}")]
        public async Task<IActionResult> DownloadBackup(int id)
        {
            var file = await _backupService.GetBackupFileAsync(id);
            if (file == null) return NotFound(new { message = "Backup file not found on server." });

            return File(file.Value.Bytes, "application/sql", file.Value.FileName);
        }
    }
}
