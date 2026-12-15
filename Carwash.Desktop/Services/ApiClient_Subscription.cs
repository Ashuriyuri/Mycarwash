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
        // 1. GET Overview
        public async Task<SubscriptionOverviewDto?> GetSubscriptionOverviewAsync()
        {
            try
            {
                var res = await _http.GetAsync("/api/superadmin/subscriptions/overview");
                if (!res.IsSuccessStatusCode) return null;
                return await res.Content.ReadFromJsonAsync<SubscriptionOverviewDto>(JsonOptions);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"GetSubscriptionOverviewAsync error: {ex.Message}");
                return null;
            }
        }

        // 2. Plans Management
        public async Task<List<SubscriptionPlanDto>> GetSubscriptionPlansAsync()
        {
            try
            {
                var res = await _http.GetAsync("/api/superadmin/subscriptions/plans");
                if (!res.IsSuccessStatusCode) return new();
                var list = await res.Content.ReadFromJsonAsync<List<SubscriptionPlanDto>>(JsonOptions);
                return list ?? new();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"GetSubscriptionPlansAsync error: {ex.Message}");
                return new();
            }
        }

        public async Task<(bool Success, string Message)> CreateSubscriptionPlanAsync(object dto)
        {
            try
            {
                var res = await _http.PostAsJsonAsync("/api/superadmin/subscriptions/plans", dto, JsonOptions);
                var content = await res.Content.ReadAsStringAsync();
                return (res.IsSuccessStatusCode, content);
            }
            catch (Exception ex)
            {
                return (false, ex.Message);
            }
        }

        public async Task<(bool Success, string Message)> UpdateSubscriptionPlanAsync(int id, object dto)
        {
            try
            {
                var res = await _http.PutAsJsonAsync($"/api/superadmin/subscriptions/plans/{id}", dto, JsonOptions);
                var content = await res.Content.ReadAsStringAsync();
                return (res.IsSuccessStatusCode, content);
            }
            catch (Exception ex)
            {
                return (false, ex.Message);
            }
        }

        public async Task<(bool Success, string Message)> ToggleSubscriptionPlanStatusAsync(int id, bool isActive)
        {
            try
            {
                var res = await _http.PutAsJsonAsync($"/api/superadmin/subscriptions/plans/{id}/status", isActive, JsonOptions);
                var content = await res.Content.ReadAsStringAsync();
                return (res.IsSuccessStatusCode, content);
            }
            catch (Exception ex)
            {
                return (false, ex.Message);
            }
        }

        // 3. Tenant Subscriptions
        public async Task<List<TenantSubscriptionDto>> GetTenantSubscriptionsAsync(
            string? search = null,
            int? planId = null,
            string? status = null,
            bool? expiringSoon = null,
            bool? expired = null)
        {
            try
            {
                var url = $"/api/superadmin/subscriptions?search={search}&planId={planId}&status={status}&expiringSoon={expiringSoon}&expired={expired}";
                var res = await _http.GetAsync(url);
                if (!res.IsSuccessStatusCode) return new();
                var list = await res.Content.ReadFromJsonAsync<List<TenantSubscriptionDto>>(JsonOptions);
                return list ?? new();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"GetTenantSubscriptionsAsync error: {ex.Message}");
                return new();
            }
        }

        public async Task<TenantSubscriptionDto?> GetTenantSubscriptionByIdAsync(int id)
        {
            try
            {
                var res = await _http.GetAsync($"/api/superadmin/subscriptions/{id}");
                if (!res.IsSuccessStatusCode) return null;
                return await res.Content.ReadFromJsonAsync<TenantSubscriptionDto>(JsonOptions);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"GetTenantSubscriptionByIdAsync error: {ex.Message}");
                return null;
            }
        }

        public async Task<(bool Success, string Message)> CreateTenantSubscriptionAsync(object dto)
        {
            try
            {
                var res = await _http.PostAsJsonAsync("/api/superadmin/subscriptions", dto, JsonOptions);
                var content = await res.Content.ReadAsStringAsync();
                return (res.IsSuccessStatusCode, content);
            }
            catch (Exception ex)
            {
                return (false, ex.Message);
            }
        }

        public async Task<(bool Success, string Message)> UpdateTenantSubscriptionAsync(int id, object dto)
        {
            try
            {
                var res = await _http.PutAsJsonAsync($"/api/superadmin/subscriptions/{id}", dto, JsonOptions);
                var content = await res.Content.ReadAsStringAsync();
                return (res.IsSuccessStatusCode, content);
            }
            catch (Exception ex)
            {
                return (false, ex.Message);
            }
        }

        public async Task<(bool Success, string Message)> DeactivateSubscriptionAsync(int id)
        {
            try
            {
                var res = await _http.PutAsync($"/api/superadmin/subscriptions/{id}/deactivate", null);
                var content = await res.Content.ReadAsStringAsync();
                return (res.IsSuccessStatusCode, content);
            }
            catch (Exception ex)
            {
                return (false, ex.Message);
            }
        }

        public async Task<(bool Success, string Message)> ReactivateSubscriptionAsync(int id)
        {
            try
            {
                var res = await _http.PutAsync($"/api/superadmin/subscriptions/{id}/reactivate", null);
                var content = await res.Content.ReadAsStringAsync();
                return (res.IsSuccessStatusCode, content);
            }
            catch (Exception ex)
            {
                return (false, ex.Message);
            }
        }

        // 4. Payments
        public async Task<List<SubscriptionPaymentDto>> GetSubscriptionPaymentsAsync(
            string? search = null,
            string? status = null,
            int? subId = null,
            int? companyId = null)
        {
            try
            {
                var url = $"/api/superadmin/subscriptions/payments?search={search}&status={status}&subscriptionId={subId}&companyId={companyId}";
                var res = await _http.GetAsync(url);
                if (!res.IsSuccessStatusCode) return new();
                var list = await res.Content.ReadFromJsonAsync<List<SubscriptionPaymentDto>>(JsonOptions);
                return list ?? new();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"GetSubscriptionPaymentsAsync error: {ex.Message}");
                return new();
            }
        }

        public async Task<(bool Success, string Message)> RecordSubscriptionPaymentAsync(int subId, object dto)
        {
            try
            {
                var res = await _http.PostAsJsonAsync($"/api/superadmin/subscriptions/{subId}/payments", dto, JsonOptions);
                var content = await res.Content.ReadAsStringAsync();
                return (res.IsSuccessStatusCode, content);
            }
            catch (Exception ex)
            {
                return (false, ex.Message);
            }
        }

        // 5. Subscription History
        public async Task<List<SubscriptionAuditHistoryDto>> GetSubscriptionHistoryAsync()
        {
            try
            {
                var res = await _http.GetAsync("/api/superadmin/subscriptions/history");
                if (!res.IsSuccessStatusCode) return new();
                var list = await res.Content.ReadFromJsonAsync<List<SubscriptionAuditHistoryDto>>(JsonOptions);
                return list ?? new();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"GetSubscriptionHistoryAsync error: {ex.Message}");
                return new();
            }
        }
    }
}
