using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading.Tasks;
using Carwash.Desktop.Models;

namespace Carwash.Desktop.Services
{
    public partial class ApiClient
    {
        // GET /api/superadmin/tenants – returns typed list of tenants (DTO)
        public async Task<List<TenantDto>> GetTenantListAsync()
        {
            try
            {
                var response = await _http.GetAsync("/api/superadmin/tenants");
                if (!response.IsSuccessStatusCode) return new();
                var list = await response.Content.ReadFromJsonAsync<List<TenantDto>>(JsonOptions);
                return list ?? new();
            }
            catch
            {
                return new();
            }
        }

        // GET /api/superadmin/tenants/{id}
        public async Task<TenantDto?> GetTenantByIdAsync(int id)
        {
            try
            {
                var response = await _http.GetAsync($"/api/superadmin/tenants/{id}");
                if (!response.IsSuccessStatusCode) return null;
                return await response.Content.ReadFromJsonAsync<TenantDto>(JsonOptions);
            }
            catch
            {
                return null;
            }
        }

        // POST /api/superadmin/tenants – register new tenant
        public async Task<(bool Success, string Message)> CreateTenantAsync(object dto)
        {
            try
            {
                var res = await _http.PostAsJsonAsync("/api/superadmin/tenants", dto, JsonOptions);
                var content = await res.Content.ReadAsStringAsync();
                return (res.IsSuccessStatusCode, content);
            }
            catch (Exception ex)
            {
                return (false, ex.Message);
            }
        }

        // PUT /api/superadmin/tenants/{id} – update tenant
        public async Task<(bool Success, string Message)> UpdateTenantAsync(int id, object dto)
        {
            try
            {
                var res = await _http.PutAsJsonAsync($"/api/superadmin/tenants/{id}", dto, JsonOptions);
                var content = await res.Content.ReadAsStringAsync();
                return (res.IsSuccessStatusCode, content);
            }
            catch (Exception ex)
            {
                return (false, ex.Message);
            }
        }

        // PUT /api/superadmin/tenants/{id}/archive – archive tenant (preserves data)
        public async Task<(bool Success, string Message)> ArchiveTenantAsync(int id)
        {
            try
            {
                var res = await _http.PutAsync($"/api/superadmin/tenants/{id}/archive", null);
                var content = await res.Content.ReadAsStringAsync();
                return (res.IsSuccessStatusCode, content);
            }
            catch (Exception ex)
            {
                return (false, ex.Message);
            }
        }

        // PUT /api/superadmin/tenants/{id}/subscription/toggle – dynamic subscription action
        public async Task<(bool Success, string Message)> ToggleTenantSubscriptionAsync(int id, string targetStatus)
        {
            try
            {
                var payload = new { status = targetStatus };
                var res = await _http.PutAsJsonAsync($"/api/superadmin/tenants/{id}/subscription/toggle", payload, JsonOptions);
                var content = await res.Content.ReadAsStringAsync();
                return (res.IsSuccessStatusCode, content);
            }
            catch (Exception ex)
            {
                return (false, ex.Message);
            }
        }

        // GET /api/superadmin/tenants/{id}/activity – audit log for tenant
        public async Task<List<TenantAuditLogDto>> GetTenantAuditLogsAsync(int id)
        {
            try
            {
                var response = await _http.GetAsync($"/api/superadmin/tenants/{id}/activity");
                if (!response.IsSuccessStatusCode) return new();
                var list = await response.Content.ReadFromJsonAsync<List<TenantAuditLogDto>>(JsonOptions);
                return list ?? new();
            }
            catch
            {
                return new();
            }
        }

        // POST /api/superadmin/tenants/email – send tenant email via platform
        public async Task<(bool Success, string Message)> SendTenantEmailAsync(object payload)
        {
            try
            {
                var res = await _http.PostAsJsonAsync("/api/superadmin/tenants/email", payload, JsonOptions);
                var content = await res.Content.ReadAsStringAsync();
                return (res.IsSuccessStatusCode, content);
            }
            catch (Exception ex)
            {
                return (false, ex.Message);
            }
        }

        // GET /api/superadmin/emails/history
        public async Task<List<EmailLogDto>> GetEmailLogsAsync()
        {
            try
            {
                var response = await _http.GetAsync("/api/superadmin/emails/history");
                if (!response.IsSuccessStatusCode) return new();
                var list = await response.Content.ReadFromJsonAsync<List<EmailLogDto>>(JsonOptions);
                return list ?? new();
            }
            catch
            {
                return new();
            }
        }

        // PUT /api/superadmin/emails/{id}/read
        public async Task<(bool Success, string Message)> MarkSuperAdminEmailReadAsync(int emailId, bool isRead = true)
        {
            try
            {
                var res = await _http.PutAsJsonAsync($"/api/superadmin/emails/{emailId}/read", new { isRead }, JsonOptions);
                var content = await res.Content.ReadAsStringAsync();
                return (res.IsSuccessStatusCode, content);
            }
            catch (Exception ex)
            {
                return (false, ex.Message);
            }
        }

        // POST /api/superadmin/emails/send
        public async Task<(bool Success, string Message)> SendSuperAdminMailboxEmailAsync(object payload)
        {
            try
            {
                var res = await _http.PostAsJsonAsync("/api/superadmin/emails/send", payload, JsonOptions);
                var content = await res.Content.ReadAsStringAsync();
                return (res.IsSuccessStatusCode, content);
            }
            catch (Exception ex)
            {
                return (false, ex.Message);
            }
        }
    }
}
