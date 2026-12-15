using System;
using System.Threading.Tasks;
using carwash.infrastructure.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace carwash.infrastructure.Services
{
    public class TenantDatabaseResolver : ITenantDatabaseResolver
    {
        private readonly MasterCrmDbContext _masterContext;
        private readonly IConfiguration _configuration;

        public TenantDatabaseResolver(MasterCrmDbContext masterContext, IConfiguration configuration)
        {
            _masterContext = masterContext;
            _configuration = configuration;
        }

        public async Task<TenantDatabaseInfo?> ResolveAsync(int companyId)
        {
            var company = await _masterContext.Companies
                .AsNoTracking()
                .FirstOrDefaultAsync(c => c.CompanyId == companyId);

            if (company == null) return null;

            var dbRecord = await _masterContext.CompanyDatabases
                .AsNoTracking()
                .FirstOrDefaultAsync(d => d.CompanyId == companyId && d.IsActive);

            return BuildTenantDatabaseInfo(company.CompanyId, company.CompanyCode, company.CompanyName, dbRecord?.ServerName, dbRecord?.DatabaseName);
        }

        public async Task<TenantDatabaseInfo?> ResolveByCodeAsync(string companyCode)
        {
            if (string.IsNullOrWhiteSpace(companyCode)) return null;

            var company = await _masterContext.Companies
                .AsNoTracking()
                .FirstOrDefaultAsync(c => c.CompanyCode == companyCode);

            if (company == null) return null;

            var dbRecord = await _masterContext.CompanyDatabases
                .AsNoTracking()
                .FirstOrDefaultAsync(d => d.CompanyId == company.CompanyId && d.IsActive);

            return BuildTenantDatabaseInfo(company.CompanyId, company.CompanyCode, company.CompanyName, dbRecord?.ServerName, dbRecord?.DatabaseName);
        }

        private TenantDatabaseInfo BuildTenantDatabaseInfo(int companyId, string companyCode, string companyName, string? serverName, string? databaseName)
        {
            var targetDb = !string.IsNullOrWhiteSpace(databaseName)
                ? databaseName
                : $"CarwashCRM_Tenant_{companyCode.ToLower()}";

            // Check if there is an explicit connection string configured in User Secrets / Configuration
            var explicitConnStr = _configuration.GetConnectionString($"Tenant_{companyCode}")
                ?? _configuration.GetConnectionString($"Tenant_{targetDb}")
                ?? (companyCode.Equals("MICRO01", StringComparison.OrdinalIgnoreCase) || companyCode.Equals("TENANT-001", StringComparison.OrdinalIgnoreCase) || targetDb.Equals("db81477", StringComparison.OrdinalIgnoreCase)
                    ? _configuration.GetConnectionString("Tenant1Connection")
                    : (companyCode.Equals("TENANT-002", StringComparison.OrdinalIgnoreCase) || targetDb.Equals("db82087", StringComparison.OrdinalIgnoreCase)
                        ? _configuration.GetConnectionString("Tenant2Connection")
                        : (companyCode.Equals("TENANT-003", StringComparison.OrdinalIgnoreCase) || targetDb.Equals("db86994", StringComparison.OrdinalIgnoreCase)
                            ? _configuration.GetConnectionString("Tenant3Connection")
                            : null)));

            if (!string.IsNullOrWhiteSpace(explicitConnStr))
            {
                var connBuilder = new SqlConnectionStringBuilder(explicitConnStr);
                return new TenantDatabaseInfo
                {
                    CompanyId = companyId,
                    CompanyCode = companyCode,
                    CompanyName = companyName,
                    ServerName = connBuilder.DataSource,
                    DatabaseName = connBuilder.InitialCatalog,
                    ConnectionString = explicitConnStr
                };
            }

            var masterConnStr = _configuration.GetConnectionString("MasterCrm") ?? string.Empty;
            var builder = new SqlConnectionStringBuilder(masterConnStr);

            if (!string.IsNullOrWhiteSpace(serverName))
            {
                builder.DataSource = serverName;
            }

            builder.InitialCatalog = targetDb;

            // On MonsterASP, each database has its own user matching the database name (e.g. db81477)
            if (!string.IsNullOrWhiteSpace(databaseName) && databaseName.StartsWith("db", StringComparison.OrdinalIgnoreCase))
            {
                builder.UserID = databaseName;
            }

            return new TenantDatabaseInfo
            {
                CompanyId = companyId,
                CompanyCode = companyCode,
                CompanyName = companyName,
                ServerName = builder.DataSource,
                DatabaseName = targetDb,
                ConnectionString = builder.ConnectionString
            };
        }
    }
}
