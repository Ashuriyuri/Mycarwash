using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using carwash.domain.entities;
using carwash.infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace carwash.infrastructure.Services
{
    public class AuditService : IAuditService
    {
        private readonly MasterCrmDbContext _context;

        public AuditService(MasterCrmDbContext context)
        {
            _context = context;
        }

        public async Task LogActionAsync(
            string userId,
            string userEmail,
            string action,
            string targetRecord,
            string result,
            string? details = null,
            string? ipAddress = null)
        {
            var audit = new SuperAdminAuditLog
            {
                UserId = string.IsNullOrWhiteSpace(userId) ? "Anonymous" : userId,
                UserEmail = string.IsNullOrWhiteSpace(userEmail) ? "Unknown" : userEmail,
                Action = action,
                TargetRecord = targetRecord,
                Result = result,
                Details = details,
                IpAddress = ipAddress,
                TimestampUtc = DateTime.UtcNow
            };

            _context.SuperAdminAuditLogs.Add(audit);
            await _context.SaveChangesAsync();
        }

        public async Task<List<SuperAdminAuditLog>> GetAuditLogsAsync(int count = 50)
        {
            return await _context.SuperAdminAuditLogs
                .OrderByDescending(x => x.TimestampUtc)
                .Take(count)
                .ToListAsync();
        }
    }
}
