using System.Threading.Tasks;
using carwash.infrastructure.Data;

namespace carwash.infrastructure.Services
{
    public interface ITenantDbContextFactory
    {
        Task<TenantCrmDbContext> CreateDbContextAsync(int companyId);
        Task<TenantCrmDbContext> CreateDbContextAsync(string companyCode);
        TenantCrmDbContext CreateDbContext(string connectionString);
    }
}
