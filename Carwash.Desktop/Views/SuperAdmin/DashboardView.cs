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
    public class DashboardView : UserControl
    {
        private readonly ApiClient _api;
        private readonly Action? _onOpenTenants;
        private readonly Action? _onOpenSubscriptions;
        private readonly Action? _onOpenMailbox;
        private TableLayoutPanel _kpiGrid = null!;
        private Panel _segBarHost = null!;
        private TabControl _tabDetails = null!;
        private DataGridView _gridAudit = null!;
        private DataGridView _gridRecentTenants = null!;
        private DataGridView _gridRecentPayments = null!;
        private DataGridView _gridExpiring = null!;
        private Label _lblStatus = null!;
        private Button _btnRefresh = null!;

        public DashboardView(
            ApiClient api,
            Action? onOpenTenants = null,
            Action? onOpenSubscriptions = null,
            Action? onOpenMailbox = null)
        {
            _api = api;
            _onOpenTenants = onOpenTenants;
            _onOpenSubscriptions = onOpenSubscriptions;
            _onOpenMailbox = onOpenMailbox;
            InitializeLayout();
        }

        private void InitializeLayout()
        {
            Dock = DockStyle.Fill;
            BackColor = UITheme.SurfaceBg;
            UIComponents.EnableDoubleBuffering(this);

            // 1. Top Header Bar
            var rightActions = new FlowLayoutPanel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                WrapContents = false,
                BackColor = UITheme.CardBg,
                Padding = Padding.Empty,
                Margin = Padding.Empty
            };

            _lblStatus = new Label
            {
                Text = "Platform: Checking...",
                Font = UITheme.BadgeFont,
                ForeColor = UITheme.SuccessGreen,
                BackColor = UITheme.SuccessSoft,
                AutoSize = true,
                Padding = new Padding(10, 6, 10, 6),
                Margin = new Padding(0, 5, 12, 0),
                UseMnemonic = false
            };

            _btnRefresh = UIComponents.CreateRoundedButton("↻ Refresh Metrics", UITheme.PrimaryBurgundy, Color.White, 160, 36);
            _btnRefresh.Margin = Padding.Empty;
            _btnRefresh.Click += async (s, e) => await LoadDataAsync();
            rightActions.Controls.AddRange(new Control[] { _lblStatus, _btnRefresh });

            var topPanel = UIComponents.CreatePageHeader(
                "Platform Dashboard & Analytics",
                "Master CRM Platform-Level Monitoring & System Metrics",
                "▣",
                rightActions);

            // 2. Scrollable Workspace (KPI Cards + Plan Distribution + Tabbed Stream)
            var scrollHost = new Panel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                BackColor = UITheme.SurfaceBg,
                Padding = new Padding(22, 10, 22, 20)
            };

            var tlpLayout = new TableLayoutPanel
            {
                Location = new Point(22, 10),
                Size = new Size(980, 620),
                ColumnCount = 1,
                RowCount = 3,
                BackColor = UITheme.SurfaceBg,
                Margin = new Padding(0),
                Padding = new Padding(0)
            };
            tlpLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            tlpLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 138f));
            tlpLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 112f));
            tlpLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            _kpiGrid = UIComponents.CreateKpiGrid(5, 106);
            _kpiGrid.Dock = DockStyle.Fill;
            _kpiGrid.Margin = new Padding(0, 0, 0, 6);

            _segBarHost = new Panel { Dock = DockStyle.Fill, BackColor = UITheme.SurfaceBg, Margin = new Padding(0, 0, 0, 8) };

            _tabDetails = new TabControl
            {
                Dock = DockStyle.Fill,
                Font = UITheme.BoldSmallFont,
                Padding = new Point(14, 6),
                Margin = new Padding(0)
            };

            // Tab 1: Audit Activity Stream
            var tabAudit = new TabPage("Platform Audit Stream");
            _gridAudit = CreateStyledGrid();
            _gridAudit.Columns.Add("Time", "Timestamp (UTC)");
            _gridAudit.Columns.Add("User", "User Email");
            _gridAudit.Columns.Add("Action", "Action");
            _gridAudit.Columns.Add("Result", "Result");
            _gridAudit.Columns.Add("Details", "Details");
            tabAudit.Controls.Add(_gridAudit);
            _tabDetails.TabPages.Add(tabAudit);

            // Tab 2: Recent Tenants
            var tabTenants = new TabPage("Recent Tenant Registrations");
            _gridRecentTenants = CreateStyledGrid();
            _gridRecentTenants.Columns.Add("ID", "Tenant ID");
            _gridRecentTenants.Columns.Add("Code", "Company Code");
            _gridRecentTenants.Columns.Add("Name", "Company Name");
            _gridRecentTenants.Columns.Add("Type", "Company Type");
            _gridRecentTenants.Columns.Add("Date", "Registration Date");
            tabTenants.Controls.Add(_gridRecentTenants);
            _tabDetails.TabPages.Add(tabTenants);

            // Tab 3: Recent Subscription Payments
            var tabPayments = new TabPage("Recent Subscription Payments");
            _gridRecentPayments = CreateStyledGrid();
            _gridRecentPayments.Columns.Add("ID", "Payment ID");
            _gridRecentPayments.Columns.Add("Tenant", "Tenant Company");
            _gridRecentPayments.Columns.Add("Amount", "Amount (PHP)");
            _gridRecentPayments.Columns.Add("Status", "Status");
            _gridRecentPayments.Columns.Add("Date", "Payment Date");
            _gridRecentPayments.Columns.Add("Ref", "Reference No.");
            tabPayments.Controls.Add(_gridRecentPayments);
            _tabDetails.TabPages.Add(tabPayments);

            // Tab 4: Upcoming Expirations
            var tabExpiring = new TabPage("Upcoming Expirations");
            _gridExpiring = CreateStyledGrid();
            _gridExpiring.Columns.Add("ID", "Sub ID");
            _gridExpiring.Columns.Add("Tenant", "Tenant Company");
            _gridExpiring.Columns.Add("Plan", "Subscription Plan");
            _gridExpiring.Columns.Add("EndDate", "Expiration Date");
            _gridExpiring.Columns.Add("DaysLeft", "Days Remaining");
            tabExpiring.Controls.Add(_gridExpiring);
            _tabDetails.TabPages.Add(tabExpiring);

            tlpLayout.Controls.Add(_kpiGrid, 0, 0);
            tlpLayout.Controls.Add(_segBarHost, 0, 1);
            tlpLayout.Controls.Add(_tabDetails, 0, 2);
            scrollHost.Controls.Add(tlpLayout);

            void ResizeDashboardContent()
            {
                int w = Math.Max(820, scrollHost.ClientSize.Width - 44);
                int h = Math.Max(600, scrollHost.ClientSize.Height - 30);
                tlpLayout.Size = new Size(w, h);
                scrollHost.AutoScrollMinSize = new Size(864, 630);
            }
            scrollHost.Resize += (s, e) => ResizeDashboardContent();
            ResizeDashboardContent();

            Controls.Add(scrollHost);
            Controls.Add(topPanel);
            Controls.SetChildIndex(scrollHost, 0);
            Controls.SetChildIndex(topPanel, 1);

            Load += async (s, e) => await LoadDataAsync();
        }

        private DataGridView CreateStyledGrid() => UIComponents.CreateModernGrid("No platform records yet.");

        public async Task LoadDataAsync()
        {
            _btnRefresh.Enabled = false;
            var doc = await _api.GetDashboardAsync();
            _btnRefresh.Enabled = true;

            if (!doc.HasValue)
            {
                _lblStatus.Text = "Platform: API Offline";
                _lblStatus.ForeColor = UITheme.DangerRed;
                _lblStatus.BackColor = UITheme.DangerSoft;
                return;
            }

            var root = doc.Value;
            var status = root.TryGetProperty("platformStatus", out var pStat) ? pStat.GetString() : "Operational";
            _lblStatus.Text = $"● Platform: {status}";
            _lblStatus.ForeColor = status == "Operational" ? UITheme.SuccessGreen : UITheme.WarningAmber;
            _lblStatus.BackColor = status == "Operational" ? UITheme.SuccessSoft : UITheme.WarningSoft;

            _kpiGrid.Controls.Clear();
            _segBarHost.Controls.Clear();

            int totalTenants = root.TryGetProperty("totalTenants", out var tt) ? tt.GetInt32() : 0;
            int activeTenants = root.TryGetProperty("activeTenants", out var at) ? at.GetInt32() : 0;
            int inactiveTenants = root.TryGetProperty("inactiveTenants", out var it) ? it.GetInt32() : 0;
            int totalSubs = root.TryGetProperty("totalSubscriptions", out var ts) ? ts.GetInt32() : 0;
            int activeSubs = root.TryGetProperty("activeSubscriptions", out var asub) ? asub.GetInt32() : 0;
            decimal totalRevenue = root.TryGetProperty("totalSubscriptionRevenue", out var tr) ? tr.GetDecimal() : 0m;
            int pendingPayments = root.TryGetProperty("pendingPayments", out var pp) ? pp.GetInt32() : 0;
            int upcomingExpirations = root.TryGetProperty("upcomingSubscriptionExpirations", out var ue) ? ue.GetInt32() : 0;
            int expiredSubs = root.TryGetProperty("expiredSubscriptions", out var es) ? es.GetInt32() : 0;
            int basicCount = root.TryGetProperty("basicPlansCount", out var bc) ? bc.GetInt32() : 0;
            int platCount = root.TryGetProperty("platinumPlansCount", out var plc) ? plc.GetInt32() : 0;
            int goldCount = root.TryGetProperty("goldPlansCount", out var gc) ? gc.GetInt32() : 0;
            int totalInquiries = root.TryGetProperty("totalTenantInquiries", out var tiq) ? tiq.GetInt32() : 0;
            int unreadEmails = root.TryGetProperty("unreadTenantEmails", out var uem) ? uem.GetInt32() : 0;

            _kpiGrid.Controls.Add(UIComponents.CreateKpiCard("Registered Tenants", totalTenants.ToString(), $"{activeTenants} Active • {inactiveTenants} Inactive", UITheme.PrimaryBurgundy, "🏢", _onOpenTenants), 0, 0);
            _kpiGrid.Controls.Add(UIComponents.CreateKpiCard("Active Subscriptions", $"{activeSubs}/{totalSubs}", $"{upcomingExpirations} Expiring Soon • {expiredSubs} Expired", UITheme.InfoBlue, "💳", _onOpenSubscriptions), 1, 0);
            _kpiGrid.Controls.Add(UIComponents.CreateKpiCard("Subscription Revenue", $"₱{totalRevenue:N2}", "Confirmed collected MRR", UITheme.SuccessGreen, "₱", _onOpenSubscriptions), 2, 0);
            _kpiGrid.Controls.Add(UIComponents.CreateKpiCard("Pending & Expiring", (pendingPayments + upcomingExpirations).ToString(), $"{pendingPayments} pending • {upcomingExpirations} expiring", (pendingPayments + upcomingExpirations) > 0 ? UITheme.WarningAmber : UITheme.DarkBurgundy, "🔔", _onOpenSubscriptions), 3, 0);
            _kpiGrid.Controls.Add(UIComponents.CreateKpiCard("Tenant Mailbox", unreadEmails > 0 ? $"{unreadEmails} Unread" : $"{totalInquiries} Mail", $"{totalInquiries} tenant inquiries received", unreadEmails > 0 ? UITheme.WarningAmber : UITheme.PrimaryBurgundy, "✉", _onOpenMailbox), 4, 0);

            _segBarHost.Controls.Add(UIComponents.CreateSegmentedBar("Tenant Subscription Plan Distribution", new System.Collections.Generic.List<(string, int, Color)>
            {
                ("Basic Plan", basicCount, UITheme.InfoBlue),
                ("Platinum Plan", platCount, UITheme.GoldAccent),
                ("Gold Multi-Branch", goldCount, UITheme.PrimaryBurgundy)
            }));

            // Populate Tab 1: Audit Activity Stream
            _gridAudit.Rows.Clear();
            if (root.TryGetProperty("recentActivities", out var actArray) && actArray.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in actArray.EnumerateArray())
                {
                    var time = item.TryGetProperty("timestampUtc", out var t) ? t.GetString() : "";
                    var user = item.TryGetProperty("userEmail", out var u) ? u.GetString() : "";
                    var action = item.TryGetProperty("action", out var a) ? a.GetString() : "";
                    var result = item.TryGetProperty("result", out var r) ? r.GetString() : "";
                    var details = item.TryGetProperty("details", out var d) ? d.GetString() : "";
                    _gridAudit.Rows.Add(time ?? "", user ?? "", action ?? "", result ?? "", details ?? "");
                }
            }

            // Populate Tab 2: Recent Tenant Registrations
            _gridRecentTenants.Rows.Clear();
            if (root.TryGetProperty("recentTenants", out var rTenants) && rTenants.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in rTenants.EnumerateArray())
                {
                    var id = item.TryGetProperty("companyId", out var cid) ? cid.GetInt32() : 0;
                    var code = (item.TryGetProperty("companyCode", out var cc) ? cc.GetString() : null) ?? "";
                    var name = (item.TryGetProperty("companyName", out var cn) ? cn.GetString() : null) ?? "";
                    var type = (item.TryGetProperty("companyType", out var ct) ? ct.GetString() : null) ?? "";
                    var date = (item.TryGetProperty("createdAt", out var cd) ? cd.GetString() : null) ?? "";
                    _gridRecentTenants.Rows.Add(id, code, name, type, date);
                }
            }

            // Populate Tab 3: Recent Subscription Payments
            _gridRecentPayments.Rows.Clear();
            if (root.TryGetProperty("recentPayments", out var rPayments) && rPayments.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in rPayments.EnumerateArray())
                {
                    var id = item.TryGetProperty("paymentId", out var pid) ? pid.GetInt32() : 0;
                    var comp = (item.TryGetProperty("companyName", out var cname) ? cname.GetString() : null) ?? "";
                    var amt = item.TryGetProperty("amount", out var am) ? am.GetDecimal() : 0m;
                    var st = (item.TryGetProperty("paymentStatus", out var pst) ? pst.GetString() : null) ?? "";
                    var dt = (item.TryGetProperty("paymentDate", out var pdt) ? pdt.GetString() : null) ?? "";
                    var rf = (item.TryGetProperty("referenceNumber", out var prf) ? prf.GetString() : null) ?? "";
                    _gridRecentPayments.Rows.Add(id, comp, $"₱{amt:N2}", st, dt, rf);
                }
            }

            // Populate Tab 4: Upcoming Expirations
            _gridExpiring.Rows.Clear();
            if (root.TryGetProperty("expiringSubscriptionsList", out var rExp) && rExp.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in rExp.EnumerateArray())
                {
                    var id = item.TryGetProperty("subscriptionId", out var sid) ? sid.GetInt32() : 0;
                    var comp = (item.TryGetProperty("companyName", out var cname) ? cname.GetString() : null) ?? "";
                    var pl = (item.TryGetProperty("planName", out var pln) ? pln.GetString() : null) ?? "";
                    var ed = (item.TryGetProperty("endDate", out var ped) ? ped.GetString() : null) ?? "";
                    var rem = item.TryGetProperty("daysRemaining", out var drem) ? drem.GetInt32() : 0;
                    _gridExpiring.Rows.Add(id, comp, pl, ed, $"{rem} days");
                }
            }
        }
    }
}
