using System.Threading.Tasks;
using carwash.infrastructure.Data;

namespace carwash.infrastructure.Services
{
    public interface ITenantDatabaseResolver
    {
        Task<TenantDatabaseInfo?> ResolveAsync(int companyId);
        Task<TenantDatabaseInfo?> ResolveByCodeAsync(string companyCode);
    }
}
