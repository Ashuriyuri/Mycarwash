using System.Collections.Generic;
using System.Threading.Tasks;
using carwash.domain.entities;

namespace carwash.infrastructure.Services
{
    public interface IAuditService
    {
        Task LogActionAsync(string userId, string userEmail, string action, string targetRecord, string result, string? details = null, string? ipAddress = null);
        Task<List<SuperAdminAuditLog>> GetAuditLogsAsync(int count = 50);
    }
}
