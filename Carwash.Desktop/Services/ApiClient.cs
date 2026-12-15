using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Carwash.Desktop.Services
{
    public partial class ApiClient
    {
        private HttpClient _http = null!;
        private static Process? _spawnedApiProcess;
        private static bool _exitHandlerRegistered;
        private static readonly SemaphoreSlim _startupLock = new(1, 1);
        private static IntPtr _jobHandle;
        private bool _apiVerifiedOnline;
        private void InitializeHttpClient()
        {
            var existingToken = _token;
            var handler = new HttpClientHandler
            {
                ServerCertificateCustomValidationCallback = (sender, cert, chain, sslPolicyErrors) => true,
                AllowAutoRedirect = true
            };
            try { _http?.Dispose(); } catch { }
            _http = new HttpClient(handler)
            {
                BaseAddress = new Uri(BaseUrl),
                Timeout = TimeSpan.FromSeconds(45)
            };
            if (!string.IsNullOrEmpty(existingToken))
            {
                _http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", existingToken);
            }
        }
        private string? _token;

        public static string BaseUrl { get; set; } = "http://localhost:5028";
        public string? CurrentUserEmail { get; private set; }
        public string? CurrentUserRole { get; private set; }
        public int? CurrentUserCompanyId { get; private set; }
        public string? CurrentUserCompanyCode { get; private set; }
        public string? CurrentUserCompanyName { get; private set; }
        public string? CurrentUserPlanCode { get; private set; }
        public string? CurrentUserPlanName { get; private set; }
        public string? CurrentUserDatabaseName { get; private set; }
        public string? CurrentUserBranchName { get; private set; }
        private readonly HashSet<string> _enabledModules = new(StringComparer.OrdinalIgnoreCase);
        public IReadOnlyCollection<string> EnabledModules => _enabledModules;
        public bool IsGoldPlan =>
            string.Equals(CurrentUserPlanCode, "GOLD", StringComparison.OrdinalIgnoreCase);
        public bool IsPlatinumPlan =>
            string.Equals(CurrentUserPlanCode, "PLATINUM", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(CurrentUserPlanCode, "PREMIUM", StringComparison.OrdinalIgnoreCase) ||
            IsGoldPlan;
        public bool IsPremiumPlan => IsPlatinumPlan;
        public bool HasModule(string moduleKey)
        {
            if (_enabledModules.Count > 0) return _enabledModules.Contains(moduleKey);
            if (IsPlatinumPlan) return true;
            return moduleKey is "Dashboard" or "Bookings" or "ServicePackages" or "CustomerRecords" or "CustomerFeedback" or "TeamStaff";
        }
        public bool IsAuthenticated => !string.IsNullOrEmpty(_token);

        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            PropertyNameCaseInsensitive = true
        };

        public ApiClient()
        {
            InitializeHttpClient();
        }

        public void SetToken(string token, string email, string role, int? companyId = null, string? companyCode = null, string? companyName = null, string? planCode = null, string? planName = null, string? databaseName = null, IEnumerable<string>? enabledModules = null, string? branchName = null)
        {
            _token = token;
            CurrentUserEmail = email;
            CurrentUserRole = role;
            CurrentUserCompanyId = companyId;
            CurrentUserCompanyCode = companyCode;
            CurrentUserCompanyName = companyName;
            CurrentUserPlanCode = planCode;
            CurrentUserPlanName = planName;
            CurrentUserDatabaseName = databaseName;
            CurrentUserBranchName = branchName;
            _enabledModules.Clear();
            if (enabledModules != null)
            {
                foreach (var m in enabledModules)
                {
                    if (!string.IsNullOrWhiteSpace(m)) _enabledModules.Add(m);
                }
            }
            _http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        public void ClearToken()
        {
            _token = null;
            CurrentUserEmail = null;
            CurrentUserRole = null;
            CurrentUserCompanyId = null;
            CurrentUserCompanyCode = null;
            CurrentUserCompanyName = null;
            CurrentUserPlanCode = null;
            CurrentUserPlanName = null;
            CurrentUserDatabaseName = null;
            CurrentUserBranchName = null;
            _enabledModules.Clear();
            _http.DefaultRequestHeaders.Authorization = null;
        }

        public void ShutdownSpawnedApi()
        {
            try
            {
                if (_spawnedApiProcess is { HasExited: false })
                {
                    _spawnedApiProcess.Kill(entireProcessTree: true);
                }
            }
            catch { }
        }

        private static void AttachProcessToKillOnExitJob(Process? process)
        {
            if (process == null || process.HasExited) return;

            try
            {
                if (_jobHandle == IntPtr.Zero)
                {
                    _jobHandle = CreateJobObjectW(IntPtr.Zero, null);
                    if (_jobHandle != IntPtr.Zero)
                    {
                        var info = new JOBOBJECT_EXTENDED_LIMIT_INFORMATION
                        {
                            BasicLimitInformation = new JOBOBJECT_BASIC_LIMIT_INFORMATION
                            {
                                LimitFlags = JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE
                            }
                        };
                        int length = Marshal.SizeOf<JOBOBJECT_EXTENDED_LIMIT_INFORMATION>();
                        IntPtr infoPtr = Marshal.AllocHGlobal(length);
                        try
                        {
                            Marshal.StructureToPtr(info, infoPtr, false);
                            SetInformationJobObject(_jobHandle, JobObjectExtendedLimitInformation, infoPtr, (uint)length);
                        }
                        finally
                        {
                            Marshal.FreeHGlobal(infoPtr);
                        }
                    }
                }

                if (_jobHandle != IntPtr.Zero)
                {
                    AssignProcessToJobObject(_jobHandle, process.Handle);
                }
            }
            catch { }
        }

        private static string PrepareShadowApiExecutable(string sourceExePath)
        {
            try
            {
                string? sourceDir = Path.GetDirectoryName(sourceExePath);
                if (string.IsNullOrEmpty(sourceDir) || !Directory.Exists(sourceDir))
                {
                    return sourceExePath;
                }

                string shadowDir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "Mycarwash",
                    "ApiRuntime");

                Directory.CreateDirectory(shadowDir);

                foreach (var dirPath in Directory.EnumerateDirectories(sourceDir, "*", SearchOption.AllDirectories))
                {
                    var relDir = Path.GetRelativePath(sourceDir, dirPath);
                    Directory.CreateDirectory(Path.Combine(shadowDir, relDir));
                }

                foreach (var srcFile in Directory.EnumerateFiles(sourceDir, "*", SearchOption.AllDirectories))
                {
                    var relPath = Path.GetRelativePath(sourceDir, srcFile);
                    var dstFile = Path.Combine(shadowDir, relPath);
                    var srcInfo = new FileInfo(srcFile);

                    bool needsCopy = !File.Exists(dstFile);
                    if (!needsCopy)
                    {
                        var dstInfo = new FileInfo(dstFile);
                        needsCopy = dstInfo.Length != srcInfo.Length || dstInfo.LastWriteTimeUtc != srcInfo.LastWriteTimeUtc;
                    }

                    if (needsCopy)
                    {
                        File.Copy(srcFile, dstFile, overwrite: true);
                        File.SetLastWriteTimeUtc(dstFile, srcInfo.LastWriteTimeUtc);
                    }
                }

                string shadowExe = Path.Combine(shadowDir, Path.GetFileName(sourceExePath));
                return File.Exists(shadowExe) ? shadowExe : sourceExePath;
            }
            catch
            {
                return sourceExePath;
            }
        }

        private async Task<string?> ProbeEndpointsAsync()
        {
            var candidates = new[] { "http://localhost:5028", "http://localhost:5000", "https://localhost:7194", BaseUrl }
                .Where(u => !string.IsNullOrWhiteSpace(u))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();

            var tasks = candidates.Select(async url => (url, ok: await ProbeUrlAsync(url))).ToArray();
            var results = await Task.WhenAll(tasks);

            var hit = results.FirstOrDefault(r => r.ok);
            return hit.ok ? hit.url : null;
        }

        public async Task<bool> EnsureApiRunningAsync()
        {
            await _startupLock.WaitAsync();
            try
            {
                var onlineUrl = await ProbeEndpointsAsync();
                if (onlineUrl != null)
                {
                    BaseUrl = onlineUrl;
                    InitializeHttpClient();
                    _apiVerifiedOnline = true;
                    return true;
                }

                // If Visual Studio / external launcher is already starting carwash.api, wait briefly for it
                if (Process.GetProcessesByName("carwash.api").Length > 0)
                {
                    for (int i = 0; i < 15; i++)
                    {
                        await Task.Delay(300);
                        onlineUrl = await ProbeEndpointsAsync();
                        if (onlineUrl != null)
                        {
                            BaseUrl = onlineUrl;
                            InitializeHttpClient();
                            _apiVerifiedOnline = true;
                            return true;
                        }
                    }
                }

                // Locate built carwash.api.exe or carwash.api.csproj by walking upwards from BaseDirectory
                string? exePath = null;
                string? projectPath = null;
                string? apiContentRoot = null;
                var currentDir = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);

                while (currentDir != null)
                {
                    var candidateDebugExe = Path.Combine(currentDir.FullName, "carwash.asp", "bin", "Debug", "net10.0", "carwash.api.exe");
                    var candidateReleaseExe = Path.Combine(currentDir.FullName, "carwash.asp", "bin", "Release", "net10.0", "carwash.api.exe");
                    var candidateCsproj = Path.Combine(currentDir.FullName, "carwash.asp", "carwash.api.csproj");

                    if (File.Exists(candidateCsproj))
                    {
                        projectPath ??= candidateCsproj;
                        apiContentRoot ??= Path.GetDirectoryName(candidateCsproj);
                    }

                    if (exePath == null)
                    {
                        if (File.Exists(candidateDebugExe))
                        {
                            exePath = candidateDebugExe;
                        }
                        else if (File.Exists(candidateReleaseExe))
                        {
                            exePath = candidateReleaseExe;
                        }
                    }

                    if (exePath != null && apiContentRoot != null)
                    {
                        break;
                    }

                    currentDir = currentDir.Parent;
                }

                if (!_exitHandlerRegistered)
                {
                    _exitHandlerRegistered = true;
                    AppDomain.CurrentDomain.ProcessExit += (_, _) => ShutdownSpawnedApi();
                }

                if (exePath != null)
                {
                    var launchExe = PrepareShadowApiExecutable(exePath);
                    var psi = new ProcessStartInfo
                    {
                        FileName = launchExe,
                        Arguments = apiContentRoot != null
                            ? $"--urls \"http://localhost:5028\" --contentRoot \"{apiContentRoot}\""
                            : "--urls \"http://localhost:5028\"",
                        WorkingDirectory = apiContentRoot ?? Path.GetDirectoryName(launchExe)!,
                        UseShellExecute = false,
                        CreateNoWindow = true
                    };
                    psi.Environment["ASPNETCORE_ENVIRONMENT"] = "Development";
                    _spawnedApiProcess = Process.Start(psi);
                    AttachProcessToKillOnExitJob(_spawnedApiProcess);
                }
                else if (projectPath != null)
                {
                    var psi = new ProcessStartInfo
                    {
                        FileName = "dotnet",
                        Arguments = $"run --project \"{projectPath}\" --launch-profile http",
                        WorkingDirectory = apiContentRoot ?? Path.GetDirectoryName(projectPath)!,
                        UseShellExecute = false,
                        CreateNoWindow = true
                    };
                    _spawnedApiProcess = Process.Start(psi);
                    AttachProcessToKillOnExitJob(_spawnedApiProcess);
                }

                // Poll endpoints in parallel until online (up to 20 seconds)
                for (int i = 0; i < 80; i++)
                {
                    await Task.Delay(250);
                    onlineUrl = await ProbeEndpointsAsync();
                    if (onlineUrl != null)
                    {
                        BaseUrl = onlineUrl;
                        InitializeHttpClient();
                        _apiVerifiedOnline = true;
                        return true;
                    }
                }
            }
            catch { }
            finally
            {
                _startupLock.Release();
            }

            return false;
        }

        private const int JobObjectExtendedLimitInformation = 9;
        private const uint JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE = 0x00002000;

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr CreateJobObjectW(IntPtr lpJobAttributes, string? lpName);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetInformationJobObject(IntPtr hJob, int JobObjectInfoClass, IntPtr lpJobObjectInfo, uint cbJobObjectInfoLength);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool AssignProcessToJobObject(IntPtr hJob, IntPtr hProcess);

        [StructLayout(LayoutKind.Sequential)]
        private struct JOBOBJECT_BASIC_LIMIT_INFORMATION
        {
            public long PerProcessUserTimeLimit;
            public long PerJobUserTimeLimit;
            public uint LimitFlags;
            public UIntPtr MinimumWorkingSetSize;
            public UIntPtr MaximumWorkingSetSize;
            public uint ActiveProcessLimit;
            public UIntPtr Affinity;
            public uint PriorityClass;
            public uint SchedulingClass;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct IO_COUNTERS
        {
            public ulong ReadOperationCount;
            public ulong WriteOperationCount;
            public ulong OtherOperationCount;
            public ulong ReadTransferCount;
            public ulong WriteTransferCount;
            public ulong OtherTransferCount;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct JOBOBJECT_EXTENDED_LIMIT_INFORMATION
        {
            public JOBOBJECT_BASIC_LIMIT_INFORMATION BasicLimitInformation;
            public IO_COUNTERS IoInfo;
            public UIntPtr ProcessMemoryLimit;
            public UIntPtr JobMemoryLimit;
            public UIntPtr PeakProcessMemoryUsed;
            public UIntPtr PeakJobMemoryUsed;
        }

        private static async Task<bool> ProbeUrlAsync(string url)
        {
            try
            {
                using var handler = new HttpClientHandler
                {
                    ServerCertificateCustomValidationCallback = (s, c, ch, err) => true,
                    AllowAutoRedirect = true
                };
                using var client = new HttpClient(handler) { Timeout = TimeSpan.FromMilliseconds(750) };

                var res = await client.GetAsync($"{url}/api/health");
                return res.IsSuccessStatusCode;
            }
            catch
            {
                return false;
            }
        }

        // AUTH
        public async Task<(bool Success, string Message)> InitializeSuperAdminAsync(string email, string password)
        {
            try
            {
                var res = await _http.PostAsJsonAsync("/api/superadmin/auth/init", new
                {
                    email,
                    password,
                    confirmPassword = password
                });
                var body = await res.Content.ReadAsStringAsync();
                if (res.IsSuccessStatusCode) return (true, "Super Admin initialized successfully.");
                return (false, body);
            }
            catch (Exception ex)
            {
                return (false, ex.Message);
            }
        }

        public async Task<(bool Success, string Message, string Role, bool MustChangePassword)> LoginAsync(string email, string password)
        {
            try
            {
                if (!_apiVerifiedOnline)
                {
                    await EnsureApiRunningAsync();
                }

                HttpResponseMessage res;
                try
                {
                    res = await _http.PostAsJsonAsync("/api/superadmin/auth/login", new { email, password });
                }
                catch (HttpRequestException)
                {
                    _apiVerifiedOnline = false;
                    if (!await EnsureApiRunningAsync())
                    {
                        throw;
                    }
                    res = await _http.PostAsJsonAsync("/api/superadmin/auth/login", new { email, password });
                }

                if (res.StatusCode == System.Net.HttpStatusCode.Unauthorized)
                {
                    var errText = await res.Content.ReadAsStringAsync();
                    if (errText.Contains("locked out", StringComparison.OrdinalIgnoreCase))
                    {
                        return (false, "Account is temporarily locked. Please try again later.", "", false);
                    }
                    return (false, "Invalid email or password.", "", false);
                }
                if (res.StatusCode == System.Net.HttpStatusCode.Forbidden)
                {
                    return (false, "Account is disabled or unauthorized. Please contact administrator.", "", false);
                }
                if (!res.IsSuccessStatusCode)
                {
                    return (false, "Invalid email or password.", "", false);
                }

                var doc = await res.Content.ReadFromJsonAsync<JsonElement>(JsonOptions);
                var token = doc.GetProperty("token").GetString() ?? "";
                var role = doc.GetProperty("role").GetString() ?? "SuperAdmin";
                var mustChange = doc.TryGetProperty("mustChangePassword", out var mcp) && mcp.GetBoolean();
                
                int? companyId = doc.TryGetProperty("companyId", out var cidProp) && cidProp.ValueKind == JsonValueKind.Number ? cidProp.GetInt32() : null;
                string? companyCode = doc.TryGetProperty("companyCode", out var ccProp) && ccProp.ValueKind == JsonValueKind.String ? ccProp.GetString() : null;
                string? companyName = doc.TryGetProperty("companyName", out var cnProp) && cnProp.ValueKind == JsonValueKind.String ? cnProp.GetString() : null;
                string? planCode = doc.TryGetProperty("planCode", out var pcProp) && pcProp.ValueKind == JsonValueKind.String ? pcProp.GetString() : null;
                string? planName = doc.TryGetProperty("planName", out var pnProp) && pnProp.ValueKind == JsonValueKind.String ? pnProp.GetString() : null;
                string? databaseName = doc.TryGetProperty("databaseName", out var dbProp) && dbProp.ValueKind == JsonValueKind.String ? dbProp.GetString() : null;
                string? branchName = doc.TryGetProperty("branchName", out var brProp) && brProp.ValueKind == JsonValueKind.String ? brProp.GetString() : null;
                var modulesList = new List<string>();
                if (doc.TryGetProperty("enabledModules", out var modsProp) && modsProp.ValueKind == JsonValueKind.Array)
                {
                    foreach (var m in modsProp.EnumerateArray())
                    {
                        var val = m.GetString();
                        if (!string.IsNullOrWhiteSpace(val)) modulesList.Add(val);
                    }
                }

                SetToken(token, email, role, companyId, companyCode, companyName, planCode, planName, databaseName, modulesList, branchName);
                return (true, "Login successful.", role, mustChange);
            }
            catch (HttpRequestException)
            {
                return (false, $"Server is currently unavailable. Please verify API is running at {BaseUrl}.", "", false);
            }
            catch (Exception ex)
            {
                return (false, $"Connection error: {ex.Message}", "", false);
            }
        }

        public async Task LogoutAsync()
        {
            try
            {
                await _http.PostAsync("/api/superadmin/auth/logout", null);
            }
            finally
            {
                ClearToken();
            }
        }

        // DASHBOARD
        public async Task<JsonElement?> GetDashboardAsync()
        {
            try
            {
                return await _http.GetFromJsonAsync<JsonElement>("/api/superadmin/dashboard", JsonOptions);
            }
            catch { return null; }
        }

        // TENANTS
        public async Task<JsonElement?> GetTenantsAsync(string? search = null, string? type = null, bool? isActive = null)
        {
            try
            {
                var url = $"/api/superadmin/tenants?search={search}&type={type}&isActive={isActive}";
                return await _http.GetFromJsonAsync<JsonElement>(url, JsonOptions);
            }
            catch { return null; }
        }


        public async Task<(bool Success, string Message)> SetTenantStatusAsync(int id, bool isActive)
        {
            try
            {
                var res = await _http.PutAsJsonAsync($"/api/superadmin/tenants/{id}/status", isActive);
                return (res.IsSuccessStatusCode, await res.Content.ReadAsStringAsync());
            }
            catch (Exception ex) { return (false, ex.Message); }
        }

        // SUBSCRIPTIONS & PAYMENTS handled in ApiClient_Subscription.cs
        // PAYMENTS
        public async Task<JsonElement?> GetPaymentsAsync(string? status = null)
        {
            try
            {
                return await _http.GetFromJsonAsync<JsonElement>($"/api/superadmin/payments?status={status}", JsonOptions);
            }
            catch { return null; }
        }

        public async Task<(bool Success, string Message)> RecordPaymentAsync(int subId, decimal amount, string method, string? reference, string? notes)
        {
            try
            {
                var res = await _http.PostAsJsonAsync("/api/superadmin/payments/record", new
                {
                    tenantSubscriptionId = subId,
                    amount,
                    paymentMethod = method,
                    paymentReference = reference,
                    notes
                });
                return (res.IsSuccessStatusCode, await res.Content.ReadAsStringAsync());
            }
            catch (Exception ex) { return (false, ex.Message); }
        }

        // EMAILS
        public async Task<JsonElement?> GetEmailHistoryAsync()
        {
            try
            {
                return await _http.GetFromJsonAsync<JsonElement>("/api/superadmin/emails/history", JsonOptions);
            }
            catch { return null; }
        }

        public async Task<(bool Success, string Message)> SendReminderAsync(int companyId, string subject, string? message)
        {
            try
            {
                var res = await _http.PostAsJsonAsync("/api/superadmin/emails/send-reminder", new
                {
                    companyId,
                    subject,
                    customMessage = message
                });
                return (res.IsSuccessStatusCode, await res.Content.ReadAsStringAsync());
            }
            catch (Exception ex) { return (false, ex.Message); }
        }

        public async Task<(bool Success, string Message)> SendEmailAsync(int companyId, string recipientEmail, string subject, string? message)
        {
            try
            {
                var res = await _http.PostAsJsonAsync("/api/superadmin/emails/send-reminder", new
                {
                    companyId,
                    recipientEmail,
                    subject,
                    customMessage = message
                });
                return (res.IsSuccessStatusCode, await res.Content.ReadAsStringAsync());
            }
            catch (Exception ex) { return (false, ex.Message); }
        }

        public async Task<(bool Success, string Message)> TriggerBatchRemindersAsync()
        {
            try
            {
                var res = await _http.PostAsync("/api/superadmin/emails/trigger-reminders", null);
                return (res.IsSuccessStatusCode, await res.Content.ReadAsStringAsync());
            }
            catch (Exception ex) { return (false, ex.Message); }
        }

        // BACKUP & RESTORE
        public async Task<JsonElement?> GetBackupHistoryAsync()
        {
            try
            {
                return await _http.GetFromJsonAsync<JsonElement>("/api/superadmin/backup-restore/history", JsonOptions);
            }
            catch { return null; }
        }

        public async Task<(bool Success, string Message)> CreateBackupAsync(string targetDb = "MasterCrm", string type = "FullScript")
        {
            try
            {
                var res = await _http.PostAsync($"/api/superadmin/backup-restore/backup?targetDb={targetDb}&type={type}", null);
                return (res.IsSuccessStatusCode, await res.Content.ReadAsStringAsync());
            }
            catch (Exception ex) { return (false, ex.Message); }
        }

        public async Task<(bool Success, string Message)> RestoreBackupAsync(int id)
        {
            try
            {
                var res = await _http.PostAsync($"/api/superadmin/backup-restore/restore/{id}?confirmRestore=true", null);
                return (res.IsSuccessStatusCode, await res.Content.ReadAsStringAsync());
            }
            catch (Exception ex) { return (false, ex.Message); }
        }

        // TERMS
        public async Task<JsonElement?> GetTermsAsync()
        {
            try
            {
                return await _http.GetFromJsonAsync<JsonElement>("/api/superadmin/terms", JsonOptions);
            }
            catch { return null; }
        }

        public async Task<(bool Success, string Message)> CreateTermsAsync(string title, string content, string version)
        {
            try
            {
                var res = await _http.PostAsJsonAsync("/api/superadmin/terms", new
                {
                    title,
                    content,
                    version,
                    effectiveDate = DateTime.UtcNow
                });
                return (res.IsSuccessStatusCode, await res.Content.ReadAsStringAsync());
            }
            catch (Exception ex) { return (false, ex.Message); }
        }

        public async Task<(bool Success, string Message)> PublishTermsAsync(int id)
        {
            try
            {
                var res = await _http.PutAsync($"/api/superadmin/terms/{id}/publish", null);
                return (res.IsSuccessStatusCode, await res.Content.ReadAsStringAsync());
            }
            catch (Exception ex) { return (false, ex.Message); }
        }

        // AUDIT LOGS
        public async Task<JsonElement?> GetAuditLogsAsync(int count = 100)
        {
            try
            {
                return await _http.GetFromJsonAsync<JsonElement>($"/api/superadmin/audit-logs?count={count}", JsonOptions);
            }
            catch { return null; }
        }

        // PROFILE
        public async Task<JsonElement?> GetProfileAsync()
        {
            try
            {
                return await _http.GetFromJsonAsync<JsonElement>("/api/superadmin/profile", JsonOptions);
            }
            catch { return null; }
        }

        public async Task<(bool Success, string Message)> ChangePasswordAsync(string currentPassword, string newPassword)
        {
            try
            {
                var res = await _http.PostAsJsonAsync("/api/superadmin/profile/change-password", new
                {
                    currentPassword,
                    newPassword,
                    confirmNewPassword = newPassword
                });
                return (res.IsSuccessStatusCode, await res.Content.ReadAsStringAsync());
            }
            catch (Exception ex) { return (false, ex.Message); }
        }

        // SETTINGS
        public async Task<JsonElement?> GetSettingsAsync()
        {
            try
            {
                return await _http.GetFromJsonAsync<JsonElement>("/api/superadmin/settings", JsonOptions);
            }
            catch { return null; }
        }

        public async Task<(bool Success, string Message)> UpdateSettingAsync(string key, string value)
        {
            try
            {
                var res = await _http.PutAsJsonAsync("/api/superadmin/settings", new { key, value });
                return (res.IsSuccessStatusCode, await res.Content.ReadAsStringAsync());
            }
            catch (Exception ex) { return (false, ex.Message); }
        }

        // ==========================================
        // TENANT 1 OPERATIONS (DATABASE db81477)
        // ==========================================
        public async Task<JsonElement?> GetTenantDashboardAsync(int? branchId = null)
        {
            try
            {
                var q = branchId.HasValue && branchId.Value > 0 ? $"?branchId={branchId.Value}" : "";
                return await _http.GetFromJsonAsync<JsonElement>($"/api/tenant/dashboard{q}", JsonOptions);
            }
            catch { return null; }
        }

        public async Task<JsonElement?> GetTenantCustomersAsync(string? search = null, int? branchId = null)
        {
            try
            {
                var q = new List<string>();
                if (!string.IsNullOrWhiteSpace(search)) q.Add($"search={Uri.EscapeDataString(search)}");
                if (branchId.HasValue && branchId.Value > 0) q.Add($"branchId={branchId.Value}");
                var url = q.Count == 0 ? "/api/tenant/customers" : "/api/tenant/customers?" + string.Join("&", q);
                return await _http.GetFromJsonAsync<JsonElement>(url, JsonOptions);
            }
            catch { return null; }
        }

        public async Task<JsonElement?> CheckCustomerDuplicateAsync(string? phone, string? email)
        {
            try
            {
                var q = $"/api/tenant/customers/check-duplicate?phone={Uri.EscapeDataString(phone ?? "")}&email={Uri.EscapeDataString(email ?? "")}";
                return await _http.GetFromJsonAsync<JsonElement>(q, JsonOptions);
            }
            catch { return null; }
        }

        public async Task<JsonElement?> GetCustomerOpenFollowUpsAsync(int customerId)
        {
            try
            {
                return await _http.GetFromJsonAsync<JsonElement>($"/api/tenant/customers/{customerId}/open-followups", JsonOptions);
            }
            catch { return null; }
        }

        public async Task<JsonElement?> GetCustomerDetailsAsync(int customerId)
        {
            try
            {
                return await _http.GetFromJsonAsync<JsonElement>($"/api/tenant/customers/{customerId}/details", JsonOptions);
            }
            catch { return null; }
        }

        public async Task<(bool Success, string Message)> UpdateCustomerAsync(int customerId, string name, string? phone, string? email, string? address)
        {
            try
            {
                var res = await _http.PutAsJsonAsync($"/api/tenant/customers/{customerId}", new
                {
                    customerName = name,
                    contactNumber = phone,
                    emailAddress = email,
                    address = address
                });
                return (res.IsSuccessStatusCode, await res.Content.ReadAsStringAsync());
            }
            catch (Exception ex) { return (false, ex.Message); }
        }

        public async Task<(bool Success, string Message)> ArchiveCustomerAsync(int customerId)
        {
            try
            {
                var res = await _http.DeleteAsync($"/api/tenant/customers/{customerId}");
                return (res.IsSuccessStatusCode, await res.Content.ReadAsStringAsync());
            }
            catch (Exception ex) { return (false, ex.Message); }
        }

        public async Task<(bool Success, string Message)> CreateTenantCustomerAsync(string name, string? phone, string? email, string? address)
        {
            try
            {
                var res = await _http.PostAsJsonAsync("/api/tenant/customers", new
                {
                    customerName = name,
                    contactNumber = phone,
                    emailAddress = email,
                    address = address
                });
                return (res.IsSuccessStatusCode, await res.Content.ReadAsStringAsync());
            }
            catch (Exception ex) { return (false, ex.Message); }
        }

        public async Task<JsonElement?> GetTenantServicesAsync(bool includeInactive = true)
        {
            try
            {
                return await _http.GetFromJsonAsync<JsonElement>($"/api/tenant/services?includeInactive={includeInactive}", JsonOptions);
            }
            catch { return null; }
        }

        public async Task<(bool Success, string Message)> CreateTenantServiceAsync(string name, string? desc, decimal price, int durationMinutes = 30)
        {
            try
            {
                var res = await _http.PostAsJsonAsync("/api/tenant/services", new
                {
                    serviceName = name,
                    description = desc,
                    price = price,
                    durationMinutes = durationMinutes
                });
                return (res.IsSuccessStatusCode, await res.Content.ReadAsStringAsync());
            }
            catch (Exception ex) { return (false, ex.Message); }
        }

        public async Task<(bool Success, string Message)> UpdateTenantServiceAsync(int serviceId, string name, string? desc, decimal price, int durationMinutes = 30)
        {
            try
            {
                var res = await _http.PutAsJsonAsync($"/api/tenant/services/{serviceId}", new
                {
                    serviceName = name,
                    description = desc,
                    price = price,
                    durationMinutes = durationMinutes
                });
                return (res.IsSuccessStatusCode, await res.Content.ReadAsStringAsync());
            }
            catch (Exception ex) { return (false, ex.Message); }
        }

        public async Task<(bool Success, string Message)> ToggleTenantServiceStatusAsync(int serviceId)
        {
            try
            {
                var res = await _http.PutAsync($"/api/tenant/services/{serviceId}/toggle-status", null);
                return (res.IsSuccessStatusCode, await res.Content.ReadAsStringAsync());
            }
            catch (Exception ex) { return (false, ex.Message); }
        }

        public async Task<(bool Success, string Message)> DeleteTenantServiceAsync(int serviceId)
        {
            try
            {
                var res = await _http.DeleteAsync($"/api/tenant/services/{serviceId}");
                return (res.IsSuccessStatusCode, await res.Content.ReadAsStringAsync());
            }
            catch (Exception ex) { return (false, ex.Message); }
        }

        public async Task<JsonElement?> GetTenantEmployeesAsync(bool includeInactive = false)
        {
            try
            {
                var url = includeInactive ? "/api/tenant/employees?includeInactive=true" : "/api/tenant/employees";
                return await _http.GetFromJsonAsync<JsonElement>(url, JsonOptions);
            }
            catch { return null; }
        }

        public async Task<(bool Success, string Message)> CreateTenantEmployeeAsync(string name, string? phone, string? position)
        {
            try
            {
                var res = await _http.PostAsJsonAsync("/api/tenant/employees", new
                {
                    employeeName = name,
                    contactNumber = phone,
                    position = position
                });
                return (res.IsSuccessStatusCode, await res.Content.ReadAsStringAsync());
            }
            catch (Exception ex) { return (false, ex.Message); }
        }

        public async Task<(bool Success, string Message)> UpdateTenantEmployeeAsync(int employeeId, string name, string? phone, string? position)
        {
            try
            {
                var res = await _http.PutAsJsonAsync($"/api/tenant/employees/{employeeId}", new
                {
                    employeeName = name,
                    contactNumber = phone,
                    position = position
                });
                return (res.IsSuccessStatusCode, await res.Content.ReadAsStringAsync());
            }
            catch (Exception ex) { return (false, ex.Message); }
        }

        public async Task<(bool Success, string Message)> ToggleTenantEmployeeStatusAsync(int employeeId)
        {
            try
            {
                var res = await _http.PutAsync($"/api/tenant/employees/{employeeId}/toggle-status", null);
                return (res.IsSuccessStatusCode, await res.Content.ReadAsStringAsync());
            }
            catch (Exception ex) { return (false, ex.Message); }
        }

        public async Task<(bool Success, string Message)> DeleteTenantEmployeeAsync(int employeeId)
        {
            try
            {
                var res = await _http.DeleteAsync($"/api/tenant/employees/{employeeId}");
                return (res.IsSuccessStatusCode, await res.Content.ReadAsStringAsync());
            }
            catch (Exception ex) { return (false, ex.Message); }
        }

        // TEAM LOGIN ACCOUNTS (TENANT ADMIN)
        public async Task<JsonElement?> GetTenantTeamAccountsAsync()
        {
            try
            {
                return await _http.GetFromJsonAsync<JsonElement>("/api/tenant/team-accounts", JsonOptions);
            }
            catch { return null; }
        }

        public async Task<(bool Success, string Message)> CreateTenantTeamAccountAsync(string email, string password, string role, int? branchId = null, string? branchName = null)
        {
            try
            {
                var res = await _http.PostAsJsonAsync("/api/tenant/team-accounts", new { email, password, role, branchId, branchName });
                var body = await res.Content.ReadAsStringAsync();
                try
                {
                    using var doc = JsonDocument.Parse(body);
                    if (doc.RootElement.TryGetProperty("message", out var m))
                        return (res.IsSuccessStatusCode, m.GetString() ?? body);
                }
                catch { }
                return (res.IsSuccessStatusCode, body);
            }
            catch (Exception ex) { return (false, ex.Message); }
        }

        public async Task<(bool Success, string Message)> ResetTenantTeamPasswordAsync(string userId, string newPassword)
        {
            try
            {
                var res = await _http.PostAsJsonAsync("/api/tenant/team-accounts/reset-password", new { userId, newPassword });
                var body = await res.Content.ReadAsStringAsync();
                try
                {
                    using var doc = JsonDocument.Parse(body);
                    if (doc.RootElement.TryGetProperty("message", out var m))
                        return (res.IsSuccessStatusCode, m.GetString() ?? body);
                }
                catch { }
                return (res.IsSuccessStatusCode, body);
            }
            catch (Exception ex) { return (false, ex.Message); }
        }

        public async Task<JsonElement?> GetTenantInventoryAsync()
        {
            try
            {
                return await _http.GetFromJsonAsync<JsonElement>("/api/tenant/inventory", JsonOptions);
            }
            catch { return null; }
        }

        public async Task<(bool Success, string Message)> CreateTenantInventoryAsync(string name, string? desc, decimal qty, decimal reorder, string unit)
        {
            try
            {
                var res = await _http.PostAsJsonAsync("/api/tenant/inventory", new
                {
                    materialName = name,
                    description = desc,
                    quantityOnHand = qty,
                    reorderLevel = reorder,
                    unit = unit
                });
                return (res.IsSuccessStatusCode, await res.Content.ReadAsStringAsync());
            }
            catch (Exception ex) { return (false, ex.Message); }
        }

        public async Task<JsonElement?> GetTenantBranchesAsync()
        {
            try
            {
                return await _http.GetFromJsonAsync<JsonElement>("/api/tenant/branches", JsonOptions);
            }
            catch { return null; }
        }

        public async Task<JsonElement?> GetTenantBookingsAsync(string? status = null)
        {
            try
            {
                var url = string.IsNullOrWhiteSpace(status) ? "/api/tenant/bookings" : $"/api/tenant/bookings?status={Uri.EscapeDataString(status)}";
                return await _http.GetFromJsonAsync<JsonElement>(url, JsonOptions);
            }
            catch { return null; }
        }

        public async Task<(bool Success, string Message)> CreateTenantBookingAsync(int customerId, int serviceId, int? employeeId, decimal amount, string paymentMethod)
        {
            try
            {
                var res = await _http.PostAsJsonAsync("/api/tenant/bookings", new
                {
                    customerId,
                    serviceId,
                    employeeId,
                    totalAmount = amount,
                    paymentMethod
                });
                return (res.IsSuccessStatusCode, await res.Content.ReadAsStringAsync());
            }
            catch (Exception ex) { return (false, ex.Message); }
        }

        public async Task<(bool Success, string Message)> UpdateTenantBookingStatusAsync(int bookingId, string status, int? employeeId = null)
        {
            try
            {
                var res = await _http.PutAsJsonAsync($"/api/tenant/bookings/{bookingId}/status", new
                {
                    status,
                    employeeId
                });
                return (res.IsSuccessStatusCode, await res.Content.ReadAsStringAsync());
            }
            catch (Exception ex) { return (false, ex.Message); }
        }

        public async Task<(bool Success, string Message)> UpdateTenantBookingPaymentStatusAsync(
            int bookingId,
            string paymentStatus,
            string? paymentMethod = null,
            string? referenceNumber = null,
            decimal? cashTendered = null,
            bool completeBooking = false)
        {
            try
            {
                var res = await _http.PutAsJsonAsync($"/api/tenant/bookings/{bookingId}/payment-status", new
                {
                    paymentStatus,
                    paymentMethod,
                    referenceNumber,
                    cashTendered,
                    completeBooking
                });
                return (res.IsSuccessStatusCode, await res.Content.ReadAsStringAsync());
            }
            catch (Exception ex) { return (false, ex.Message); }
        }

        public string? LastAvailabilityError { get; private set; }

        public async Task<JsonElement?> GetBookingAvailabilityAsync(
            DateTime date,
            DateTime month,
            int durationMinutes,
            int? employeeId = null,
            int? excludeBookingId = null)
        {
            LastAvailabilityError = null;
            try
            {
                int tzOffset = (int)TimeZoneInfo.Local.GetUtcOffset(DateTime.Now).TotalMinutes;
                var url = $"/api/tenant/bookings/availability?date={date:yyyy-MM-dd}&month={month:yyyy-MM}&durationMinutes={durationMinutes}&tzOffsetMinutes={tzOffset}";
                if (employeeId.HasValue && employeeId.Value > 0) url += $"&employeeId={employeeId.Value}";
                if (excludeBookingId.HasValue && excludeBookingId.Value > 0) url += $"&excludeBookingId={excludeBookingId.Value}";

                using var res = await _http.GetAsync(url);
                if (!res.IsSuccessStatusCode)
                {
                    string body = "";
                    try { body = await res.Content.ReadAsStringAsync(); } catch { }
                    LastAvailabilityError = $"HTTP {(int)res.StatusCode}: {(string.IsNullOrWhiteSpace(body) ? res.ReasonPhrase : body)}";
                    return null;
                }
                return await res.Content.ReadFromJsonAsync<JsonElement>(JsonOptions);
            }
            catch (TaskCanceledException)
            {
                LastAvailabilityError = "Request timed out waiting for server.";
                return null;
            }
            catch (Exception ex)
            {
                LastAvailabilityError = ex.Message;
                return null;
            }
        }

        public async Task<(bool Success, string Message, int BookingId)> CreateTenantBookingAdvancedAsync(
            int customerId,
            string? newCustName,
            string? newCustPhone,
            string? newCustEmail,
            string? newCustVehicle,
            int serviceId,
            int? employeeId,
            decimal amount,
            string paymentMethod,
            string? bookingSource,
            string? notes,
            string? bookingStatus,
            DateTime? bookingDate = null,
            int? promotionId = null,
            List<int>? serviceIds = null,
            int? durationMinutes = null,
            int redeemPoints = 0,
            bool applyReferralReward = true,
            int? branchId = null)
        {
            try
            {
                var normalizedIds = (serviceIds != null && serviceIds.Count > 0)
                    ? serviceIds.Distinct().ToList()
                    : new List<int> { serviceId };
                var normalizedUtc = bookingDate.HasValue
                    ? (bookingDate.Value.Kind == DateTimeKind.Utc ? bookingDate.Value : bookingDate.Value.ToUniversalTime())
                    : DateTime.UtcNow;
                int tzOffset = (int)TimeZoneInfo.Local.GetUtcOffset(DateTime.Now).TotalMinutes;

                var res = await _http.PostAsJsonAsync("/api/tenant/bookings", new
                {
                    customerId,
                    branchId,
                    newCustomerName = newCustName,
                    newCustomerPhone = newCustPhone,
                    newCustomerEmail = newCustEmail,
                    newCustomerVehicle = newCustVehicle,
                    serviceId = normalizedIds[0],
                    serviceIds = normalizedIds,
                    employeeId,
                    totalAmount = amount,
                    paymentMethod,
                    bookingSource,
                    notes,
                    bookingStatus,
                    bookingDate = normalizedUtc,
                    durationMinutes,
                    tzOffsetMinutes = tzOffset,
                    promotionId,
                    redeemPoints,
                    applyReferralReward
                });
                var body = await res.Content.ReadAsStringAsync();
                if (res.IsSuccessStatusCode)
                {
                    try
                    {
                        var doc = JsonDocument.Parse(body);
                        int bId = doc.RootElement.TryGetProperty("bookingId", out var idProp) ? idProp.GetInt32() : 0;
                        string assignedName = doc.RootElement.TryGetProperty("assignedEmployeeName", out var aep) ? aep.GetString() ?? "" : "";
                        string okMsg = !string.IsNullOrWhiteSpace(assignedName)
                            ? $"Booking #{bId} queued and assigned to {assignedName}."
                            : "Booking queued successfully.";
                        return (true, okMsg, bId);
                    }
                    catch { return (true, "Booking queued successfully.", 0); }
                }
                try
                {
                    var errDoc = JsonDocument.Parse(body);
                    if (errDoc.RootElement.TryGetProperty("message", out var mp) && mp.ValueKind == JsonValueKind.String)
                        return (false, mp.GetString() ?? body, 0);
                }
                catch { }
                return (false, body, 0);
            }
            catch (Exception ex) { return (false, ex.Message, 0); }
        }

        public async Task<(bool Success, string Message)> UpdateTenantBookingDetailsAsync(
            int bookingId,
            int? serviceId,
            int? employeeId,
            decimal? amount,
            string? status,
            string? notes,
            string? paymentMethod = null,
            string? paymentStatus = null,
            List<int>? serviceIds = null)
        {
            try
            {
                var res = await _http.PutAsJsonAsync($"/api/tenant/bookings/{bookingId}", new
                {
                    serviceId,
                    serviceIds,
                    employeeId,
                    totalAmount = amount,
                    bookingStatus = status,
                    notes,
                    paymentMethod,
                    paymentStatus
                });
                return (res.IsSuccessStatusCode, await res.Content.ReadAsStringAsync());
            }
            catch (Exception ex) { return (false, ex.Message); }
        }

        // LEADS & OPPORTUNITIES
        public async Task<JsonElement?> GetTenantLeadsAsync(string? status = null, int? branchId = null)
        {
            try
            {
                var q = new List<string>();
                if (!string.IsNullOrWhiteSpace(status)) q.Add($"status={Uri.EscapeDataString(status)}");
                if (branchId.HasValue && branchId.Value > 0) q.Add($"branchId={branchId.Value}");
                var url = q.Count == 0 ? "/api/tenant/leads" : "/api/tenant/leads?" + string.Join("&", q);
                return await _http.GetFromJsonAsync<JsonElement>(url, JsonOptions);
            }
            catch { return null; }
        }

        public async Task<(bool Success, string Message)> CreateTenantLeadAsync(string name, string phone, string email, string vehicle, decimal value, string source, string notes, int? employeeId = null)
        {
            try
            {
                var res = await _http.PostAsJsonAsync("/api/tenant/leads", new
                {
                    customerName = name,
                    contactNumber = phone,
                    emailAddress = email,
                    vehicleModel = vehicle,
                    estimatedValue = value,
                    leadSource = source,
                    notes,
                    assignedEmployeeId = employeeId
                });
                return (res.IsSuccessStatusCode, await res.Content.ReadAsStringAsync());
            }
            catch (Exception ex) { return (false, ex.Message); }
        }

        public async Task<(bool Success, string Message)> ConvertTenantLeadAsync(
            int leadId,
            int? existingCustomerId = null,
            string? customerName = null,
            string? contactNumber = null,
            string? vehicleModel = null,
            string? emailAddress = null,
            string? address = null,
            string? notes = null)
        {
            var (ok, msg, _) = await ConvertTenantLeadWithIdAsync(leadId, existingCustomerId, customerName, contactNumber, vehicleModel, emailAddress, address, notes);
            return (ok, msg);
        }

        public async Task<(bool Success, string Message, int CustomerId)> ConvertTenantLeadWithIdAsync(
            int leadId,
            int? existingCustomerId = null,
            string? customerName = null,
            string? contactNumber = null,
            string? vehicleModel = null,
            string? emailAddress = null,
            string? address = null,
            string? notes = null)
        {
            try
            {
                var payload = new
                {
                    existingCustomerId,
                    customerName,
                    contactNumber,
                    vehicleModel,
                    emailAddress,
                    address,
                    notes
                };
                var res = await _http.PostAsJsonAsync($"/api/tenant/leads/{leadId}/convert", payload);
                var body = await res.Content.ReadAsStringAsync();
                if (res.IsSuccessStatusCode)
                {
                    try
                    {
                        using var doc = JsonDocument.Parse(body);
                        int cid = doc.RootElement.TryGetProperty("customerId", out var cProp) ? cProp.GetInt32() : 0;
                        string msg = doc.RootElement.TryGetProperty("message", out var mProp) ? (mProp.GetString() ?? body) : body;
                        return (true, msg, cid);
                    }
                    catch { }
                }
                return (res.IsSuccessStatusCode, body, 0);
            }
            catch (Exception ex) { return (false, ex.Message, 0); }
        }

        public async Task<(bool Success, string Message)> DeleteTenantLeadAsync(int leadId)
        {
            try
            {
                var res = await _http.DeleteAsync($"/api/tenant/leads/{leadId}");
                return (res.IsSuccessStatusCode, await res.Content.ReadAsStringAsync());
            }
            catch (Exception ex) { return (false, ex.Message); }
        }

        public async Task<(bool Success, string Message)> RestoreTenantLeadAsync(int leadId)
        {
            try
            {
                var res = await _http.PutAsync($"/api/tenant/leads/{leadId}/restore", null);
                return (res.IsSuccessStatusCode, await res.Content.ReadAsStringAsync());
            }
            catch (Exception ex) { return (false, ex.Message); }
        }

        public async Task<(bool Success, string Message)> UpdateTenantLeadAsync(int leadId, string name, string phone, string email, string vehicle, decimal value, string source, string notes, int? employeeId = null)
        {
            try
            {
                var res = await _http.PutAsJsonAsync($"/api/tenant/leads/{leadId}", new
                {
                    customerName = name,
                    contactNumber = phone,
                    emailAddress = email,
                    vehicleModel = vehicle,
                    estimatedValue = value,
                    leadSource = source,
                    notes,
                    assignedEmployeeId = employeeId
                });
                return (res.IsSuccessStatusCode, await res.Content.ReadAsStringAsync());
            }
            catch (Exception ex) { return (false, ex.Message); }
        }

        public async Task<(bool Success, string Message)> UpdateTenantLeadStatusAsync(int leadId, string status, string? notes = null)
        {
            try
            {
                var res = await _http.PutAsJsonAsync($"/api/tenant/leads/{leadId}/status", new
                {
                    status,
                    notes
                });
                return (res.IsSuccessStatusCode, await res.Content.ReadAsStringAsync());
            }
            catch (Exception ex) { return (false, ex.Message); }
        }

        public async Task<JsonElement?> GetTenantOpportunitiesAsync()
        {
            try
            {
                return await _http.GetFromJsonAsync<JsonElement>("/api/tenant/opportunities", JsonOptions);
            }
            catch { return null; }
        }

        public async Task<(bool Success, string Message)> CreateTenantOpportunityAsync(string title, int? customerId, decimal amount, string stage, int probPercent, DateTime? closeDate, int? empId, string? notes)
        {
            try
            {
                var res = await _http.PostAsJsonAsync("/api/tenant/opportunities", new
                {
                    title,
                    customerId,
                    estimatedAmount = amount,
                    stage,
                    probabilityPercent = probPercent,
                    expectedCloseDate = closeDate,
                    assignedEmployeeId = empId,
                    notes
                });
                return (res.IsSuccessStatusCode, await res.Content.ReadAsStringAsync());
            }
            catch (Exception ex) { return (false, ex.Message); }
        }

        // PROMOTIONS
        public async Task<JsonElement?> GetTenantPromotionsAsync()
        {
            try
            {
                return await _http.GetFromJsonAsync<JsonElement>("/api/tenant/promotions", JsonOptions);
            }
            catch { return null; }
        }

        public async Task<(bool Success, string Message)> ToggleTenantPromotionAsync(int promoId)
        {
            try
            {
                var res = await _http.PutAsync($"/api/tenant/promotions/{promoId}/toggle", null);
                return (res.IsSuccessStatusCode, await res.Content.ReadAsStringAsync());
            }
            catch (Exception ex) { return (false, ex.Message); }
        }

        public async Task<(bool Success, string Message)> CreateTenantPromotionAsync(string code, string title, string? desc, string type, decimal value, DateTime start, DateTime end, int minInactiveDays = 0)
        {
            try
            {
                var res = await _http.PostAsJsonAsync("/api/tenant/promotions", new
                {
                    promoCode = code,
                    title,
                    description = desc,
                    discountType = type,
                    discountValue = value,
                    startDate = start,
                    endDate = end,
                    minInactiveDays
                });
                return (res.IsSuccessStatusCode, await res.Content.ReadAsStringAsync());
            }
            catch (Exception ex) { return (false, ex.Message); }
        }

        public async Task<(bool Success, string Message)> UpdateTenantPromotionAsync(int promoId, string title, string? desc, string type, decimal value, DateTime start, DateTime end, int minInactiveDays = 0)
        {
            try
            {
                var res = await _http.PutAsJsonAsync($"/api/tenant/promotions/{promoId}", new
                {
                    promoCode = "",
                    title,
                    description = desc,
                    discountType = type,
                    discountValue = value,
                    startDate = start,
                    endDate = end,
                    minInactiveDays
                });
                return (res.IsSuccessStatusCode, await res.Content.ReadAsStringAsync());
            }
            catch (Exception ex) { return (false, ex.Message); }
        }

        public async Task<(bool Success, string Message)> DeleteTenantPromotionAsync(int promoId)
        {
            try
            {
                var res = await _http.DeleteAsync($"/api/tenant/promotions/{promoId}");
                return (res.IsSuccessStatusCode, await res.Content.ReadAsStringAsync());
            }
            catch (Exception ex) { return (false, ex.Message); }
        }

        public async Task<JsonElement?> GetPromotionEligibleCustomersAsync(int promoId)
        {
            try
            {
                return await _http.GetFromJsonAsync<JsonElement>($"/api/tenant/promotions/{promoId}/eligible-customers", JsonOptions);
            }
            catch { return null; }
        }

        public async Task<(bool Success, string Message)> GeneratePromotionFollowUpsAsync(int promoId, int? customerId = null)
        {
            try
            {
                var res = await _http.PostAsJsonAsync($"/api/tenant/promotions/{promoId}/generate-followups", new { customerId });
                var body = await res.Content.ReadAsStringAsync();
                if (res.IsSuccessStatusCode)
                {
                    try
                    {
                        using var doc = JsonDocument.Parse(body);
                        if (doc.RootElement.TryGetProperty("message", out var m))
                            return (true, m.GetString() ?? "Follow-ups generated.");
                    }
                    catch { }
                    return (true, "Follow-ups generated.");
                }
                return (false, body);
            }
            catch (Exception ex) { return (false, ex.Message); }
        }

        // ACTIVITIES & FOLLOW-UPS
        public async Task<JsonElement?> GetTenantActivitiesAsync(int? branchId = null)
        {
            try
            {
                var url = branchId.HasValue && branchId.Value > 0
                    ? $"/api/tenant/activities?branchId={branchId.Value}"
                    : "/api/tenant/activities";
                return await _http.GetFromJsonAsync<JsonElement>(url, JsonOptions);
            }
            catch { return null; }
        }

        public async Task<(bool Success, string Message)> CreateTenantActivityAsync(string activityType, string subject, string? description, int? customerId, int? employeeId, DateTime? dueDate)
        {
            try
            {
                var res = await _http.PostAsJsonAsync("/api/tenant/activities", new
                {
                    activityType,
                    subject,
                    description,
                    customerId,
                    assignedEmployeeId = employeeId,
                    dueDate
                });
                return (res.IsSuccessStatusCode, await res.Content.ReadAsStringAsync());
            }
            catch (Exception ex) { return (false, ex.Message); }
        }

        public async Task<(bool Success, string Message)> UpdateTenantActivityAsync(int activityId, string activityType, string subject, string? description, string status, DateTime? dueDate, int? employeeId)
        {
            try
            {
                var res = await _http.PutAsJsonAsync($"/api/tenant/activities/{activityId}", new
                {
                    activityType,
                    subject,
                    description,
                    status,
                    dueDate,
                    assignedEmployeeId = employeeId
                });
                return (res.IsSuccessStatusCode, await res.Content.ReadAsStringAsync());
            }
            catch (Exception ex) { return (false, ex.Message); }
        }

        public async Task<(bool Success, string Message)> DeleteTenantActivityAsync(int activityId)
        {
            try
            {
                var res = await _http.DeleteAsync($"/api/tenant/activities/{activityId}");
                return (res.IsSuccessStatusCode, await res.Content.ReadAsStringAsync());
            }
            catch (Exception ex) { return (false, ex.Message); }
        }

        public async Task<JsonElement?> GetTenantFollowUpsAsync(string? status = null, int? branchId = null)
        {
            try
            {
                var q = new List<string>();
                if (!string.IsNullOrWhiteSpace(status) && status != "All") q.Add($"status={Uri.EscapeDataString(status)}");
                if (branchId.HasValue && branchId.Value > 0) q.Add($"branchId={branchId.Value}");
                var url = q.Count == 0 ? "/api/tenant/followups" : "/api/tenant/followups?" + string.Join("&", q);
                return await _http.GetFromJsonAsync<JsonElement>(url, JsonOptions);
            }
            catch { return null; }
        }

        public async Task<(bool Success, string Message)> GenerateTenantFollowUpsAsync()
        {
            try
            {
                var res = await _http.PostAsync("/api/tenant/followups/generate", null);
                var body = await res.Content.ReadAsStringAsync();
                return (res.IsSuccessStatusCode, body);
            }
            catch (Exception ex) { return (false, ex.Message); }
        }

        public async Task<(bool Success, string Message)> CreateTenantFollowUpAsync(int? customerId, string subject, string? notes, DateTime scheduledDate, int? employeeId = null)
        {
            try
            {
                var res = await _http.PostAsJsonAsync("/api/tenant/followups", new
                {
                    customerId = customerId ?? 0,
                    assignedEmployeeId = employeeId,
                    subject,
                    notes,
                    scheduledDate,
                    status = "Pending"
                });
                return (res.IsSuccessStatusCode, await res.Content.ReadAsStringAsync());
            }
            catch (Exception ex) { return (false, ex.Message); }
        }

        public async Task<(bool Success, string Message)> UpdateTenantFollowUpAsync(int followUpId, string subject, string status, DateTime scheduledDate, string? notes)
        {
            try
            {
                var res = await _http.PutAsJsonAsync($"/api/tenant/followups/{followUpId}", new
                {
                    customerId = 0,
                    subject,
                    status,
                    scheduledDate,
                    notes
                });
                return (res.IsSuccessStatusCode, await res.Content.ReadAsStringAsync());
            }
            catch (Exception ex) { return (false, ex.Message); }
        }

        public async Task<(bool Success, string Message)> DeleteTenantFollowUpAsync(int followUpId)
        {
            try
            {
                var res = await _http.DeleteAsync($"/api/tenant/followups/{followUpId}");
                return (res.IsSuccessStatusCode, await res.Content.ReadAsStringAsync());
            }
            catch (Exception ex) { return (false, ex.Message); }
        }

        public async Task<(bool Success, string Message)> UpdateTenantFollowUpStatusAsync(int followUpId, string status, string? notes = null)
        {
            try
            {
                var res = await _http.PutAsJsonAsync($"/api/tenant/followups/{followUpId}/status", new
                {
                    status,
                    notes
                });
                return (res.IsSuccessStatusCode, await res.Content.ReadAsStringAsync());
            }
            catch (Exception ex) { return (false, ex.Message); }
        }

        // SERVICE REQUESTS
        public async Task<JsonElement?> GetTenantServiceRequestsAsync()
        {
            try
            {
                return await _http.GetFromJsonAsync<JsonElement>("/api/tenant/servicerequests", JsonOptions);
            }
            catch { return null; }
        }

        // REFERRALS & FEEDBACKS
        public async Task<JsonElement?> GetTenantReferralsAsync(string? status = null)
        {
            try
            {
                var url = string.IsNullOrWhiteSpace(status) || status == "All"
                    ? "/api/tenant/referrals"
                    : $"/api/tenant/referrals?status={Uri.EscapeDataString(status)}";
                return await _http.GetFromJsonAsync<JsonElement>(url, JsonOptions);
            }
            catch { return null; }
        }

        public async Task<(bool Success, string Message)> CreateTenantReferralAsync(int referrerCustomerId, string referredName, string? referredPhone, string? rewardDesc)
        {
            try
            {
                var res = await _http.PostAsJsonAsync("/api/tenant/referrals", new
                {
                    referrerCustomerId,
                    referredCustomerName = referredName,
                    referredCustomerPhone = referredPhone,
                    rewardDescription = rewardDesc
                });
                return (res.IsSuccessStatusCode, await res.Content.ReadAsStringAsync());
            }
            catch (Exception ex) { return (false, ex.Message); }
        }

        public async Task<(bool Success, string Message)> UpdateTenantReferralStatusAsync(int referralId, string status, string? rewardDesc = null)
        {
            try
            {
                var res = await _http.PutAsJsonAsync($"/api/tenant/referrals/{referralId}/status", new
                {
                    status,
                    rewardDescription = rewardDesc
                });
                return (res.IsSuccessStatusCode, await res.Content.ReadAsStringAsync());
            }
            catch (Exception ex) { return (false, ex.Message); }
        }

        public async Task<(bool Success, string Message)> ConvertTenantReferralAsync(int referralId, string? vehicleInfo = null, string? email = null)
        {
            try
            {
                var res = await _http.PostAsJsonAsync($"/api/tenant/referrals/{referralId}/convert", new
                {
                    vehicleInfo,
                    emailAddress = email
                });
                var body = await res.Content.ReadAsStringAsync();
                if (res.IsSuccessStatusCode)
                {
                    try
                    {
                        using var doc = JsonDocument.Parse(body);
                        if (doc.RootElement.TryGetProperty("message", out var m))
                            return (true, m.GetString() ?? "Referral converted!");
                    }
                    catch { }
                    return (true, "Referral converted!");
                }
                return (false, body);
            }
            catch (Exception ex) { return (false, ex.Message); }
        }

        public async Task<(bool Success, string Message)> DeleteTenantReferralAsync(int referralId)
        {
            try
            {
                var res = await _http.DeleteAsync($"/api/tenant/referrals/{referralId}");
                return (res.IsSuccessStatusCode, await res.Content.ReadAsStringAsync());
            }
            catch (Exception ex) { return (false, ex.Message); }
        }

        public async Task<(bool Success, string Message)> DeleteTenantBookingAsync(int bookingId)
        {
            try
            {
                var res = await _http.DeleteAsync($"/api/tenant/bookings/{bookingId}");
                return (res.IsSuccessStatusCode, await res.Content.ReadAsStringAsync());
            }
            catch (Exception ex) { return (false, ex.Message); }
        }

        public async Task<JsonElement?> GetTenantFeedbacksAsync()
        {
            try
            {
                return await _http.GetFromJsonAsync<JsonElement>("/api/tenant/feedbacks", JsonOptions);
            }
            catch { return null; }
        }

        public async Task<(bool Success, string Message)> CreateTenantFeedbackAsync(int customerId, int? bookingId, int rating, string? comments, string feedbackType = "General / Overall Experience")
        {
            try
            {
                var res = await _http.PostAsJsonAsync("/api/tenant/feedbacks", new
                {
                    customerId,
                    bookingId,
                    feedbackType,
                    rating,
                    comments
                });
                var body = await res.Content.ReadAsStringAsync();
                if (res.IsSuccessStatusCode)
                {
                    try
                    {
                        using var doc = JsonDocument.Parse(body);
                        if (doc.RootElement.TryGetProperty("message", out var m))
                            return (true, m.GetString() ?? body);
                    }
                    catch { }
                }
                return (res.IsSuccessStatusCode, body);
            }
            catch (Exception ex) { return (false, ex.Message); }
        }

        public async Task<(bool Success, string Message)> UpdateTenantFeedbackAsync(int feedbackId, int rating, string? comments, string feedbackType = "General / Overall Experience")
        {
            try
            {
                var res = await _http.PutAsJsonAsync($"/api/tenant/feedbacks/{feedbackId}", new
                {
                    customerId = 0,
                    feedbackType,
                    rating,
                    comments
                });
                var body = await res.Content.ReadAsStringAsync();
                if (res.IsSuccessStatusCode)
                {
                    try
                    {
                        using var doc = JsonDocument.Parse(body);
                        if (doc.RootElement.TryGetProperty("message", out var m))
                            return (true, m.GetString() ?? body);
                    }
                    catch { }
                }
                return (res.IsSuccessStatusCode, body);
            }
            catch (Exception ex) { return (false, ex.Message); }
        }

        public async Task<(bool Success, string Message)> DeleteTenantFeedbackAsync(int feedbackId)
        {
            try
            {
                var res = await _http.DeleteAsync($"/api/tenant/feedbacks/{feedbackId}");
                return (res.IsSuccessStatusCode, await res.Content.ReadAsStringAsync());
            }
            catch (Exception ex) { return (false, ex.Message); }
        }

        // REPORTS
        public async Task<JsonElement?> GetTenantReportsSummaryAsync()
        {
            try
            {
                return await _http.GetFromJsonAsync<JsonElement>("/api/tenant/reports/summary", JsonOptions);
            }
            catch { return null; }
        }

        // MESSAGES / CONTACT SUPER ADMIN (MODULE J) - EMAIL
        public async Task<JsonElement?> GetTenantMessagesAsync()
        {
            try
            {
                return await _http.GetFromJsonAsync<JsonElement>("/api/tenant/messages", JsonOptions);
            }
            catch { return null; }
        }

        public async Task<(bool Success, string Message)> MarkTenantMessageAsReadAsync(int messageId)
        {
            try
            {
                var res = await _http.PutAsync($"/api/tenant/messages/{messageId}/read", null);
                return (res.IsSuccessStatusCode, await res.Content.ReadAsStringAsync());
            }
            catch (Exception ex) { return (false, ex.Message); }
        }

        public async Task<(bool Success, string Message)> SendTenantMessageToSuperAdminAsync(string subject, string body)
        {
            try
            {
                var payload = new { Subject = subject, Body = body };
                var resp = await _http.PostAsJsonAsync("/api/tenant/messages", payload);
                if (resp.IsSuccessStatusCode)
                {
                    return (true, "Email sent successfully.");
                }
                var err = await resp.Content.ReadAsStringAsync();
                return (false, err);
            }
            catch (Exception ex)
            {
                return (false, ex.Message);
            }
        }

        // TENANT TERMS & CONDITIONS
        public async Task<JsonElement?> GetTenantTermsAsync()
        {
            try
            {
                return await _http.GetFromJsonAsync<JsonElement>("/api/tenant/terms", JsonOptions);
            }
            catch { return null; }
        }

        public async Task<(bool Success, string Message)> AcceptTenantTermsAsync(int termsId)
        {
            try
            {
                var res = await _http.PostAsync($"/api/tenant/terms/{termsId}/accept", null);
                var body = await res.Content.ReadAsStringAsync();
                if (res.IsSuccessStatusCode)
                {
                    try
                    {
                        using var doc = JsonDocument.Parse(body);
                        if (doc.RootElement.TryGetProperty("message", out var m))
                            return (true, m.GetString() ?? "Terms accepted.");
                    }
                    catch { }
                    return (true, "Terms accepted.");
                }
                return (false, body);
            }
            catch (Exception ex) { return (false, ex.Message); }
        }

        public async Task<(bool Success, byte[]? Bytes, string FileName, string Message)> DownloadBackupAsync(int backupId)
        {
            try
            {
                var res = await _http.GetAsync($"/api/superadmin/backup-restore/download/{backupId}");
                if (!res.IsSuccessStatusCode)
                    return (false, null, "", await res.Content.ReadAsStringAsync());

                var bytes = await res.Content.ReadAsByteArrayAsync();
                var fileName = res.Content.Headers.ContentDisposition?.FileNameStar
                    ?? res.Content.Headers.ContentDisposition?.FileName?.Trim('"')
                    ?? $"Backup_{backupId}.sql";
                return (true, bytes, fileName, "Downloaded");
            }
            catch (Exception ex) { return (false, null, "", ex.Message); }
        }

        public async Task<JsonElement?> GetTermsAcceptancesAsync(int termsId)
        {
            try
            {
                return await _http.GetFromJsonAsync<JsonElement>($"/api/superadmin/terms/{termsId}/acceptances", JsonOptions);
            }
            catch { return null; }
        }

        // ==========================================
        // EXCLUSIVE PREMIUM CRM PERKS (TENANT 2 / PLATINUM / GOLD)
        // ==========================================
        public async Task<JsonElement?> GetLoyaltyAndSegmentsAsync(string? segment = null)
        {
            try
            {
                var q = string.IsNullOrWhiteSpace(segment) || segment == "All" ? "" : $"?segment={Uri.EscapeDataString(segment)}";
                return await _http.GetFromJsonAsync<JsonElement>($"/api/tenant/crm/loyalty-segments{q}", JsonOptions);
            }
            catch { return null; }
        }

        public async Task<(bool Success, string Message)> RedeemLoyaltyPointsAsync(int customerId, int points, string rewardTitle, string? notes = null)
        {
            try
            {
                var res = await _http.PostAsJsonAsync($"/api/tenant/crm/loyalty/{customerId}/redeem", new { points, rewardTitle, notes });
                var body = await res.Content.ReadAsStringAsync();
                return (res.IsSuccessStatusCode, ExtractMessage(body, "Points redeemed."));
            }
            catch (Exception ex) { return (false, ex.Message); }
        }

        public async Task<(bool Success, string Message)> AwardBonusLoyaltyPointsAsync(int customerId, int points, string rewardTitle, string? notes = null)
        {
            try
            {
                var res = await _http.PostAsJsonAsync($"/api/tenant/crm/loyalty/{customerId}/bonus", new { points, rewardTitle, notes });
                var body = await res.Content.ReadAsStringAsync();
                return (res.IsSuccessStatusCode, ExtractMessage(body, "Bonus points awarded."));
            }
            catch (Exception ex) { return (false, ex.Message); }
        }

        public async Task<JsonElement?> GetCampaignsAsync()
        {
            try
            {
                return await _http.GetFromJsonAsync<JsonElement>("/api/tenant/crm/campaigns", JsonOptions);
            }
            catch { return null; }
        }

        public async Task<JsonElement?> PreviewCampaignAudienceAsync(string segment)
        {
            try
            {
                return await _http.GetFromJsonAsync<JsonElement>($"/api/tenant/crm/campaigns/preview?segment={Uri.EscapeDataString(segment)}", JsonOptions);
            }
            catch { return null; }
        }

        public async Task<(bool Success, string Message)> LaunchCampaignAsync(string title, string targetSegment, string channel, string? promoCode, string messageBody, bool createFollowUps)
        {
            try
            {
                var res = await _http.PostAsJsonAsync("/api/tenant/crm/campaigns", new { title, targetSegment, channel, promoCode, messageBody, createFollowUps });
                var body = await res.Content.ReadAsStringAsync();
                return (res.IsSuccessStatusCode, ExtractMessage(body, "Campaign dispatched."));
            }
            catch (Exception ex) { return (false, ex.Message); }
        }

        public async Task<(bool Success, string Message)> UpdateOpportunityStageAsync(int opportunityId, string stage, int? probabilityPercent = null, string? notes = null)
        {
            try
            {
                var res = await _http.PutAsJsonAsync($"/api/tenant/opportunities/{opportunityId}/stage", new { stage, probabilityPercent, notes });
                var body = await res.Content.ReadAsStringAsync();
                return (res.IsSuccessStatusCode, ExtractMessage(body, "Stage updated."));
            }
            catch (Exception ex) { return (false, ex.Message); }
        }

        public async Task<(bool Success, string Message)> CreateServiceRequestAsync(int customerId, DateTime preferredDate, string description, int? assignedEmployeeId = null)
        {
            try
            {
                var res = await _http.PostAsJsonAsync("/api/tenant/servicerequests", new { customerId, preferredDate, description, assignedEmployeeId });
                var body = await res.Content.ReadAsStringAsync();
                return (res.IsSuccessStatusCode, ExtractMessage(body, "Service request created."));
            }
            catch (Exception ex) { return (false, ex.Message); }
        }

        public async Task<(bool Success, string Message)> UpdateServiceRequestStatusAsync(int requestId, string status, int? assignedEmployeeId = null)
        {
            try
            {
                var res = await _http.PutAsJsonAsync($"/api/tenant/servicerequests/{requestId}/status", new { status, assignedEmployeeId });
                var body = await res.Content.ReadAsStringAsync();
                return (res.IsSuccessStatusCode, ExtractMessage(body, "Service request updated."));
            }
            catch (Exception ex) { return (false, ex.Message); }
        }

        public async Task<JsonElement?> GetClvInsightsAsync()
        {
            try
            {
                return await _http.GetFromJsonAsync<JsonElement>("/api/tenant/crm/clv-insights", JsonOptions);
            }
            catch { return null; }
        }

        // ==========================================
        // PLATINUM BUSINESS INTELLIGENCE SUITE (BI ANALYTICS)
        // ==========================================
        public async Task<JsonElement?> GetTenantEntitlementsAsync()
        {
            try
            {
                return await _http.GetFromJsonAsync<JsonElement>("/api/tenant/entitlements", JsonOptions);
            }
            catch { return null; }
        }

        public async Task<JsonElement?> GetBiKpisAsync(int? branchId = null)
        {
            try
            {
                var q = branchId.HasValue && branchId.Value > 0 ? $"?branchId={branchId.Value}" : "";
                return await _http.GetFromJsonAsync<JsonElement>($"/api/tenant/bi/kpis{q}", JsonOptions);
            }
            catch { return null; }
        }

        public async Task<JsonElement?> GetBiGraphsAsync(int? branchId = null)
        {
            try
            {
                var q = branchId.HasValue && branchId.Value > 0 ? $"?branchId={branchId.Value}" : "";
                return await _http.GetFromJsonAsync<JsonElement>($"/api/tenant/bi/graphs{q}", JsonOptions);
            }
            catch { return null; }
        }

        public async Task<JsonElement?> GetBiReportsAsync(int days = 0, int? branchId = null)
        {
            try
            {
                var parts = new List<string>();
                if (days > 0) parts.Add($"days={days}");
                if (branchId.HasValue && branchId.Value > 0) parts.Add($"branchId={branchId.Value}");
                var q = parts.Count > 0 ? "?" + string.Join("&", parts) : "";
                return await _http.GetFromJsonAsync<JsonElement>($"/api/tenant/bi/reports{q}", JsonOptions);
            }
            catch { return null; }
        }

        public async Task<JsonElement?> GetBiActionsAsync()
        {
            try
            {
                return await _http.GetFromJsonAsync<JsonElement>("/api/tenant/bi/actions", JsonOptions);
            }
            catch { return null; }
        }

        public async Task<(bool Success, string Message)> ExecuteBiActionAsync(string actionType, int targetId, string? notes = null)
        {
            try
            {
                var res = await _http.PostAsJsonAsync("/api/tenant/bi/actions/execute", new { actionType, targetId, notes });
                var body = await res.Content.ReadAsStringAsync();
                return (res.IsSuccessStatusCode, ExtractMessage(body, "Action executed."));
            }
            catch (Exception ex) { return (false, ex.Message); }
        }

        public async Task<JsonElement?> GetBiRetentionsAsync(string? segment = null, int? branchId = null)
        {
            try
            {
                var parts = new List<string>();
                if (!string.IsNullOrWhiteSpace(segment) && segment != "All") parts.Add($"segment={Uri.EscapeDataString(segment)}");
                if (branchId.HasValue && branchId.Value > 0) parts.Add($"branchId={branchId.Value}");
                var q = parts.Count > 0 ? "?" + string.Join("&", parts) : "";
                return await _http.GetFromJsonAsync<JsonElement>($"/api/tenant/bi/retentions{q}", JsonOptions);
            }
            catch { return null; }
        }

        public async Task<(bool Success, string Message)> SendTenantBulkEmailAsync(List<int> customerIds, string subject, string body)
        {
            try
            {
                var res = await _http.PostAsJsonAsync("/api/tenant/customers/bulk-email", new
                {
                    customerIds,
                    subject,
                    body
                });
                var raw = await res.Content.ReadAsStringAsync();
                return (res.IsSuccessStatusCode, ExtractMessage(raw, res.IsSuccessStatusCode ? "Emails dispatched." : "Failed to send bulk email."));
            }
            catch (Exception ex) { return (false, ex.Message); }
        }

        public async Task<JsonElement?> GetTenantBulkEmailHistoryAsync()
        {
            try
            {
                return await _http.GetFromJsonAsync<JsonElement>("/api/tenant/customers/bulk-email/history", JsonOptions);
            }
            catch { return null; }
        }

        public async Task<JsonElement?> GetTenantArchivedItemsAsync(string? category = null)
        {
            try
            {
                var url = string.IsNullOrWhiteSpace(category) || category == "All"
                    ? "/api/tenant/archive"
                    : $"/api/tenant/archive?category={Uri.EscapeDataString(category)}";
                return await _http.GetFromJsonAsync<JsonElement>(url, JsonOptions);
            }
            catch { return null; }
        }

        public async Task<(bool Success, string Message)> RestoreTenantArchivedItemAsync(string categoryKey, int id)
        {
            try
            {
                var res = await _http.PostAsync($"/api/tenant/archive/{Uri.EscapeDataString(categoryKey)}/{id}/restore", null);
                var raw = await res.Content.ReadAsStringAsync();
                return (res.IsSuccessStatusCode, ExtractMessage(raw, res.IsSuccessStatusCode ? "Record restored." : "Failed to restore record."));
            }
            catch (Exception ex) { return (false, ex.Message); }
        }

        public async Task<(bool Success, string Message)> UpdateTenantBranchAsync(int branchId, string branchName, string branchAddress)
        {
            try
            {
                var res = await _http.PutAsJsonAsync($"/api/tenant/branches/{branchId}", new
                {
                    branchName,
                    branchAddress
                });
                var raw = await res.Content.ReadAsStringAsync();
                return (res.IsSuccessStatusCode, ExtractMessage(raw, res.IsSuccessStatusCode ? "Branch updated." : "Failed to update branch."));
            }
            catch (Exception ex) { return (false, ex.Message); }
        }

        public async Task<(bool Success, string Message)> CreateTenantBranchAsync(
            string branchName,
            string branchAddress,
            string? managerName,
            string? managerPhone,
            string? managerEmail,
            string? managerPassword,
            List<object> staffMembers)
        {
            try
            {
                var res = await _http.PostAsJsonAsync("/api/tenant/branches", new
                {
                    branchName,
                    branchAddress,
                    managerName,
                    managerPhone,
                    managerEmail,
                    managerPassword,
                    staffMembers
                });
                var raw = await res.Content.ReadAsStringAsync();
                return (res.IsSuccessStatusCode, ExtractMessage(raw, res.IsSuccessStatusCode ? "Branch created." : "Failed to create branch."));
            }
            catch (Exception ex) { return (false, ex.Message); }
        }

        // ============================================================
        // SUPER ADMIN BUSINESS INTELLIGENCE
        // ============================================================
        public async Task<JsonElement?> GetSuperAdminBiOverviewAsync()
        {
            try { return await _http.GetFromJsonAsync<JsonElement>("/api/superadmin/bi/overview", JsonOptions); }
            catch { return null; }
        }

        public async Task<JsonElement?> GetSuperAdminBiReportsAsync()
        {
            try { return await _http.GetFromJsonAsync<JsonElement>("/api/superadmin/bi/reports", JsonOptions); }
            catch { return null; }
        }

        public async Task<JsonElement?> GetSuperAdminBiActionsAsync()
        {
            try { return await _http.GetFromJsonAsync<JsonElement>("/api/superadmin/bi/actions", JsonOptions); }
            catch { return null; }
        }

        public async Task<(bool Success, string Message)> ExecuteSuperAdminBiActionAsync(string actionType, int targetId, string? notes = null)
        {
            try
            {
                var res = await _http.PostAsJsonAsync("/api/superadmin/bi/actions/execute", new { actionType, targetId, notes });
                var raw = await res.Content.ReadAsStringAsync();
                return (res.IsSuccessStatusCode, ExtractMessage(raw, res.IsSuccessStatusCode ? "Action executed." : "Failed to execute action."));
            }
            catch (Exception ex) { return (false, ex.Message); }
        }

        public async Task<JsonElement?> GetSuperAdminArchivedItemsAsync(string category = "All")
        {
            try
            {
                var url = string.IsNullOrWhiteSpace(category) || category == "All"
                    ? "/api/superadmin/archive"
                    : $"/api/superadmin/archive?category={Uri.EscapeDataString(category)}";
                return await _http.GetFromJsonAsync<JsonElement>(url, JsonOptions);
            }
            catch { return null; }
        }

        public async Task<(bool Success, string Message)> RestoreSuperAdminArchivedItemAsync(string categoryKey, int recordId)
        {
            try
            {
                var res = await _http.PostAsync($"/api/superadmin/archive/{Uri.EscapeDataString(categoryKey)}/{recordId}/restore", null);
                var raw = await res.Content.ReadAsStringAsync();
                return (res.IsSuccessStatusCode, ExtractMessage(raw, res.IsSuccessStatusCode ? "Record restored." : "Failed to restore record."));
            }
            catch (Exception ex) { return (false, ex.Message); }
        }

        private static string ExtractMessage(string rawBody, string fallback)
        {
            try
            {
                using var doc = JsonDocument.Parse(rawBody);
                if (doc.RootElement.TryGetProperty("message", out var m) && m.ValueKind == JsonValueKind.String)
                    return m.GetString() ?? fallback;
            }
            catch { }
            return string.IsNullOrWhiteSpace(rawBody) ? fallback : rawBody;
        }
    }
}
