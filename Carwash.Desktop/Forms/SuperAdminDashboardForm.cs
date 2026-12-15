using System;
using System.Drawing;
using System.Windows.Forms;
using Carwash.Desktop.Services;
using Carwash.Desktop.UI;
using Carwash.Desktop.Views;

namespace Carwash.Desktop.Forms
{
    [System.ComponentModel.DesignerCategory("Code")]
    public class SuperAdminDashboardForm : Form
    {
        private readonly ApiClient _api;
        private Panel _sidebar = null!;
        private Panel _mainContent = null!;
        private Button? _activeNavButton;
        private Button _btnTenants = null!;
        private Button _btnSubs = null!;
        private Button _btnEmails = null!;

        // Views (Lazy-loaded)
        private DashboardView? _dashboardView;
        private BusinessIntelligenceView? _biView;
        private TenantsView? _tenantsView;
        private SubscriptionsView? _subscriptionsView;
        private EmailsView? _emailsView;
        private BackupView? _backupView;
        private TermsView? _termsView;
        private AuditLogsView? _auditLogsView;
        private ProfileView? _profileView;

        public SuperAdminDashboardForm(ApiClient api)
        {
            _api = api;
            InitializeLayout();
        }

        private void InitializeLayout()
        {
            Text = "Carwash Services CRM – Super Admin Enterprise Console";
            AutoScaleMode = AutoScaleMode.None;
            UIComponents.ConfigureResponsiveWindow(this);
            BackColor = UITheme.LightBg;
            DoubleBuffered = true;

            // 1. Sidebar Panel (Burgundy with Dark Maroon & Gold accents)
            _sidebar = new Panel
            {
                Dock = DockStyle.Left,
                Width = 286,
                BackColor = UITheme.PrimaryBurgundy
            };
            UIComponents.EnableDoubleBuffering(_sidebar);

            // Sidebar Header / Brand
            var pnlBrand = new Panel
            {
                Dock = DockStyle.Top,
                Height = 92,
                BackColor = UITheme.DarkBurgundy
            };

            var goldAccentBar = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 3,
                BackColor = UITheme.GoldAccent
            };
            pnlBrand.Controls.Add(goldAccentBar);

            var lblBrand = new Label
            {
                Text = "MYCARWASH CRM",
                Font = new Font("Segoe UI", 13.5f, FontStyle.Bold),
                ForeColor = Color.White,
                Location = new Point(18, 16),
                Size = new Size(252, 28),
                AutoEllipsis = true
            };

            var lblSub = new Label
            {
                Text = "SUPER ADMIN ENTERPRISE",
                Font = new Font("Segoe UI", 7.8f, FontStyle.Bold),
                ForeColor = UITheme.GoldAccent,
                Location = new Point(20, 48),
                Size = new Size(252, 20),
                AutoEllipsis = true
            };
            pnlBrand.Controls.Add(lblBrand);
            pnlBrand.Controls.Add(lblSub);
            _sidebar.Controls.Add(pnlBrand);

            // Pinned Bottom User Profile + Sign Out
            var pnlFooter = UIComponents.BuildSidebarFooter(
                _api.CurrentUserEmail ?? "Super Admin",
                "Role: Platform Super Admin",
                () => _ = HandleLogoutAsync(),
                UITheme.DarkBurgundy);
            _sidebar.Controls.Add(pnlFooter);

            // Nav Buttons Container
            var navContainer = new Panel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                Padding = new Padding(0, 4, 0, 12)
            };
            UIComponents.EnableDoubleBuffering(navContainer);

            int btnTop = 6;
            void AddSection(string sectionTitle, bool isGold = false)
            {
                btnTop += 6;
                navContainer.Controls.Add(UIComponents.CreateSidebarSectionHeader(sectionTitle, btnTop, isGold));
                btnTop += 24;
            }

            Button CreateNavButton(string icon, string title, Action onClick)
            {
                var btn = new Button
                {
                    Text = $"  {icon}   {title}",
                    Location = new Point(0, btnTop),
                    Size = new Size(286, 42),
                    FlatStyle = FlatStyle.Flat,
                    BackColor = UITheme.PrimaryBurgundy,
                    ForeColor = Color.White,
                    Font = UITheme.BoldSmallFont,
                    TextAlign = ContentAlignment.MiddleLeft,
                    Cursor = Cursors.Hand,
                    Padding = new Padding(16, 0, 8, 0),
                    UseMnemonic = false
                };
                btn.FlatAppearance.BorderSize = 0;
                btn.FlatAppearance.MouseOverBackColor = UITheme.SidebarHover;
                btn.MouseEnter += (s, e) =>
                {
                    if (_activeNavButton != btn) btn.BackColor = UITheme.SidebarHover;
                };
                btn.MouseLeave += (s, e) =>
                {
                    if (_activeNavButton != btn) btn.BackColor = UITheme.PrimaryBurgundy;
                };
                btn.Paint += (s, e) =>
                {
                    if (_activeNavButton == btn)
                    {
                        using var goldBrush = new SolidBrush(UITheme.GoldAccent);
                        e.Graphics.FillRectangle(goldBrush, 0, 0, 5, btn.Height);
                    }
                };
                btn.Click += (s, e) =>
                {
                    SetActiveNav(btn);
                    onClick();
                };
                btnTop += 43;
                navContainer.Controls.Add(btn);
                return btn;
            }

