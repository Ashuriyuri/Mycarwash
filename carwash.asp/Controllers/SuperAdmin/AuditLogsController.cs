using carwash.asp.Controllers.Auth;
using System.Linq;
using System.Threading.Tasks;
using carwash.asp.DTOs.SuperAdmin;
using carwash.infrastructure.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace carwash.asp.Controllers.SuperAdmin
{
    [ApiController]
    [Route("api/superadmin/audit-logs")]
    [Tags("Super Admin - Audit")]
    [Authorize(Roles = AuthController.SuperAdminRoleName)]
    public class AuditLogsController : ControllerBase
    {
        private readonly IAuditService _auditService;

        public AuditLogsController(IAuditService auditService)
        {
            _auditService = auditService;
        }

        /// <summary>
        /// Retrieves the latest audit log entries for Super Admin activities.
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> GetAuditLogs([FromQuery] int count = 50)
        {
            if (count <= 0 || count > 500)
            {
                count = 50;
            }

            var logs = await _auditService.GetAuditLogsAsync(count);

            var response = logs.Select(x => new AuditLogResponseDto
            {
                Id = x.Id,
                UserId = x.UserId,
                UserEmail = x.UserEmail,
                Action = x.Action,
                TargetRecord = x.TargetRecord,
                Result = x.Result,
                Details = x.Details,
                IpAddress = x.IpAddress,
                TimestampUtc = x.TimestampUtc
            });

            return Ok(response);
        }
    }
}
