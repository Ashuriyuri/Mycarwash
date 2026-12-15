using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using carwash.infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace carwash.infrastructure.Services
{
    public class TenantDbContextFactory : ITenantDbContextFactory
    {
        private readonly ITenantDatabaseResolver _resolver;

        public TenantDbContextFactory(ITenantDatabaseResolver resolver)
        {
            _resolver = resolver;
        }

        public async Task<TenantCrmDbContext> CreateDbContextAsync(int companyId)
        {
            var dbInfo = await _resolver.ResolveAsync(companyId);
            if (dbInfo == null)
            {
                throw new KeyNotFoundException($"Tenant database connection could not be resolved for tenant ID {companyId}.");
            }

            return CreateDbContext(dbInfo.ConnectionString);
        }

        public async Task<TenantCrmDbContext> CreateDbContextAsync(string companyCode)
        {
            var dbInfo = await _resolver.ResolveByCodeAsync(companyCode);
            if (dbInfo == null)
            {
                throw new KeyNotFoundException($"Tenant database connection could not be resolved for tenant code '{companyCode}'.");
            }

            return CreateDbContext(dbInfo.ConnectionString);
        }

        public TenantCrmDbContext CreateDbContext(string connectionString)
        {
            if (string.IsNullOrWhiteSpace(connectionString))
            {
                throw new ArgumentException("Connection string cannot be null or empty.", nameof(connectionString));
            }

            var optionsBuilder = new DbContextOptionsBuilder<TenantCrmDbContext>();
            optionsBuilder.UseSqlServer(
                connectionString,
                sql => sql.EnableRetryOnFailure(maxRetryCount: 5, maxRetryDelay: TimeSpan.FromSeconds(5), errorNumbersToAdd: null).CommandTimeout(45));

            return new TenantCrmDbContext(optionsBuilder.Options);
        }
    }
}