            AddSection("Overview");
            var btnDash = CreateNavButton("▣", "Dashboard", () => ShowView(GetDashboardView()));
            CreateNavButton("📊", "Business Intelligence", () => { var v = GetBiView(); ShowView(v); _ = v.RefreshAllAsync(); });

            AddSection("Tenants & Billing");
            _btnTenants = CreateNavButton("🏢", "Manage Tenants", () => NavigateToTenants());
            _btnSubs = CreateNavButton("💳", "Subscription Management", () => NavigateToSubscriptions());
            _btnEmails = CreateNavButton("✉", "Tenant Mailbox & Emails", () => NavigateToEmails());

            AddSection("Governance & Recovery");
            CreateNavButton("💾", "Backup & Restore", () => ShowView(GetBackupView()));
            CreateNavButton("📄", "Terms & Conditions", () => ShowView(GetTermsView()));
            CreateNavButton("🛡", "Security Audit Logs", () => ShowView(GetAuditLogsView()));

            AddSection("Account");
            CreateNavButton("👤", "My Account", () => ShowView(GetProfileView()));

            navContainer.AutoScrollMinSize = new Size(0, btnTop + 16);
            UIComponents.SyncSidebarButtonWidths(navContainer);

            _sidebar.Controls.Add(navContainer);
            _sidebar.Controls.SetChildIndex(navContainer, 0);
            _sidebar.Controls.SetChildIndex(pnlFooter, 1);
            _sidebar.Controls.SetChildIndex(pnlBrand, 2);
            navContainer.BringToFront();
            Controls.Add(_sidebar);

            // 2. Main Content Area
            _mainContent = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = UITheme.SurfaceBg,
                AutoScroll = false
            };
            UIComponents.EnableDoubleBuffering(_mainContent);
            Controls.Add(_mainContent);
            _mainContent.BringToFront();

            // Default View: Dashboard
            SetActiveNav(btnDash);
            ShowView(GetDashboardView());
        }

        private void SetActiveNav(Button btn)
        {
            if (_activeNavButton != null)
            {
                _activeNavButton.BackColor = UITheme.PrimaryBurgundy;
                _activeNavButton.ForeColor = Color.White;
            }
            _activeNavButton = btn;
            _activeNavButton.BackColor = UITheme.SidebarActive;
            _activeNavButton.ForeColor = UITheme.GoldAccent;
        }

        private void ShowView(UserControl view)
        {
            _mainContent.Controls.Clear();
            view.Dock = DockStyle.Fill;
            _mainContent.Controls.Add(view);
        }

        public void NavigateToTenants()
        {
            SetActiveNav(_btnTenants);
            var v = GetTenantsView();
            ShowView(v);
            _ = v.LoadTenantsAsync();
        }

        public void NavigateToSubscriptions()
        {
            SetActiveNav(_btnSubs);
            var v = GetSubscriptionsView();
            ShowView(v);
            _ = v.LoadAllAsync();
        }

        public void NavigateToEmails(string? initialFolder = null)
        {
            SetActiveNav(_btnEmails);
            var v = GetEmailsView();
            ShowView(v);
            if (!string.IsNullOrWhiteSpace(initialFolder))
            {
                v.SetFolderFilter(initialFolder);
            }
            _ = v.LoadEmailsAsync();
        }

        private DashboardView GetDashboardView() => _dashboardView ??= new DashboardView(
            _api,
            onOpenTenants: NavigateToTenants,
            onOpenSubscriptions: NavigateToSubscriptions,
            onOpenMailbox: () => NavigateToEmails("Inbox"));
        private BusinessIntelligenceView GetBiView() => _biView ??= new BusinessIntelligenceView(_api);
        private TenantsView GetTenantsView() => _tenantsView ??= new TenantsView(_api);
        private SubscriptionsView GetSubscriptionsView() => _subscriptionsView ??= new SubscriptionsView(_api);
        private EmailsView GetEmailsView() => _emailsView ??= new EmailsView(_api);
        private BackupView GetBackupView() => _backupView ??= new BackupView(_api);
        private TermsView GetTermsView() => _termsView ??= new TermsView(_api);
        private AuditLogsView GetAuditLogsView() => _auditLogsView ??= new AuditLogsView(_api);
        private ProfileView GetProfileView() => _profileView ??= new ProfileView(_api);

        private async Task HandleLogoutAsync()
        {
            var confirm = MessageBox.Show(this, "Are you sure you want to log out of the Super Admin console?", "Confirm Logout", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (confirm != DialogResult.Yes) return;

            await _api.LogoutAsync();
            Close();
        }
    }
}
