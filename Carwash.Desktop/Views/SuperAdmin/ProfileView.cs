using System;
using System.Drawing;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows.Forms;
using Carwash.Desktop.Services;
using Carwash.Desktop.UI;

namespace Carwash.Desktop.Views
{
    [System.ComponentModel.DesignerCategory("Code")]
    public class ProfileView : UserControl
    {
        private readonly ApiClient _api;
        private Label _lblEmail = null!;
        private Label _lblStatus = null!;
        private Label _lblUserId = null!;

        public ProfileView(ApiClient api)
        {
            _api = api;
            InitializeLayout();
        }

        private void InitializeLayout()
        {
            Dock = DockStyle.Fill;
            BackColor = UITheme.SurfaceBg;
            UIComponents.EnableDoubleBuffering(this);

            var host = new Panel { Dock = DockStyle.Fill, Padding = new Padding(22, 0, 22, 22), BackColor = UITheme.SurfaceBg };
            Controls.Add(host);

            var refs = UIComponents.BuildMyAccountView(
                FindForm() ?? new Form(),
                host,
                _api,
                "Super Admin Profile & Security",
                "Platform Owner identity, Master DB binding, and credential management",
                "SuperAdmin (Platform Owner)",
                "Unrestricted platform governance: Tenant provisioning, Plans, Backups, Audit Logs, and Terms.",
                isSuperAdmin: true);

            _lblEmail = refs.EmailLabel;
            _lblStatus = refs.StatusLabel;
            _lblUserId = refs.IdLabel;

            Load += async (s, e) => await LoadProfileAsync();
        }

        public async Task LoadProfileAsync()
        {
            var doc = await _api.GetProfileAsync();
            if (!doc.HasValue) return;

            var email = doc.Value.TryGetProperty("email", out var eVal) ? eVal.GetString() : _api.CurrentUserEmail;
            var userId = doc.Value.TryGetProperty("userId", out var uVal) ? uVal.GetString() : "";
            var status = doc.Value.TryGetProperty("accountStatus", out var sVal) ? sVal.GetString() : "Active";

            _lblEmail.Text = $"Signed-in Email: {email}";
            _lblStatus.Text = $"Account Status: {status} & Verified";
            if (!string.IsNullOrWhiteSpace(userId))
            {
                _lblUserId.Text = $"User ID: {userId}\nAccess Scope: Platform Governance, Subscriptions, Backups & Audit Logs.";
            }
        }
    }
}
