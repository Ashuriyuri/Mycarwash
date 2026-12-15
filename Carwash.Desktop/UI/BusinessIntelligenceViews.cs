using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows.Forms;
using Carwash.Desktop.Services;

namespace Carwash.Desktop.UI
{
    public static class PlatinumBiViews
    {
        private static Panel BuildHeader(ApiClient api, string title, string subtitle, string iconGlyph, Control? actionBtn = null)
            => UIComponents.CreatePageHeader(title, subtitle, iconGlyph, actionBtn, api.IsGoldPlan ? "★ GOLD BI" : "★ PLATINUM BI", isGoldBadge: true);

        private static void ArrangeThreePanels(Panel container, Control topPanel, Control subTopPanel, Control fillPanel)
        {
            if (container.IsDisposed || !container.Controls.Contains(topPanel))
            {
                if (container.Controls.Contains(fillPanel)) container.Controls.Remove(fillPanel);
                if (container.Controls.Contains(subTopPanel)) container.Controls.Remove(subTopPanel);
                return;
            }

            if (container.Controls.Contains(fillPanel)) container.Controls.SetChildIndex(fillPanel, 0);
            if (container.Controls.Contains(subTopPanel)) container.Controls.SetChildIndex(subTopPanel, 1);
            container.Controls.SetChildIndex(topPanel, container.Controls.Count - 1);
        }

        private static void ArrangeCategoryChildren(Panel host, Control? topCtrl, Control fillCtrl)
        {
            if (host.IsDisposed || !host.Controls.Contains(fillCtrl)) return;
            host.Controls.SetChildIndex(fillCtrl, 0);
            if (topCtrl != null && host.Controls.Contains(topCtrl))
            {
                host.Controls.SetChildIndex(topCtrl, 1);
            }
        }

        private static DataGridView CreateStyledGrid(string emptyMessage = "No records found.")
            => UIComponents.CreateModernGrid(emptyMessage);

        // =====================================================================
        // UNIFIED CATEGORIZED MODULE: BUSINESS INTELLIGENCE HUB
        // =====================================================================
        public static async Task ShowBusinessIntelligenceHubAsync(
            Form owner,
            Panel contentPanel,
            ApiClient api,
            bool canManage = true,
            string initialCategory = "KPI Dashboard")
        {
            contentPanel.Controls.Clear();

            var btnRefresh = UIComponents.CreateRoundedButton("↻ Refresh Category", UITheme.PrimaryBurgundy, Color.White, 162, 36);
            string biSubtitle = api.IsGoldPlan
                ? "Gold Multi-Branch Analytics (All Platinum BI Features + Multi-Branch) • KPI Dashboard, Six Significant Graphs, BI Reports, BI Actions & Customer Retentions"
                : "Categorized Platinum Analytics • KPI Dashboard, Six Significant Graphs, BI Reports, BI Actions & Customer Retentions";
            var topPanel = BuildHeader(
                api,
                "Business Intelligence",
                biSubtitle,
                "📊",
                btnRefresh);
            contentPanel.Controls.Add(topPanel);

            // Category Switcher Bar + Gold Multi-Branch Selector
            var catBar = new Panel
            {
                Dock = DockStyle.Top,
                Height = 56,
                BackColor = UITheme.CardBg,
                Padding = new Padding(16, 10, 16, 10)
            };
            UIComponents.EnableDoubleBuffering(catBar);
            catBar.Controls.Add(new Panel { Dock = DockStyle.Bottom, Height = 1, BackColor = UITheme.SoftBorder });

            bool isTenantAdmin = string.Equals(api.CurrentUserRole, "TenantAdmin", StringComparison.OrdinalIgnoreCase)
                || string.Equals(api.CurrentUserRole, "Admin", StringComparison.OrdinalIgnoreCase);

            int? activeBranchId = null;
            var hubBranchIds = new List<int?> { null };
            ComboBox? cmbHubBranch = null;
            Label? lblHubBr = null;
            Label? lblLockedBranch = null;

            if (api.IsGoldPlan && isTenantAdmin)
            {
                lblHubBr = new Label
                {
                    Text = "🏢 Branch:",
                    AutoSize = true,
                    Font = UITheme.BoldSmallFont,
                    ForeColor = UITheme.PrimaryBurgundy,
                    UseMnemonic = false
                };
                cmbHubBranch = new ComboBox
                {
                    Size = new Size(195, 28),
                    DropDownStyle = ComboBoxStyle.DropDownList,
                    Font = UITheme.BodyFont
                };
                cmbHubBranch.Items.Add("All Branches");
                var branchesEl = await api.GetTenantBranchesAsync();
                if (branchesEl.HasValue && branchesEl.Value.ValueKind == JsonValueKind.Array)
                {
                    foreach (var br in branchesEl.Value.EnumerateArray())
                    {
                        int bid = br.TryGetProperty("branchId", out var bip) ? bip.GetInt32() : 0;
                        string bname = br.TryGetProperty("branchName", out var bnp) ? bnp.GetString() ?? "" : "";
                        if (bid > 0 && !string.IsNullOrWhiteSpace(bname))
                        {
                            cmbHubBranch.Items.Add(bname);
                            hubBranchIds.Add(bid);
                        }
                    }
                }
                cmbHubBranch.SelectedIndex = 0;
            }
            else if (api.IsGoldPlan && !string.IsNullOrWhiteSpace(api.CurrentUserBranchName))
            {
                lblLockedBranch = new Label
                {
                    Text = $"🏢 {api.CurrentUserBranchName}",
                    AutoSize = true,
                    Font = UITheme.BoldSmallFont,
                    ForeColor = Color.FromArgb(145, 95, 0),
                    BackColor = UITheme.GoldPillBg,
                    Padding = new Padding(10, 6, 10, 6),
                    UseMnemonic = false
                };
            }

            contentPanel.Controls.Add(catBar);

            // Category Body Host
            var categoryHost = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = UITheme.SurfaceBg,
                Padding = new Padding(0, 8, 0, 0)
            };
            UIComponents.EnableDoubleBuffering(categoryHost);
            contentPanel.Controls.Add(categoryHost);
            ArrangeThreePanels(contentPanel, topPanel, catBar, categoryHost);

            var categories = canManage
                ? new[]
                {
                    (Key: "KPI Dashboard", Label: "📊  KPI Dashboard", Width: 150),
                    (Key: "Six Significant Graphs", Label: "📈  Six Significant Graphs", Width: 185),
                    (Key: "BI Reports", Label: "📑  BI Reports", Width: 130),
                    (Key: "BI Actions", Label: "⚡  BI Actions", Width: 130),
                    (Key: "Customer Retentions", Label: "🛡  Customer Retentions", Width: 180)
                }
                : new[]
                {
                    (Key: "KPI Dashboard", Label: "📊  KPI Dashboard", Width: 155),
                    (Key: "Customer Retentions", Label: "🛡  Customer Retentions", Width: 185)
                };

            string activeCategory = categories.Any(c => c.Key.Equals(initialCategory, StringComparison.OrdinalIgnoreCase))
                ? categories.First(c => c.Key.Equals(initialCategory, StringComparison.OrdinalIgnoreCase)).Key
                : categories[0].Key;

            int renderVersion = 0;
            var catButtons = new Dictionary<string, Button>(StringComparer.OrdinalIgnoreCase);

            void SwitchToCategory(string targetKey)
            {
                if (!catButtons.ContainsKey(targetKey)) return;
                if (string.Equals(activeCategory, targetKey, StringComparison.OrdinalIgnoreCase)) return;
                activeCategory = targetKey;
                foreach (var b in catButtons.Values) b.Invalidate();
                _ = RenderActiveCategoryAsync();
            }

            async Task RenderActiveCategoryAsync()
            {
                int myVer = ++renderVersion;
                if (categoryHost.IsDisposed || !contentPanel.Controls.Contains(topPanel)) return;

                categoryHost.SuspendLayout();
                categoryHost.Controls.Clear();
                categoryHost.ResumeLayout();

                switch (activeCategory)
                {
                    case "Six Significant Graphs":
                        await RenderSixGraphsCategoryAsync(categoryHost, api, () => myVer != renderVersion || !contentPanel.Controls.Contains(topPanel), activeBranchId);
                        break;
                    case "BI Reports":
                        await RenderBiReportsCategoryAsync(owner, categoryHost, api, () => myVer != renderVersion || !contentPanel.Controls.Contains(topPanel), activeBranchId);
                        break;
                    case "BI Actions":
                        await RenderBiActionsCategoryAsync(owner, categoryHost, api, () => myVer != renderVersion || !contentPanel.Controls.Contains(topPanel));
                        break;
                    case "Customer Retentions":
                        await RenderCustomerRetentionsCategoryAsync(owner, categoryHost, api, canManage, () => myVer != renderVersion || !contentPanel.Controls.Contains(topPanel), activeBranchId);
                        break;
                    default:
                        await RenderKpiCategoryAsync(categoryHost, api, () => myVer != renderVersion || !contentPanel.Controls.Contains(topPanel), SwitchToCategory, activeBranchId);
                        break;
                }
            }

            if (cmbHubBranch != null)
            {
                cmbHubBranch.SelectedIndexChanged += (s, e) =>
                {
                    activeBranchId = (cmbHubBranch.SelectedIndex >= 0 && cmbHubBranch.SelectedIndex < hubBranchIds.Count)
                        ? hubBranchIds[cmbHubBranch.SelectedIndex]
                        : null;
                    _ = RenderActiveCategoryAsync();
                };
            }

            foreach (var cat in categories)
            {
                var key = cat.Key;
                bool hovered = false;
                int tabW = Math.Max(cat.Width, TextRenderer.MeasureText(cat.Label, UITheme.BoldSmallFont).Width + 30);
                var btn = new Button
                {
                    Text = cat.Label,
                    Size = new Size(tabW, 36),
                    Margin = new Padding(0, 0, 8, 0),
                    FlatStyle = FlatStyle.Flat,
                    BackColor = UITheme.CardBg,
                    ForeColor = UITheme.TextDark,
                    Font = UITheme.BoldSmallFont,
                    Cursor = Cursors.Hand,
                    UseMnemonic = false
                };
                btn.FlatAppearance.BorderSize = 0;
                btn.MouseEnter += (s, e) => { hovered = true; btn.Invalidate(); };
                btn.MouseLeave += (s, e) => { hovered = false; btn.Invalidate(); };
                btn.Paint += (s, e) =>
                {
                    var g = e.Graphics;
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.Clear(UITheme.CardBg);

                    bool isActive = string.Equals(activeCategory, key, StringComparison.OrdinalIgnoreCase);
                    var rect = new Rectangle(0, 0, btn.Width - 1, btn.Height - 1);
                    using var path = UIComponents.GetRoundedRect(rect, 8);

                    Color fill = isActive
                        ? UITheme.PrimaryBurgundy
                        : (hovered ? UITheme.MutedRose : Color.FromArgb(246, 243, 244));

                    using (var br = new SolidBrush(fill))
                    {
                        g.FillPath(br, path);
                    }

                    if (!isActive)
                    {
                        using var pen = new Pen(UITheme.BorderColor, 1f);
                        g.DrawPath(pen, path);
                    }
                    else
                    {
                        using var goldBr = new SolidBrush(UITheme.GoldAccent);
                        g.FillRectangle(goldBr, 12, btn.Height - 4, btn.Width - 24, 3);
                    }

                    TextRenderer.DrawText(
                        g,
                        btn.Text,
                        btn.Font,
                        rect,
                        isActive ? Color.White : UITheme.PrimaryBurgundy,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                };

                btn.Click += async (s, e) =>
                {
                    if (string.Equals(activeCategory, key, StringComparison.OrdinalIgnoreCase)) return;
                    activeCategory = key;
                    foreach (var b in catButtons.Values) b.Invalidate();
                    await RenderActiveCategoryAsync();
                };

                catButtons[key] = btn;
                catBar.Controls.Add(btn);
            }

            if (lblHubBr != null && cmbHubBranch != null)
            {
                catBar.Controls.Add(lblHubBr);
                catBar.Controls.Add(cmbHubBranch);
            }
            else if (lblLockedBranch != null)
            {
                catBar.Controls.Add(lblLockedBranch);
            }

            UIComponents.ApplyDynamicFilterLayout(catBar, leftPad: 16, gap: 8);

            btnRefresh.Click += async (s, e) => await RenderActiveCategoryAsync();
            await RenderActiveCategoryAsync();
        }

        // Backwards-compatible category wrappers
        public static Task ShowKpiDashboardAsync(Form owner, Panel contentPanel, ApiClient api)
            => ShowBusinessIntelligenceHubAsync(owner, contentPanel, api, canManage: true, initialCategory: "KPI Dashboard");

        public static Task ShowSixSignificantGraphsAsync(Form owner, Panel contentPanel, ApiClient api)
            => ShowBusinessIntelligenceHubAsync(owner, contentPanel, api, canManage: true, initialCategory: "Six Significant Graphs");

        public static Task ShowBiReportsAsync(Form owner, Panel contentPanel, ApiClient api)
            => ShowBusinessIntelligenceHubAsync(owner, contentPanel, api, canManage: true, initialCategory: "BI Reports");

        public static Task ShowBiActionsAsync(Form owner, Panel contentPanel, ApiClient api)
            => ShowBusinessIntelligenceHubAsync(owner, contentPanel, api, canManage: true, initialCategory: "BI Actions");

        public static Task ShowCustomerRetentionsAsync(Form owner, Panel contentPanel, ApiClient api, bool canManage)
            => ShowBusinessIntelligenceHubAsync(owner, contentPanel, api, canManage: canManage, initialCategory: "Customer Retentions");

        // =====================================================================
        // CATEGORY 1: KPI DASHBOARD
        // =====================================================================
        private static async Task RenderKpiCategoryAsync(Panel host, ApiClient api, Func<bool> isStale, Action<string>? onNavigateCategory = null, int? branchId = null)
        {
            var subTop = new Panel { Dock = DockStyle.Top, Height = 278, BackColor = UITheme.SurfaceBg, Padding = new Padding(0, 4, 0, 8) };
            var kpiGrid = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 4,
                RowCount = 2,
                BackColor = Color.Transparent
            };
            for (int c = 0; c < 4; c++) kpiGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25f));
            kpiGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 50f));
            kpiGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 50f));
            subTop.Controls.Add(kpiGrid);
            host.Controls.Add(subTop);

            var grid = CreateStyledGrid("No KPI benchmark data available yet.");
            grid.Columns.Add("Metric", "KPI Metric");
            grid.Columns.Add("Category", "Pillar");
            grid.Columns.Add("Actual", "Current Performance");
            grid.Columns.Add("Target", "Platinum Target");
            grid.Columns.Add("Progress", "Goal Attainment");
            grid.Columns.Add("Status", "Health Status");
            grid.Columns["Metric"]!.FillWeight = 160;

            var cardScorecard = UIComponents.CreateSectionCard(
                "Executive KPI Benchmark Scorecard",
                "Live comparison of tenant operations against Platinum service & retention benchmarks",
                grid,
                UITheme.GoldAccent);
            host.Controls.Add(cardScorecard);
            ArrangeCategoryChildren(host, subTop, cardScorecard);

            var doc = await api.GetBiKpisAsync(branchId);
            if (isStale() || grid.IsDisposed || host.IsDisposed) return;

            kpiGrid.Controls.Clear();
            grid.Rows.Clear();

            if (!doc.HasValue)
            {
                kpiGrid.Controls.Add(api.IsPlatinumPlan
                    ? UIComponents.CreateKpiCard("BI Data Unavailable", "Connection Error", "Could not load BI KPIs from tenant database. Check Tenant 3 DB connection.", UITheme.WarningAmber, "⚠")
                    : UIComponents.CreateKpiCard("Access Notice", "Platinum / Gold Only", "Requires Platinum or Gold Plan for BI", UITheme.WarningAmber, "🔒"), 0, 0);
                return;
            }

            var r = doc.Value;
            decimal totalRev = r.TryGetProperty("totalRevenue", out var tr) ? tr.GetDecimal() : 0m;
            decimal monthlyRev = r.TryGetProperty("monthlyRevenue", out var mr) ? mr.GetDecimal() : 0m;
            decimal avgTicket = r.TryGetProperty("avgTicketValue", out var at) ? at.GetDecimal() : 0m;
            double completionRate = r.TryGetProperty("completionRatePercent", out var cr) ? cr.GetDouble() : 0;
            int compBookings = r.TryGetProperty("completedBookings", out var cb) ? cb.GetInt32() : 0;
            int totalBookings = r.TryGetProperty("totalBookings", out var tb) ? tb.GetInt32() : 0;
            double retentionRate = r.TryGetProperty("retentionRatePercent", out var rr) ? rr.GetDouble() : 0;
            int repeatCust = r.TryGetProperty("repeatCustomers", out var rc) ? rc.GetInt32() : 0;
            int totalCust = r.TryGetProperty("totalCustomers", out var tc) ? tc.GetInt32() : 0;
            double leadConv = r.TryGetProperty("leadConversionRatePercent", out var lc) ? lc.GetDouble() : 0;
            int convLeads = r.TryGetProperty("convertedLeads", out var cl) ? cl.GetInt32() : 0;
            int totalLeads = r.TryGetProperty("totalLeads", out var tl) ? tl.GetInt32() : 0;
            double avgRating = r.TryGetProperty("avgRating", out var ar) ? ar.GetDouble() : 5.0;
            double posPct = r.TryGetProperty("positiveFeedbackPercent", out var pf) ? pf.GetDouble() : 100.0;
            double promoUtil = r.TryGetProperty("promoUtilizationRatePercent", out var pu) ? pu.GetDouble() : 0;
            int activePromos = r.TryGetProperty("activePromotions", out var ap) ? ap.GetInt32() : 0;
            int pendingFUs = r.TryGetProperty("pendingFollowUps", out var pfu) ? pfu.GetInt32() : 0;
            int completedFUs = r.TryGetProperty("completedFollowUps", out var cfu) ? cfu.GetInt32() : 0;

            kpiGrid.Controls.Add(UIComponents.CreateKpiCard("Completed Revenue", $"₱{totalRev:N0}", $"Last 30d: ₱{monthlyRev:N0} (Click for graphs)", UITheme.SuccessGreen, "₱", () => onNavigateCategory?.Invoke("Six Significant Graphs")), 0, 0);
            kpiGrid.Controls.Add(UIComponents.CreateKpiCard("Average Wash Ticket", $"₱{avgTicket:N2}", $"{compBookings} paid washes (Click for reports)", UITheme.GoldAccent, "★", () => onNavigateCategory?.Invoke("BI Reports")), 1, 0);
            kpiGrid.Controls.Add(UIComponents.CreateKpiCard("Completion Rate", $"{completionRate:F1}%", $"{compBookings} of {totalBookings} bookings", UITheme.PrimaryBurgundy, "✓", () => onNavigateCategory?.Invoke("Six Significant Graphs")), 2, 0);
            kpiGrid.Controls.Add(UIComponents.CreateKpiCard("Repeat Retention", $"{retentionRate:F1}%", $"{repeatCust}/{totalCust} returning clients", UITheme.InfoBlue, "↻", () => onNavigateCategory?.Invoke("Customer Retentions")), 3, 0);

            kpiGrid.Controls.Add(UIComponents.CreateKpiCard("Lead Conversion", $"{leadConv:F1}%", $"{convLeads} of {totalLeads} leads won", UITheme.DarkBurgundy, "🎯", () => onNavigateCategory?.Invoke("Six Significant Graphs")), 0, 1);
            kpiGrid.Controls.Add(UIComponents.CreateKpiCard("CSAT Rating", $"{avgRating:F2} ★", $"{posPct:F1}% positive (4-5★)", UITheme.GoldAccent, "★", () => onNavigateCategory?.Invoke("BI Reports")), 1, 1);
            kpiGrid.Controls.Add(UIComponents.CreateKpiCard("Promo Utilization", $"{promoUtil:F1}%", $"{activePromos} active promos", UITheme.SuccessGreen, "🏷", () => onNavigateCategory?.Invoke("BI Reports")), 2, 1);
            kpiGrid.Controls.Add(UIComponents.CreateKpiCard("CRM Follow-ups", pendingFUs.ToString(), $"{completedFUs} completed outreach", pendingFUs > 0 ? UITheme.WarningAmber : UITheme.SuccessGreen, "🔔", () => onNavigateCategory?.Invoke("BI Actions")), 3, 1);

            if (r.TryGetProperty("scorecard", out var arr) && arr.ValueKind == JsonValueKind.Array)
            {
                foreach (var row in arr.EnumerateArray())
                {
                    string metric = row.GetProperty("metric").GetString() ?? "";
                    string cat = row.GetProperty("category").GetString() ?? "";
                    string valDisp = row.GetProperty("valueDisplay").GetString() ?? "";
                    string tgtDisp = row.GetProperty("targetDisplay").GetString() ?? "";
                    int prog = row.GetProperty("progressPercent").GetInt32();
                    string st = row.GetProperty("status").GetString() ?? "";
                    int rIdx = grid.Rows.Add(metric, cat, valDisp, tgtDisp, $"{prog}%", st);
                    grid.Rows[rIdx].Cells["Actual"].Style.Font = UITheme.BoldBodyFont;
                    grid.Rows[rIdx].Cells["Actual"].Style.ForeColor = UITheme.PrimaryBurgundy;
                }
            }
        }

        // =====================================================================
        // CATEGORY 2: SIX SIGNIFICANT GRAPHS (2x3 GDI+ ANALYTICS SUITE)
        // =====================================================================
        private static async Task RenderSixGraphsCategoryAsync(Panel host, ApiClient api, Func<bool> isStale, int? branchId = null)
        {
            var scrollHost = new Panel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                BackColor = UITheme.SurfaceBg,
                Padding = new Padding(0, 4, 0, 12)
            };
            UIComponents.EnableDoubleBuffering(scrollHost);

            var gridLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 680,
                ColumnCount = 3,
                RowCount = 2,
                BackColor = Color.Transparent
            };
            gridLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33f));
            gridLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33f));
            gridLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.34f));
            gridLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 50f));
            gridLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 50f));
            scrollHost.Controls.Add(gridLayout);

            void SyncGraphsHeight()
            {
                if (scrollHost.IsDisposed || gridLayout.IsDisposed) return;
                int desired = Math.Max(680, scrollHost.ClientSize.Height - scrollHost.Padding.Vertical - 4);
                if (gridLayout.Height != desired) gridLayout.Height = desired;
            }
            scrollHost.HandleCreated += (_, _) => SyncGraphsHeight();
            scrollHost.Resize += (_, _) => SyncGraphsHeight();
            SyncGraphsHeight();

            host.Controls.Add(scrollHost);

            var doc = await api.GetBiGraphsAsync(branchId);
            if (isStale() || scrollHost.IsDisposed || host.IsDisposed) return;

            gridLayout.Controls.Clear();
            if (!doc.HasValue)
            {
                gridLayout.Controls.Add(api.IsPlatinumPlan
                    ? UIComponents.CreateKpiCard("BI Graphs Unavailable", "Connection Error", "Could not load BI graphs from tenant database. Check Tenant 3 DB connection.", UITheme.WarningAmber, "⚠")
                    : UIComponents.CreateKpiCard("Access Notice", "Platinum / Gold Only", "Requires Platinum or Gold Plan for BI Graphs", UITheme.WarningAmber, "🔒"), 0, 0);
                return;
            }

            var r = doc.Value;

            var revPoints = ExtractPairs(r, "monthlyRevenueTrend", "label", "revenue");
            gridLayout.Controls.Add(BuildExpandableChartCard(
                "1. Monthly Revenue Trend",
                "Area trend of completed wash revenue (click to expand)",
                UITheme.PrimaryBurgundy,
                revPoints,
                val => $"₱{val:N0}",
                (g, bounds) => PaintAreaLineChart(g, bounds, revPoints, UITheme.PrimaryBurgundy, val => $"₱{val:N0}")), 0, 0);

            var svcPoints = ExtractPairs(r, "serviceMix", "label", "revenue");
            var svcPalette = new[] { UITheme.PrimaryBurgundy, UITheme.GoldAccent, UITheme.InfoBlue, UITheme.SuccessGreen, UITheme.DarkBurgundy, Color.FromArgb(140, 45, 70) };
            gridLayout.Controls.Add(BuildExpandableChartCard(
                "2. Service Package Revenue Mix",
                "Horizontal bar ranking by gross revenue (click to expand)",
                svcPalette[0],
                svcPoints,
                val => $"₱{val:N0}",
                (g, bounds) => PaintHorizontalBarChart(g, bounds, svcPoints, svcPalette, val => $"₱{val:N0}")), 1, 0);

            var funnelPoints = ExtractPairs(r, "leadFunnel", "label", "count");
            var funnelPalette = new[] { UITheme.InfoBlue, UITheme.WarningAmber, UITheme.GoldAccent, UITheme.PrimaryBurgundy, UITheme.SuccessGreen };
            gridLayout.Controls.Add(BuildExpandableChartCard(
                "3. Lead Conversion Funnel",
                "Tapered funnel across CRM stages (click to expand)",
                UITheme.InfoBlue,
                funnelPoints,
                val => $"{val:N0}",
                (g, bounds) => PaintFunnelChart(g, bounds, funnelPoints, funnelPalette)), 2, 0);

            var segPoints = ExtractPairs(r, "customerSegments", "label", "count");
            var segPalette = new[] { UITheme.GoldAccent, UITheme.SuccessGreen, UITheme.InfoBlue, UITheme.WarningAmber, UITheme.DangerRed };
            gridLayout.Controls.Add(BuildExpandableChartCard(
                "4. Customer Retention Segments",
                "Donut share of VIP, Regular, At-Risk & Dormant (click to expand)",
                UITheme.GoldAccent,
                segPoints,
                val => $"{val:N0}",
                (g, bounds) => PaintDonutChart(g, bounds, segPoints, segPalette)), 0, 1);

            var fbPoints = ExtractPairs(r, "ratingDistribution", "label", "count");
            var fbPalette = new[] { UITheme.SuccessGreen, UITheme.InfoBlue, UITheme.GoldAccent, UITheme.WarningAmber, UITheme.DangerRed };
            gridLayout.Controls.Add(BuildExpandableChartCard(
                "5. Feedback Star Distribution",
                "Lollipop chart of 1-5 star reviews (click to expand)",
                UITheme.SuccessGreen,
                fbPoints,
                val => $"{val:N0}",
                (g, bounds) => PaintLollipopChart(g, bounds, fbPoints, fbPalette)), 1, 1);

            var chPoints = ExtractPairs(r, "channelAndStatusMix", "label", "count");
            var chPalette = new[] { UITheme.PrimaryBurgundy, UITheme.GoldAccent, UITheme.InfoBlue, UITheme.SuccessGreen, UITheme.DarkBurgundy };
            gridLayout.Controls.Add(BuildExpandableChartCard(
                "6. Operations & Acquisition Impact",
                "Multi-color columns with average baseline (click to expand)",
                UITheme.DarkBurgundy,
                chPoints,
                val => $"{val:N0}",
                (g, bounds) => PaintMultiColorColumnChart(g, bounds, chPoints, chPalette, val => $"{val:N0}")), 2, 1);
        }

        private static List<(string Label, double Value)> ExtractPairs(JsonElement root, string arrayProp, string labelProp, string valueProp)
        {
            var list = new List<(string, double)>();
            if (root.TryGetProperty(arrayProp, out var arr) && arr.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in arr.EnumerateArray())
                {
                    string lbl = item.TryGetProperty(labelProp, out var lp) ? lp.GetString() ?? "" : "";
                    double val = item.TryGetProperty(valueProp, out var vp) && vp.ValueKind == JsonValueKind.Number ? vp.GetDouble() : 0;
                    list.Add((lbl, val));
                }
            }
            return list;
        }

        private static Control BuildExpandableChartCard(
            string title,
            string subtitle,
            Color accent,
            List<(string Label, double Value)> data,
            Func<double, string> formatter,
            Action<Graphics, Rectangle> paintChart)
        {
            var canvas = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Cursor = Cursors.Hand };
            UIComponents.EnableDoubleBuffering(canvas);
            canvas.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                paintChart(e.Graphics, canvas.ClientRectangle);
            };

            var card = UIComponents.CreateSectionCard(title, subtitle, canvas, accent);
            card.Margin = new Padding(6);
            card.Cursor = Cursors.Hand;

            void OpenExpanded(object? s, EventArgs e)
            {
                var ownerForm = card.FindForm();
                ShowExpandedGraphDialog(ownerForm, title, subtitle.Replace(" (click to expand)", ""), accent, data, formatter, paintChart);
            }

            void WireClicks(Control ctrl)
            {
                ctrl.Cursor = Cursors.Hand;
                ctrl.Click += OpenExpanded;
                foreach (Control child in ctrl.Controls) WireClicks(child);
            }
            WireClicks(card);

            return card;
        }

        private static void ShowExpandedGraphDialog(
            Form? owner,
            string title,
            string subtitle,
            Color accent,
            List<(string Label, double Value)> data,
            Func<double, string> formatter,
            Action<Graphics, Rectangle> paintChart)
        {
            var workArea = (owner != null ? Screen.FromControl(owner) : Screen.FromPoint(Cursor.Position)).WorkingArea;
            int dlgW = Math.Clamp((int)(workArea.Width * 0.78), Math.Min(980, workArea.Width - 60), Math.Min(1560, workArea.Width - 80));
            int dlgH = Math.Clamp((int)(workArea.Height * 0.80), Math.Min(660, workArea.Height - 60), Math.Min(1040, workArea.Height - 80));

            using var dlg = new Form
            {
                Text = $"{title} - Expanded View",
                AutoScaleMode = AutoScaleMode.None,
                Size = new Size(dlgW, dlgH),
                MinimumSize = new Size(Math.Min(860, workArea.Width - 60), Math.Min(560, workArea.Height - 60)),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.Sizable,
                BackColor = UITheme.SurfaceBg,
                KeyPreview = true
            };
            dlg.KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape) dlg.Close(); };

            var header = UIComponents.CreatePageHeader(title, subtitle, "📊");
            var footer = new Panel { Dock = DockStyle.Bottom, Height = 64, BackColor = UITheme.CardBg, Padding = Padding.Empty };
            footer.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 1, BackColor = UITheme.SoftBorder });

            var btnPdf = UIComponents.CreateRoundedButton("⬇ Export Graph PDF", UITheme.SuccessGreen, Color.White, 185, 38);
            btnPdf.Click += (s, e) =>
            {
                double tot = data.Sum(d => Math.Max(0, d.Value));
                var rows = data.Select(d => new List<string>
                {
                    d.Label,
                    formatter(d.Value),
                    tot > 0 ? $"{(d.Value * 100.0 / tot):F1}%" : "0.0%"
                }).ToList();
                string safeName = new string(title.Where(c => char.IsLetterOrDigit(c) || c == ' ').ToArray()).Replace(' ', '_');
                PdfExportHelper.ExportTableToPdf(dlg, title, subtitle, new List<string> { "Category / Metric", "Value", "Share" }, rows, $"BI_Graph_{safeName}");
            };

            var btnClose = UIComponents.CreateRoundedButton("Close", UITheme.PrimaryBurgundy, Color.White, 115, 38);
            btnClose.Click += (s, e) => dlg.Close();
            footer.Controls.AddRange(new Control[] { btnPdf, btnClose });

            bool layoutingFooter = false;
            void LayoutExpandedFooter()
            {
                if (layoutingFooter || footer.IsDisposed) return;
                layoutingFooter = true;
                try
                {
                    float scale = footer.DeviceDpi / 96f;
                    int padX = (int)Math.Ceiling(18 * scale);
                    int btnH = Math.Max(btnPdf.Height, btnClose.Height);
                    int neededH = Math.Max((int)Math.Ceiling(62 * scale), btnH + (int)Math.Ceiling(22 * scale));
                    if (footer.Height != neededH) footer.Height = neededH;

                    int yBtn = Math.Max(8, (footer.ClientSize.Height - btnH) / 2);
                    btnPdf.Location = new Point(padX, yBtn);
                    btnClose.Location = new Point(Math.Max(btnPdf.Right + 14, footer.ClientSize.Width - btnClose.Width - padX), yBtn);
                }
                finally
                {
                    layoutingFooter = false;
                }
            }
            footer.HandleCreated += (_, _) => LayoutExpandedFooter();
            footer.Resize += (_, _) => LayoutExpandedFooter();
            btnPdf.SizeChanged += (_, _) => LayoutExpandedFooter();
            btnClose.SizeChanged += (_, _) => LayoutExpandedFooter();
            LayoutExpandedFooter();

            var split = new SplitContainer
            {
                Dock = DockStyle.Fill,
                Orientation = Orientation.Vertical,
                BackColor = UITheme.SurfaceBg,
                SplitterWidth = 8,
                Padding = new Padding(16)
            };
            bool splitInitialized = false;
            split.HandleCreated += (_, _) =>
            {
                if (!splitInitialized && split.ClientSize.Width > 300)
                {
                    splitInitialized = true;
                    split.SplitterDistance = (int)(split.ClientSize.Width * 0.58);
                }
            };

            var chartHost = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Padding = new Padding(12) };
            UIComponents.EnableDoubleBuffering(chartHost);
            chartHost.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                var inner = new Rectangle(12, 12, Math.Max(40, chartHost.ClientSize.Width - 24), Math.Max(40, chartHost.ClientSize.Height - 24));
                paintChart(e.Graphics, inner);
            };
            chartHost.Resize += (s, e) => chartHost.Invalidate();
            split.Panel1.Controls.Add(UIComponents.CreateSectionCard("Visual Analytics", "Resize window for larger chart view", chartHost, accent));

            var grid = CreateStyledGrid("No data points recorded.");
            grid.Columns.Add("Label", "Metric / Category");
            grid.Columns.Add("Value", "Value");
            grid.Columns.Add("Share", "Share");
            double sum = data.Sum(d => Math.Max(0, d.Value));
            foreach (var (lbl, val) in data)
            {
                string share = sum > 0 ? $"{(val * 100.0 / sum):F1}%" : "0.0%";
                grid.Rows.Add(lbl, formatter(val), share);
            }
            split.Panel2.Controls.Add(UIComponents.CreateSectionCard("Data Breakdown", $"{data.Count} data points", grid, UITheme.DarkBurgundy));

            dlg.Controls.Add(split);
            dlg.Controls.Add(header);
            dlg.Controls.Add(footer);
            dlg.ShowDialog(owner);
        }

        // 1. Area & Line Chart (Monthly Revenue Trend)
        private static void PaintAreaLineChart(Graphics g, Rectangle bounds, List<(string Label, double Value)> data, Color lineColor, Func<double, string> formatter)
        {
            if (bounds.Width < 50 || bounds.Height < 50) return;
            if (data.Count == 0)
            {
                TextRenderer.DrawText(g, "No data recorded yet.", UITheme.SmallFont, bounds, UITheme.TextMuted, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                return;
            }

            int leftPad = bounds.X + 18, rightPad = bounds.Right - 18, topPad = bounds.Y + 26, bottomPad = bounds.Bottom - 36;
            int chartW = Math.Max(20, rightPad - leftPad);
            int chartH = Math.Max(20, bottomPad - topPad);
            double maxVal = Math.Max(1.0, data.Max(d => d.Value));

            using var gridPen = new Pen(UITheme.SoftBorder, 1f) { DashStyle = DashStyle.Dot };
            for (int i = 0; i <= 3; i++)
            {
                int gy = topPad + (int)(chartH * (i / 3.0));
                g.DrawLine(gridPen, leftPad, gy, rightPad, gy);
            }

            var pts = new PointF[data.Count];
            for (int i = 0; i < data.Count; i++)
            {
                float x = data.Count == 1 ? leftPad + chartW / 2f : leftPad + (chartW * (i / (float)(data.Count - 1)));
                float y = bottomPad - (float)(chartH * (data[i].Value / maxVal));
                pts[i] = new PointF(x, y);
            }

            if (pts.Length >= 2)
            {
                var poly = new PointF[pts.Length + 2];
                Array.Copy(pts, poly, pts.Length);
                poly[pts.Length] = new PointF(pts[^1].X, bottomPad);
                poly[pts.Length + 1] = new PointF(pts[0].X, bottomPad);
                using var areaBrush = new LinearGradientBrush(new Rectangle(leftPad, topPad, chartW, chartH + 2), Color.FromArgb(85, lineColor), Color.FromArgb(10, lineColor), LinearGradientMode.Vertical);
                g.FillPolygon(areaBrush, poly);

                using var linePen = new Pen(lineColor, 2.6f) { LineJoin = LineJoin.Round };
                g.DrawLines(linePen, pts);
            }

            int slotW = Math.Max(34, chartW / Math.Max(1, data.Count));
            for (int i = 0; i < data.Count; i++)
            {
                var p = pts[i];
                using (var halo = new SolidBrush(Color.White)) g.FillEllipse(halo, p.X - 5.5f, p.Y - 5.5f, 11f, 11f);
                using (var dot = new SolidBrush(lineColor)) g.FillEllipse(dot, p.X - 3.8f, p.Y - 3.8f, 7.6f, 7.6f);

                TextRenderer.DrawText(g, formatter(data[i].Value), new Font("Segoe UI", 7.5f, FontStyle.Bold),
                    new Rectangle((int)p.X - slotW / 2, Math.Max(bounds.Y + 2, (int)p.Y - 20), slotW, 16),
                    UITheme.TextDark, TextFormatFlags.HorizontalCenter | TextFormatFlags.Bottom | TextFormatFlags.NoPrefix);

                string shortLbl = data[i].Label.Length > 10 ? data[i].Label.Substring(0, 9) + "…" : data[i].Label;
                TextRenderer.DrawText(g, shortLbl, new Font("Segoe UI", 7.5f, FontStyle.Regular),
                    new Rectangle((int)p.X - slotW / 2, bottomPad + 4, slotW, 28),
                    UITheme.TextMuted, TextFormatFlags.HorizontalCenter | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
            }
        }

        // 2. Horizontal Bar Chart (Service Package Revenue Mix)
        private static void PaintHorizontalBarChart(Graphics g, Rectangle bounds, List<(string Label, double Value)> data, Color[] palette, Func<double, string> formatter)
        {
            if (bounds.Width < 50 || bounds.Height < 50) return;
            if (data.Count == 0)
            {
                TextRenderer.DrawText(g, "No data recorded yet.", UITheme.SmallFont, bounds, UITheme.TextMuted, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                return;
            }

            double maxVal = Math.Max(1.0, data.Max(d => d.Value));
            int rowH = Math.Max(24, Math.Min(46, (bounds.Height - 16) / Math.Max(1, data.Count)));
            int lblW = Math.Min(150, Math.Max(82, bounds.Width / 3));
            int valW = 72;
            int trackX = bounds.X + lblW + 6;
            int trackW = Math.Max(30, bounds.Width - lblW - valW - 18);
            int y = bounds.Y + 8;

            for (int i = 0; i < data.Count; i++)
            {
                var (lbl, val) = data[i];
                Color col = palette[i % palette.Length];

                TextRenderer.DrawText(g, lbl, UITheme.SmallFont, new Rectangle(bounds.X + 4, y, lblW - 4, rowH),
                    UITheme.TextDark, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

                int barH = 14;
                int barY = y + (rowH - barH) / 2;
                using (var trackBr = new SolidBrush(Color.FromArgb(241, 245, 249)))
                using (var trackPath = UIComponents.GetRoundedRect(new Rectangle(trackX, barY, trackW, barH), 4))
                    g.FillPath(trackBr, trackPath);

                int fillW = val <= 0 ? 4 : Math.Max(8, (int)(trackW * (val / maxVal)));
                using (var fillBr = new SolidBrush(col))
                using (var fillPath = UIComponents.GetRoundedRect(new Rectangle(trackX, barY, fillW, barH), 4))
                    g.FillPath(fillBr, fillPath);

                TextRenderer.DrawText(g, formatter(val), UITheme.BoldSmallFont,
                    new Rectangle(trackX + trackW + 4, y, valW, rowH),
                    UITheme.TextDark, TextFormatFlags.VerticalCenter | TextFormatFlags.Right | TextFormatFlags.NoPrefix);

                y += rowH;
            }
        }

        // 3. Tapered Funnel Chart (Lead Conversion Funnel)
        private static void PaintFunnelChart(Graphics g, Rectangle bounds, List<(string Label, double Value)> data, Color[] palette)
        {
            if (bounds.Width < 50 || bounds.Height < 50) return;
            if (data.Count == 0)
            {
                TextRenderer.DrawText(g, "No data recorded yet.", UITheme.SmallFont, bounds, UITheme.TextMuted, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                return;
            }

            double maxVal = Math.Max(1.0, data.Max(d => d.Value));
            int padTop = bounds.Y + 10;
            int availH = Math.Max(40, bounds.Height - 20);
            int stageH = Math.Max(22, (availH - (data.Count - 1) * 5) / data.Count);
            int maxBarW = Math.Max(80, bounds.Width - 28);
            int centerX = bounds.X + bounds.Width / 2;

            for (int i = 0; i < data.Count; i++)
            {
                var (lbl, val) = data[i];
                double ratio = 0.28 + 0.72 * (val / maxVal);
                double nextRatio = i < data.Count - 1 ? 0.28 + 0.72 * (data[i + 1].Value / maxVal) : Math.Max(0.24, ratio * 0.85);
                int topW = (int)(maxBarW * ratio);
                int botW = (int)(maxBarW * ((ratio + nextRatio) / 2.0));
                int y1 = padTop + i * (stageH + 5);
                int y2 = y1 + stageH;

                var trap = new[]
                {
                    new PointF(centerX - topW / 2f, y1),
                    new PointF(centerX + topW / 2f, y1),
                    new PointF(centerX + botW / 2f, y2),
                    new PointF(centerX - botW / 2f, y2)
                };

                Color col = palette[i % palette.Length];
                using (var br = new SolidBrush(col)) g.FillPolygon(br, trap);

                string txt = $"{lbl}: {val:N0}";
                TextRenderer.DrawText(g, txt, new Font("Segoe UI", 8.5f, FontStyle.Bold),
                    new Rectangle(bounds.X + 6, y1, bounds.Width - 12, stageH),
                    Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }
        }

        // 4. Donut Chart (Customer Retention Segments)
        private static void PaintDonutChart(Graphics g, Rectangle bounds, List<(string Label, double Value)> data, Color[] palette)
        {
            if (bounds.Width < 60 || bounds.Height < 60) return;

            double total = data.Sum(d => Math.Max(0, d.Value));
            int dia = Math.Max(48, Math.Min(bounds.Height - 24, (int)(bounds.Width * 0.44)));
            var ringRect = new Rectangle(bounds.X + 10, bounds.Y + Math.Max(8, (bounds.Height - dia) / 2), dia, dia);

            if (total <= 0)
            {
                using var emptyPen = new Pen(UITheme.SoftBorder, 18f);
                g.DrawEllipse(emptyPen, Rectangle.Inflate(ringRect, -12, -12));
                TextRenderer.DrawText(g, "No clients", UITheme.SmallFont, ringRect, UITheme.TextMuted, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }
            else
            {
                float startAngle = -90f;
                for (int i = 0; i < data.Count; i++)
                {
                    double val = Math.Max(0, data[i].Value);
                    if (val <= 0) continue;
                    float sweep = (float)(360.0 * val / total);
                    using var br = new SolidBrush(palette[i % palette.Length]);
                    g.FillPie(br, ringRect, startAngle, Math.Max(1f, sweep));
                    startAngle += sweep;
                }

                int holePad = Math.Max(14, dia / 4);
                var holeRect = Rectangle.Inflate(ringRect, -holePad, -holePad);
                using (var holeBr = new SolidBrush(Color.White)) g.FillEllipse(holeBr, holeRect);
                TextRenderer.DrawText(g, $"{total:N0}\nClients", UITheme.BoldSmallFont, holeRect, UITheme.PrimaryBurgundy, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }

            int legX = ringRect.Right + 14;
            int legY = bounds.Y + Math.Max(12, (bounds.Height - (data.Count * 24)) / 2);
            int legW = Math.Max(40, bounds.Right - legX - 6);
            for (int i = 0; i < data.Count; i++)
            {
                var (lbl, val) = data[i];
                Color col = palette[i % palette.Length];
                using (var dot = new SolidBrush(col)) g.FillEllipse(dot, legX, legY + 5, 10, 10);
                double pct = total > 0 ? Math.Round(val * 100.0 / total, 0) : 0;
                TextRenderer.DrawText(g, $"{lbl}: {val:N0} ({pct}%)", UITheme.SmallFont,
                    new Rectangle(legX + 14, legY, legW - 14, 20),
                    UITheme.TextDark, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                legY += 24;
            }
        }

        // 5. Horizontal Lollipop / Dot-Plot Chart (Feedback Star Distribution)
        private static void PaintLollipopChart(Graphics g, Rectangle bounds, List<(string Label, double Value)> data, Color[] palette)
        {
            if (bounds.Width < 50 || bounds.Height < 50) return;
            if (data.Count == 0)
            {
                TextRenderer.DrawText(g, "No data recorded yet.", UITheme.SmallFont, bounds, UITheme.TextMuted, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                return;
            }

            double maxVal = Math.Max(1.0, data.Max(d => d.Value));
            int rowH = Math.Max(26, Math.Min(48, (bounds.Height - 16) / Math.Max(1, data.Count)));
            int lblW = 74;
            int valW = 52;
            int lineX = bounds.X + lblW + 6;
            int lineMaxW = Math.Max(30, bounds.Width - lblW - valW - 24);
            int y = bounds.Y + 8;

            using var axisPen = new Pen(UITheme.SoftBorder, 1.2f);
            g.DrawLine(axisPen, lineX, bounds.Y + 8, lineX, bounds.Bottom - 8);

            for (int i = 0; i < data.Count; i++)
            {
                var (lbl, val) = data[i];
                Color col = palette[i % palette.Length];
                int cy = y + rowH / 2;

                TextRenderer.DrawText(g, lbl, UITheme.BoldSmallFont, new Rectangle(bounds.X + 4, y, lblW - 4, rowH),
                    UITheme.TextDark, TextFormatFlags.VerticalCenter | TextFormatFlags.Right | TextFormatFlags.NoPrefix);

                int stemW = val <= 0 ? 4 : Math.Max(10, (int)(lineMaxW * (val / maxVal)));
                using (var stemPen = new Pen(col, 3.2f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    g.DrawLine(stemPen, lineX, cy, lineX + stemW, cy);

                int dotDia = 14;
                using (var headBr = new SolidBrush(col))
                    g.FillEllipse(headBr, lineX + stemW - dotDia / 2, cy - dotDia / 2, dotDia, dotDia);
                using (var innerBr = new SolidBrush(Color.White))
                    g.FillEllipse(innerBr, lineX + stemW - 3, cy - 3, 6, 6);

                TextRenderer.DrawText(g, $"{val:N0}", UITheme.BoldSmallFont,
                    new Rectangle(lineX + stemW + 10, y, valW, rowH),
                    col, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix);

                y += rowH;
            }
        }

        // 6. Multi-Color Column Chart with Average Baseline (Operations & Acquisition Impact)
        private static void PaintMultiColorColumnChart(Graphics g, Rectangle bounds, List<(string Label, double Value)> data, Color[] palette, Func<double, string> formatter)
        {
            if (bounds.Width < 50 || bounds.Height < 50) return;
            if (data.Count == 0)
            {
                TextRenderer.DrawText(g, "No data recorded yet.", UITheme.SmallFont, bounds, UITheme.TextMuted, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                return;
            }

            int leftPad = bounds.X + 14, rightPad = bounds.Right - 14, topPad = bounds.Y + 26, bottomPad = bounds.Bottom - 40;
            int chartW = Math.Max(20, rightPad - leftPad);
            int chartH = Math.Max(20, bottomPad - topPad);
            double maxVal = Math.Max(1.0, data.Max(d => d.Value));
            double avgVal = data.Average(d => d.Value);

            using var gridPen = new Pen(UITheme.SoftBorder, 1f) { DashStyle = DashStyle.Dot };
            for (int i = 0; i <= 3; i++)
            {
                int gy = topPad + (int)(chartH * (i / 3.0));
                g.DrawLine(gridPen, leftPad, gy, rightPad, gy);
            }

            int slotW = Math.Max(20, chartW / data.Count);
            int barW = Math.Max(14, Math.Min(44, (int)(slotW * 0.56)));

            for (int i = 0; i < data.Count; i++)
            {
                var (lbl, val) = data[i];
                Color col = palette[i % palette.Length];
                int cx = leftPad + i * slotW + slotW / 2;
                int barH = val <= 0 ? 4 : Math.Max(6, (int)(chartH * (val / maxVal)));
                int bx = cx - barW / 2;
                int by = bottomPad - barH;

                using (var br = new SolidBrush(col))
                using (var path = UIComponents.GetRoundedRect(new Rectangle(bx, by, barW, barH), 5))
                    g.FillPath(br, path);

                TextRenderer.DrawText(g, formatter(val), new Font("Segoe UI", 7.8f, FontStyle.Bold),
                    new Rectangle(cx - slotW / 2, Math.Max(bounds.Y + 2, by - 18), slotW, 16),
                    col, TextFormatFlags.HorizontalCenter | TextFormatFlags.Bottom | TextFormatFlags.NoPrefix);

                string shortLbl = lbl.Length > 10 ? lbl.Substring(0, 9) + "…" : lbl;
                TextRenderer.DrawText(g, shortLbl, new Font("Segoe UI", 7.5f, FontStyle.Regular),
                    new Rectangle(cx - slotW / 2, bottomPad + 4, slotW, 32),
                    UITheme.TextMuted, TextFormatFlags.HorizontalCenter | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
            }

            // Dashed Average Reference Line
            int avgY = bottomPad - (int)(chartH * (avgVal / maxVal));
            using var avgPen = new Pen(UITheme.GoldAccent, 1.5f) { DashStyle = DashStyle.Dash };
            g.DrawLine(avgPen, leftPad, avgY, rightPad, avgY);
            TextRenderer.DrawText(g, $"Avg: {avgVal:F0}", new Font("Segoe UI", 7f, FontStyle.Bold),
                new Rectangle(rightPad - 64, Math.Max(bounds.Y + 2, avgY - 14), 64, 14),
                UITheme.PrimaryBurgundy, TextFormatFlags.Right | TextFormatFlags.NoPrefix);
        }

        // =====================================================================
        // CATEGORY 3: BI REPORTS (TABBED ANALYTICS + CSV EXPORT)
        // =====================================================================
        private static async Task RenderBiReportsCategoryAsync(Form owner, Panel host, ApiClient api, Func<bool> isStale, int? initialBranchId = null)
        {
            var filterBar = new Panel { Dock = DockStyle.Top, Height = 52, BackColor = UITheme.CardBg, Padding = new Padding(20, 10, 20, 10) };
            filterBar.Controls.Add(new Panel { Dock = DockStyle.Bottom, Height = 1, BackColor = UITheme.SoftBorder });

            var lblPeriod = new Label { Text = "Reporting Window:", Location = new Point(20, 15), AutoSize = true, Font = UITheme.BoldBodyFont };
            var cmbPeriod = new ComboBox { Location = new Point(165, 12), Size = new Size(165, 26), DropDownStyle = ComboBoxStyle.DropDownList, Font = UITheme.BodyFont };
            cmbPeriod.Items.AddRange(new object[] { "All Time", "Last 7 Days", "Last 30 Days", "Last 90 Days", "Last 365 Days" });
            cmbPeriod.SelectedIndex = 0;

            bool isTenantAdmin = string.Equals(api.CurrentUserRole, "TenantAdmin", StringComparison.OrdinalIgnoreCase)
                || string.Equals(api.CurrentUserRole, "Admin", StringComparison.OrdinalIgnoreCase);
            bool isGoldMultiBranch = api.IsGoldPlan;

            ComboBox? cmbBranch = null;
            var branchIdMap = new List<int?> { null };
            Label? lblBranchScope = null;

            var btnExport = UIComponents.CreateRoundedButton("⬇ Export Active Report PDF", UITheme.SuccessGreen, Color.White, 210, 32);

            if (isGoldMultiBranch && isTenantAdmin)
            {
                var lblBranch = new Label { Text = "Branch:", AutoSize = true, Font = UITheme.BoldBodyFont, UseMnemonic = false };
                cmbBranch = new ComboBox { Size = new Size(205, 26), DropDownStyle = ComboBoxStyle.DropDownList, Font = UITheme.BodyFont };
                cmbBranch.Items.Add("All Branches");
                var branchesEl = await api.GetTenantBranchesAsync();
                if (branchesEl.HasValue && branchesEl.Value.ValueKind == JsonValueKind.Array)
                {
                    foreach (var br in branchesEl.Value.EnumerateArray())
                    {
                        int bid = br.TryGetProperty("branchId", out var bip) ? bip.GetInt32() : 0;
                        string bname = br.TryGetProperty("branchName", out var bnp) ? bnp.GetString() ?? "" : "";
                        if (bid > 0 && !string.IsNullOrWhiteSpace(bname))
                        {
                            cmbBranch.Items.Add(bname);
                            branchIdMap.Add(bid);
                        }
                    }
                }
                int initBrIdx = initialBranchId.HasValue ? branchIdMap.IndexOf(initialBranchId.Value) : 0;
                cmbBranch.SelectedIndex = initBrIdx >= 0 ? initBrIdx : 0;
                filterBar.Controls.AddRange(new Control[] { lblPeriod, cmbPeriod, lblBranch, cmbBranch, btnExport });
            }
            else if (isGoldMultiBranch && !string.IsNullOrWhiteSpace(api.CurrentUserBranchName))
            {
                lblBranchScope = new Label
                {
                    Text = $"🏢 Branch Scope: {api.CurrentUserBranchName}",
                    AutoSize = true,
                    Font = UITheme.BoldSmallFont,
                    ForeColor = Color.FromArgb(145, 95, 0),
                    BackColor = UITheme.GoldPillBg,
                    Padding = new Padding(8, 5, 8, 5),
                    UseMnemonic = false
                };
                filterBar.Controls.AddRange(new Control[] { lblPeriod, cmbPeriod, lblBranchScope, btnExport });
            }
            else
            {
                filterBar.Controls.AddRange(new Control[] { lblPeriod, cmbPeriod, btnExport });
            }

            UIComponents.ApplyDynamicFilterLayout(filterBar);
            host.Controls.Add(filterBar);

            var tabs = new TabControl { Dock = DockStyle.Fill, Font = UITheme.BoldSmallFont, Padding = new Point(14, 6) };
            var tabSvc = new TabPage("Service Revenue Report");
            var tabFunnel = new TabPage("Lead & Acquisition Funnel");
            var tabStaff = new TabPage("Staff Productivity");
            var tabPromoFb = new TabPage("Promotions & CSAT Summary");
            tabs.TabPages.AddRange(new[] { tabSvc, tabFunnel, tabStaff, tabPromoFb });

            DataGridView? gridBranch = null;
            TabPage? tabBranch = null;
            if (isGoldMultiBranch && isTenantAdmin)
            {
                tabBranch = new TabPage("Branch Performance (All Branches)");
                gridBranch = CreateStyledGrid("No branch booking data in this period.");
                gridBranch.Columns.Add("Branch", "Branch Name");
                gridBranch.Columns.Add("Orders", "Total Orders");
                gridBranch.Columns.Add("Completed", "Completed");
                gridBranch.Columns.Add("Revenue", "Gross Revenue");
                gridBranch.Columns.Add("AvgPrice", "Avg Ticket");
                tabBranch.Controls.Add(gridBranch);
                tabs.TabPages.Add(tabBranch);
            }

            var gridSvc = CreateStyledGrid("No service booking data in this period.");
            gridSvc.Columns.Add("Service", "Service Package");
            gridSvc.Columns.Add("Orders", "Total Orders");
            gridSvc.Columns.Add("Completed", "Completed");
            gridSvc.Columns.Add("Revenue", "Gross Revenue");
            gridSvc.Columns.Add("AvgPrice", "Avg Ticket");
            tabSvc.Controls.Add(gridSvc);

            var gridFunnel = CreateStyledGrid("No lead acquisition data in this period.");
            gridFunnel.Columns.Add("Channel", "Acquisition Source");
            gridFunnel.Columns.Add("Prospects", "Total Prospects");
            gridFunnel.Columns.Add("Converted", "Converted Customers");
            gridFunnel.Columns.Add("ConvRate", "Conversion Rate");
            gridFunnel.Columns.Add("EstValue", "Pipeline Value");
            tabFunnel.Controls.Add(gridFunnel);

            var gridStaff = CreateStyledGrid("No staff activity recorded in this period.");
            gridStaff.Columns.Add("Employee", "Staff / Detailer");
            gridStaff.Columns.Add("Position", "Position");
            gridStaff.Columns.Add("Assigned", "Assigned Jobs");
            gridStaff.Columns.Add("Completed", "Completed Jobs");
            gridStaff.Columns.Add("Revenue", "Attributed Revenue");
            gridStaff.Columns.Add("CompRate", "Completion Rate");
            tabStaff.Controls.Add(gridStaff);

            var gridPromoFb = CreateStyledGrid("No promotions or feedback metrics found.");
            gridPromoFb.Columns.Add("Metric", "Report Metric");
            gridPromoFb.Columns.Add("Detail", "Description");
            gridPromoFb.Columns.Add("Count", "Count");
            gridPromoFb.Columns.Add("Score", "Performance / Total");
            gridPromoFb.Columns["Detail"]!.FillWeight = 160;
            tabPromoFb.Controls.Add(gridPromoFb);

            var pnlBody = UIComponents.CreateCardSurface(new Padding(12));
            UIComponents.GetCardInner(pnlBody).Controls.Add(tabs);
            host.Controls.Add(pnlBody);
            ArrangeCategoryChildren(host, filterBar, pnlBody);

            async Task LoadAsync()
            {
                int days = cmbPeriod.SelectedIndex switch { 1 => 7, 2 => 30, 3 => 90, 4 => 365, _ => 0 };
                int? selectedBranchId = (cmbBranch != null && cmbBranch.SelectedIndex >= 0 && cmbBranch.SelectedIndex < branchIdMap.Count)
                    ? branchIdMap[cmbBranch.SelectedIndex]
                    : null;
                var doc = await api.GetBiReportsAsync(days, selectedBranchId);
                if (isStale() || gridSvc.IsDisposed || host.IsDisposed) return;

                gridSvc.Rows.Clear();
                gridFunnel.Rows.Clear();
                gridStaff.Rows.Clear();
                gridPromoFb.Rows.Clear();
                gridBranch?.Rows.Clear();
                if (!doc.HasValue) return;

                var root = doc.Value;
                if (gridBranch != null && root.TryGetProperty("branchComparisonReport", out var brArr) && brArr.ValueKind == JsonValueKind.Array)
                {
                    foreach (var x in brArr.EnumerateArray())
                    {
                        gridBranch.Rows.Add(
                            x.GetProperty("branchName").GetString() ?? "",
                            x.GetProperty("orders").GetInt32(),
                            x.GetProperty("completedOrders").GetInt32(),
                            $"₱{x.GetProperty("grossRevenue").GetDecimal():N2}",
                            $"₱{x.GetProperty("avgPrice").GetDecimal():N2}");
                    }
                }
                if (root.TryGetProperty("serviceRevenueReport", out var svcArr) && svcArr.ValueKind == JsonValueKind.Array)
                {
                    foreach (var x in svcArr.EnumerateArray())
                    {
                        gridSvc.Rows.Add(
                            x.GetProperty("serviceName").GetString() ?? "",
                            x.GetProperty("orders").GetInt32(),
                            x.GetProperty("completedOrders").GetInt32(),
                            $"₱{x.GetProperty("grossRevenue").GetDecimal():N2}",
                            $"₱{x.GetProperty("avgPrice").GetDecimal():N2}");
                    }
                }

                if (root.TryGetProperty("acquisitionFunnelReport", out var fArr) && fArr.ValueKind == JsonValueKind.Array)
                {
                    foreach (var x in fArr.EnumerateArray())
                    {
                        gridFunnel.Rows.Add(
                            x.GetProperty("channel").GetString() ?? "",
                            x.GetProperty("totalProspects").GetInt32(),
                            x.GetProperty("convertedCount").GetInt32(),
                            $"{x.GetProperty("conversionPercent").GetDouble():F1}%",
                            $"₱{x.GetProperty("estimatedValue").GetDecimal():N2}");
                    }
                }

                if (root.TryGetProperty("staffProductivityReport", out var stArr) && stArr.ValueKind == JsonValueKind.Array)
                {
                    foreach (var x in stArr.EnumerateArray())
                    {
                        gridStaff.Rows.Add(
                            x.GetProperty("employeeName").GetString() ?? "",
                            x.GetProperty("position").GetString() ?? "",
                            x.GetProperty("assignedJobs").GetInt32(),
                            x.GetProperty("completedJobs").GetInt32(),
                            $"₱{x.GetProperty("totalRevenue").GetDecimal():N2}",
                            $"{x.GetProperty("completionPercent").GetDouble():F1}%");
                    }
                }

                if (root.TryGetProperty("promotionsAndFeedbackReport", out var pfArr) && pfArr.ValueKind == JsonValueKind.Array)
                {
                    foreach (var x in pfArr.EnumerateArray())
                    {
                        gridPromoFb.Rows.Add(
                            x.GetProperty("metric").GetString() ?? "",
                            x.GetProperty("detail").GetString() ?? "",
                            x.GetProperty("count").GetInt32(),
                            x.GetProperty("scoreOrValue").GetString() ?? "");
                    }
                }
            }

            btnExport.Click += (s, e) =>
            {
                DataGridView activeGrid = tabs.SelectedIndex switch
                {
                    1 => gridFunnel,
                    2 => gridStaff,
                    3 => gridPromoFb,
                    4 when gridBranch != null => gridBranch,
                    _ => gridSvc
                };
                string branchSuffix = cmbBranch != null
                    ? (cmbBranch.SelectedItem?.ToString() ?? "All_Branches").Replace(" ", "_")
                    : (!string.IsNullOrWhiteSpace(api.CurrentUserBranchName) ? api.CurrentUserBranchName.Replace(" ", "_") : "Report");
                CsvExportHelper.ExportGridToCsv(owner, activeGrid, $"Carwash_BI_Report_{branchSuffix}_{tabs.SelectedIndex + 1}");
            };

            cmbPeriod.SelectedIndexChanged += async (s, e) => await LoadAsync();
            if (cmbBranch != null) cmbBranch.SelectedIndexChanged += async (s, e) => await LoadAsync();
            await LoadAsync();
        }

        // =====================================================================
        // CATEGORY 4: BI ACTIONS (DATA-DRIVEN ACTION ENGINE)
        // =====================================================================
        private static async Task RenderBiActionsCategoryAsync(Form owner, Panel host, ApiClient api, Func<bool> isStale)
        {
            var subTop = new Panel { Dock = DockStyle.Top, Height = 190, BackColor = UITheme.SurfaceBg, Padding = new Padding(0, 4, 0, 6) };
            var kpiGrid = UIComponents.CreateKpiGrid(4, 132);

            var actionBar = new Panel { Dock = DockStyle.Bottom, Height = 46, BackColor = UITheme.CardBg, Padding = new Padding(16, 7, 16, 7) };
            actionBar.Controls.Add(new Panel { Dock = DockStyle.Bottom, Height = 1, BackColor = UITheme.SoftBorder });
            var lblHint = new Label
            {
                Text = "Prioritized win-back outreach, uncontacted leads, service recovery alerts, and VIP loyalty actions",
                Location = new Point(16, 13),
                AutoSize = true,
                Font = UITheme.SmallFont,
                ForeColor = UITheme.TextMuted
            };
            actionBar.Controls.Add(lblHint);

            subTop.Controls.Add(kpiGrid);
            subTop.Controls.Add(actionBar);
            subTop.Controls.SetChildIndex(actionBar, 0);
            subTop.Controls.SetChildIndex(kpiGrid, 1);
            host.Controls.Add(subTop);

            var grid = CreateStyledGrid("All recommended CRM actions are up to date!");
            grid.Columns.Add("ActionType", "ActionType");
            grid.Columns["ActionType"]!.Visible = false;
            grid.Columns.Add("TargetId", "TargetId");
            grid.Columns["TargetId"]!.Visible = false;
            grid.Columns.Add("Priority", "Priority");
            grid.Columns.Add("Category", "Pillar");
            grid.Columns.Add("Target", "Customer / Prospect");
            grid.Columns.Add("Contact", "Contact");
            grid.Columns.Add("Insight", "BI Insight");
            grid.Columns.Add("Recommended", "Recommended Next Step");
            grid.Columns["Insight"]!.FillWeight = 160;
            grid.Columns["Recommended"]!.FillWeight = 140;
            grid.Columns.Add(new DataGridViewButtonColumn
            {
                Name = "ColExecute",
                HeaderText = "Execute",
                Text = "⚡ Execute Action",
                UseColumnTextForButtonValue = true,
                FillWeight = 95
            });

            var cardActions = UIComponents.CreateSectionCard(
                "Recommended Business Intelligence Actions Queue",
                "Click 'Execute Action' on any row to automatically log follow-ups, update leads, or award VIP loyalty points",
                grid,
                UITheme.PrimaryBurgundy);
            host.Controls.Add(cardActions);
            ArrangeCategoryChildren(host, subTop, cardActions);

            async Task LoadAsync()
            {
                var doc = await api.GetBiActionsAsync();
                if (isStale() || grid.IsDisposed || host.IsDisposed) return;

                kpiGrid.Controls.Clear();
                grid.Rows.Clear();
                if (!doc.HasValue) return;

                var root = doc.Value;
                if (root.TryGetProperty("summary", out var sum))
                {
                    int tot = sum.TryGetProperty("totalActions", out var ta) ? ta.GetInt32() : 0;
                    int wb = sum.TryGetProperty("winBackCount", out var wc) ? wc.GetInt32() : 0;
                    int ul = sum.TryGetProperty("uncontactedLeads", out var lc) ? lc.GetInt32() : 0;
                    int rec = sum.TryGetProperty("recoveryAlerts", out var ra) ? ra.GetInt32() : 0;

                    kpiGrid.Controls.Add(UIComponents.CreateKpiCard("Pending BI Actions", tot.ToString(), "Ready for one-click execution", UITheme.PrimaryBurgundy, "⚡"), 0, 0);
                    kpiGrid.Controls.Add(UIComponents.CreateKpiCard("Win-Back Candidates", wb.ToString(), "At-Risk & Dormant clients", UITheme.WarningAmber, "↻"), 1, 0);
                    kpiGrid.Controls.Add(UIComponents.CreateKpiCard("Uncontacted Leads", ul.ToString(), "New leads awaiting first touch", UITheme.InfoBlue, "🎯"), 2, 0);
                    kpiGrid.Controls.Add(UIComponents.CreateKpiCard("Service Recovery", rec.ToString(), "Reviews <= 3★ needing call", rec > 0 ? UITheme.DangerRed : UITheme.SuccessGreen, "★"), 3, 0);
                }

                if (root.TryGetProperty("actions", out var arr) && arr.ValueKind == JsonValueKind.Array)
                {
                    foreach (var a in arr.EnumerateArray())
                    {
                        string actType = a.GetProperty("actionType").GetString() ?? "";
                        int targetId = a.GetProperty("targetId").GetInt32();
                        string prio = a.GetProperty("priority").GetString() ?? "Medium";
                        string cat = a.GetProperty("category").GetString() ?? "";
                        string name = a.GetProperty("targetName").GetString() ?? "";
                        string contact = a.GetProperty("contact").GetString() ?? "";
                        string insight = a.GetProperty("insight").GetString() ?? "";
                        string recAct = a.GetProperty("recommendedAction").GetString() ?? "";

                        int idx = grid.Rows.Add(actType, targetId, prio, cat, name, contact, insight, recAct);
                        grid.Rows[idx].Cells["Priority"].Style.ForeColor = prio == "High" ? UITheme.DangerRed : (prio == "Medium" ? UITheme.WarningAmber : UITheme.SuccessGreen);
                        grid.Rows[idx].Cells["Priority"].Style.Font = UITheme.BoldBodyFont;
                    }
                }
            }

            grid.CellContentClick += async (s, e) =>
            {
                if (e.RowIndex < 0 || e.ColumnIndex != grid.Columns["ColExecute"]!.Index) return;
                var row = grid.Rows[e.RowIndex];
                string actType = row.Cells["ActionType"].Value?.ToString() ?? "";
                int targetId = Convert.ToInt32(row.Cells["TargetId"].Value);
                string targetName = row.Cells["Target"].Value?.ToString() ?? "";
                string stepDesc = row.Cells["Recommended"].Value?.ToString() ?? "";

                var confirm = MessageBox.Show(owner, $"Execute BI recommendation for '{targetName}'?\n\nAction: {stepDesc}", "Confirm BI Action", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                if (confirm != DialogResult.Yes) return;

                var (ok, msg) = await api.ExecuteBiActionAsync(actType, targetId);
                MessageBox.Show(owner, msg, ok ? "BI Action Executed" : "Notice", MessageBoxButtons.OK, ok ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
                if (ok) await LoadAsync();
            };

            await LoadAsync();
        }

        // =====================================================================
        // CATEGORY 5: CUSTOMER RETENTIONS (COHORTS, INACTIVITY RISK & LOYALTY)
        // =====================================================================
        private static async Task RenderCustomerRetentionsCategoryAsync(Form owner, Panel host, ApiClient api, bool canManage, Func<bool> isStale, int? branchId = null)
        {
            var subTop = new Panel { Dock = DockStyle.Top, Height = 308, BackColor = UITheme.SurfaceBg, Padding = new Padding(0, 4, 0, 4) };
            var kpiGrid = UIComponents.CreateKpiGrid(5, 132);
            var segBarHost = new Panel { Dock = DockStyle.Top, Height = 110, BackColor = UITheme.SurfaceBg };

            var filterBar = new Panel { Dock = DockStyle.Bottom, Height = 54, BackColor = UITheme.CardBg, Padding = new Padding(16, 10, 16, 10) };
            filterBar.Controls.Add(new Panel { Dock = DockStyle.Bottom, Height = 1, BackColor = UITheme.SoftBorder });

            var lblSeg = new Label { Text = "Lifecycle Stage:", Location = new Point(16, 14), AutoSize = true, Font = UITheme.BoldBodyFont, UseMnemonic = false };
            var cmbSeg = new ComboBox { Location = new Point(140, 11), Size = new Size(205, 26), DropDownStyle = ComboBoxStyle.DropDownList, Font = UITheme.BodyFont };
            cmbSeg.Items.AddRange(new object[] { "All", "Loyal Customer", "Returning Customer", "First-Time Customer", "New Customer", "Inactive / At-Risk", "Win-Back / Retention" });
            cmbSeg.SelectedIndex = 0;

            var lblCount = new Label
            {
                Text = "0 clients shown",
                Location = new Point(360, 13),
                AutoSize = true,
                Font = UITheme.BadgeFont,
                ForeColor = UITheme.PrimaryBurgundy,
                BackColor = UITheme.MutedRose,
                Padding = new Padding(10, 4, 10, 4),
                UseMnemonic = false
            };
            filterBar.Controls.AddRange(new Control[] { lblSeg, cmbSeg, lblCount });

            Button? btnGenerateWinBack = null;
            if (canManage)
            {
                var btnBulkEmail = UIComponents.CreateRoundedButton("✉ Send Bulk Email", UITheme.PrimaryBurgundy, Color.White, 160, 32);
                btnBulkEmail.Click += async (s, e) => await OperationalWorkflowViews.ShowBulkEmailCustomersDialogAsync(
                    owner,
                    api,
                    "We Miss Your Car! Exclusive Retention Offer from Mycarwash",
                    "Hello! Come back for a fresh wash this week and enjoy your loyalty points and exclusive member perks.");

                btnGenerateWinBack = UIComponents.CreateRoundedButton("⚡ Generate Win-Back Follow-ups", UITheme.GoldAccent, Color.Black, 240, 32);
                filterBar.Controls.AddRange(new Control[] { btnBulkEmail, btnGenerateWinBack });
            }

            UIComponents.ApplyDynamicFilterLayout(filterBar, leftPad: 16, gap: 10);
            void SyncRetentionTopHeight()
            {
                if (subTop.IsDisposed || filterBar.IsDisposed) return;
                int desired = kpiGrid.Height + segBarHost.Height + filterBar.Height + 12;
                if (subTop.Height != desired) subTop.Height = desired;
            }
            filterBar.SizeChanged += (_, _) => SyncRetentionTopHeight();
            SyncRetentionTopHeight();

            subTop.Controls.Add(segBarHost);
            subTop.Controls.Add(kpiGrid);
            subTop.Controls.Add(filterBar);
            subTop.Controls.SetChildIndex(filterBar, 0);
            subTop.Controls.SetChildIndex(segBarHost, 1);
            subTop.Controls.SetChildIndex(kpiGrid, 2);
            host.Controls.Add(subTop);

            var tabs = new TabControl { Dock = DockStyle.Fill, Font = UITheme.BoldSmallFont, Padding = new Point(14, 6) };
            var tabClients = new TabPage("Retention Watchlist & Loyalty Points");
            var tabCohorts = new TabPage("Segment Cohort & CLV Analysis");
            var tabLedger = new TabPage("Loyalty Points Ledger");
            tabs.TabPages.AddRange(new[] { tabClients, tabCohorts, tabLedger });

            var gridCust = CreateStyledGrid("No customers matched this retention segment.");
            gridCust.Columns.Add("CustId", "ID");
            gridCust.Columns["CustId"]!.Visible = false;
            gridCust.Columns.Add("Code", "Code");
            gridCust.Columns.Add("Name", "Customer Name");
            gridCust.Columns.Add("Phone", "Contact");
            gridCust.Columns.Add("Segment", "Retention Segment");
            gridCust.Columns.Add("Visits", "Washes");
            gridCust.Columns.Add("Spend", "Lifetime Spend");
            gridCust.Columns.Add("Inactive", "Days Inactive");
            gridCust.Columns.Add("Balance", "Points");
            gridCust.Columns.Add(UIComponents.CreateRowMenuColumn("ColRetActions", "Actions"));
            tabClients.Controls.Add(gridCust);

            var gridCohorts = CreateStyledGrid("No cohort breakdown available yet.");
            gridCohorts.Columns.Add("Segment", "Retention Segment");
            gridCohorts.Columns.Add("Count", "Customers");
            gridCohorts.Columns.Add("Share", "Portfolio Share");
            gridCohorts.Columns.Add("AvgVisits", "Avg Washes");
            gridCohorts.Columns.Add("Revenue", "Segment Revenue");
            gridCohorts.Columns.Add("AvgClv", "Avg CLV");
            gridCohorts.Columns.Add("Strategy", "Recommended Retention Playbook");
            gridCohorts.Columns["Strategy"]!.FillWeight = 200;
            tabCohorts.Controls.Add(gridCohorts);

            var gridLedger = CreateStyledGrid("No loyalty point transactions recorded yet.");
            gridLedger.Columns.Add("Date", "Date (UTC)");
            gridLedger.Columns.Add("Customer", "Customer");
            gridLedger.Columns.Add("Type", "Type");
            gridLedger.Columns.Add("Points", "Points");
            gridLedger.Columns.Add("Reward", "Reward / Milestone");
            gridLedger.Columns.Add("Notes", "Notes");
            tabLedger.Controls.Add(gridLedger);

            var pnlBody = UIComponents.CreateCardSurface(new Padding(12));
            UIComponents.GetCardInner(pnlBody).Controls.Add(tabs);
            host.Controls.Add(pnlBody);
            ArrangeCategoryChildren(host, subTop, pnlBody);

            async Task LoadAsync(string segment)
            {
                var doc = await api.GetBiRetentionsAsync(segment, branchId);
                if (isStale() || gridCust.IsDisposed || host.IsDisposed) return;

                gridCust.Rows.Clear();
                gridCohorts.Rows.Clear();
                gridLedger.Rows.Clear();
                kpiGrid.Controls.Clear();
                segBarHost.Controls.Clear();

                if (!doc.HasValue) return;
                var root = doc.Value;

                if (root.TryGetProperty("summary", out var sum))
                {
                    double retRate = sum.TryGetProperty("retentionRatePercent", out var rr) ? rr.GetDouble() : 0;
                    decimal avgClv = sum.TryGetProperty("avgClv", out var clv) ? clv.GetDecimal() : 0m;
                    int loyal = sum.TryGetProperty("loyalCount", out var lc) ? lc.GetInt32() : (sum.TryGetProperty("vipCount", out var v) ? v.GetInt32() : 0);
                    int returning = sum.TryGetProperty("returningCount", out var rc) ? rc.GetInt32() : (sum.TryGetProperty("regularCount", out var r) ? r.GetInt32() : 0);
                    int firstTime = sum.TryGetProperty("firstTimeCount", out var ftc) ? ftc.GetInt32() : 0;
                    int neu = sum.TryGetProperty("newCount", out var n) ? n.GetInt32() : 0;
                    int inactive = sum.TryGetProperty("inactiveCount", out var ic) ? ic.GetInt32() : (sum.TryGetProperty("atRiskCount", out var ar) ? ar.GetInt32() : 0);
                    int winBack = sum.TryGetProperty("winBackCount", out var wbc) ? wbc.GetInt32() : (sum.TryGetProperty("dormantCount", out var dm) ? dm.GetInt32() : 0);
                    int pts = sum.TryGetProperty("totalPointsAvailable", out var pt) ? pt.GetInt32() : 0;
                    int openWb = sum.TryGetProperty("openWinBackFollowUps", out var ow) ? ow.GetInt32() : 0;

                    kpiGrid.Controls.Add(UIComponents.CreateKpiCard("Retention Rate", $"{retRate:F1}%", "2+ qualifying paid washes", UITheme.SuccessGreen, "🛡"), 0, 0);
                    kpiGrid.Controls.Add(UIComponents.CreateKpiCard("Average CLV", $"₱{avgClv:N0}", "Lifetime value per client", UITheme.PrimaryBurgundy, "₱"), 1, 0);
                    kpiGrid.Controls.Add(UIComponents.CreateKpiCard("Loyal & Returning", $"{loyal + returning}", $"{loyal} Loyal • {returning} Returning", UITheme.GoldAccent, "★"), 2, 0);
                    kpiGrid.Controls.Add(UIComponents.CreateKpiCard("Churn & Win-Back", $"{inactive + winBack}", $"{inactive} Inactive • {winBack} Win-Back", (inactive + winBack) > 0 ? UITheme.WarningAmber : UITheme.SuccessGreen, "!"), 3, 0);
                    kpiGrid.Controls.Add(UIComponents.CreateKpiCard("Loyalty Points Pool", $"{pts:N0} pts", $"{openWb} active win-backs", UITheme.InfoBlue, "◆"), 4, 0);

                    segBarHost.Controls.Add(UIComponents.CreateSegmentedBar("Customer Retention Lifecycle Mix", new List<(string, int, Color)>
                    {
                        ("Loyal", loyal, UITheme.GoldAccent),
                        ("Returning", returning, UITheme.SuccessGreen),
                        ("First-Time", firstTime, UITheme.InfoBlue),
                        ("New", neu, UITheme.PrimaryBurgundy),
                        ("Inactive / At-Risk", inactive, UITheme.WarningAmber),
                        ("Win-Back", winBack, UITheme.DangerRed)
                    }));
                }

                int rowCnt = 0;
                if (root.TryGetProperty("customers", out var cArr) && cArr.ValueKind == JsonValueKind.Array)
                {
                    foreach (var c in cArr.EnumerateArray())
                    {
                        int id = c.GetProperty("customerId").GetInt32();
                        string code = c.GetProperty("customerCode").GetString() ?? "";
                        string name = c.GetProperty("customerName").GetString() ?? "";
                        string phone = c.GetProperty("contactNumber").GetString() ?? "";
                        string seg = c.GetProperty("segment").GetString() ?? "New";
                        int visits = c.GetProperty("visitCount").GetInt32();
                        decimal spent = c.GetProperty("totalSpent").GetDecimal();
                        int days = c.GetProperty("daysSinceLastVisit").GetInt32();
                        int bal = c.GetProperty("pointsBalance").GetInt32();

                        int idx = gridCust.Rows.Add(id, code, name, phone, seg, visits, $"₱{spent:N2}", $"{days}d", $"{bal} pts");
                        gridCust.Rows[idx].Tag = bal;
                        rowCnt++;
                    }
                }
                lblCount.Text = $"{rowCnt} client{(rowCnt == 1 ? "" : "s")} shown";

                if (root.TryGetProperty("cohorts", out var cohArr) && cohArr.ValueKind == JsonValueKind.Array)
                {
                    foreach (var co in cohArr.EnumerateArray())
                    {
                        gridCohorts.Rows.Add(
                            co.GetProperty("segment").GetString() ?? "",
                            co.GetProperty("customers").GetInt32(),
                            $"{co.GetProperty("sharePercent").GetDouble():F1}%",
                            co.GetProperty("avgVisits").GetDouble().ToString("F1"),
                            $"₱{co.GetProperty("totalRevenue").GetDecimal():N2}",
                            $"₱{co.GetProperty("avgClv").GetDecimal():N2}",
                            co.GetProperty("recommendedStrategy").GetString() ?? "");
                    }
                }

                if (root.TryGetProperty("recentTransactions", out var txArr) && txArr.ValueKind == JsonValueKind.Array)
                {
                    foreach (var t in txArr.EnumerateArray())
                    {
                        string dt = t.TryGetProperty("createdAt", out var ca) && ca.TryGetDateTime(out var dtv) ? dtv.ToString("yyyy-MM-dd HH:mm") : "";
                        int delta = t.TryGetProperty("pointsDelta", out var pd) ? pd.GetInt32() : 0;
                        int idx = gridLedger.Rows.Add(
                            dt,
                            t.TryGetProperty("customerName", out var cn) ? cn.GetString() ?? "" : "",
                            t.TryGetProperty("transactionType", out var tt) ? tt.GetString() ?? "" : "",
                            delta >= 0 ? $"+{delta} pts" : $"{delta} pts",
                            t.TryGetProperty("rewardTitle", out var rw) ? rw.GetString() ?? "" : "",
                            t.TryGetProperty("notes", out var nt) ? nt.GetString() ?? "" : "");
                        gridLedger.Rows[idx].Cells["Points"].Style.ForeColor = delta >= 0 ? UITheme.SuccessGreen : UITheme.DangerRed;
                        gridLedger.Rows[idx].Cells["Points"].Style.Font = UITheme.BoldBodyFont;
                    }
                }
            }

            gridCust.CellContentClick += (s, e) =>
            {
                if (e.RowIndex < 0 || e.ColumnIndex != gridCust.Columns["ColRetActions"]!.Index) return;
                var row = gridCust.Rows[e.RowIndex];
                int custId = Convert.ToInt32(row.Cells["CustId"].Value);
                string custName = row.Cells["Name"].Value?.ToString() ?? "";
                int currentBal = row.Tag is int b ? b : 0;

                var items = new List<(string Label, Action OnClick, Color? ForeColor)>
                {
                    ("🎁 Redeem Points", () => owner.BeginInvoke(async () =>
                    {
                        if (currentBal < 10)
                        {
                            MessageBox.Show(owner, $"{custName} currently has {currentBal} pts. Customers earn 2 to 5 pts per completed paid wash based on service price.", "Insufficient Points", MessageBoxButtons.OK, MessageBoxIcon.Information);
                            return;
                        }
                        var okDlg = MessageBox.Show(owner, $"Redeem 20 points for 'Free Interior Vacuum / Wax Upgrade' for {custName} (Balance: {currentBal} pts)?", "Redeem Loyalty Points", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                        if (okDlg == DialogResult.Yes)
                        {
                            int ptsToUse = Math.Min(20, currentBal);
                            var (ok, msg) = await api.RedeemLoyaltyPointsAsync(custId, ptsToUse, "Retention Loyalty Reward");
                            MessageBox.Show(owner, msg, ok ? "Redeemed" : "Error", MessageBoxButtons.OK, ok ? MessageBoxIcon.Information : MessageBoxIcon.Error);
                            if (ok) await LoadAsync(cmbSeg.SelectedItem?.ToString() ?? "All");
                        }
                    }), UITheme.SuccessGreen)
                };

                if (canManage)
                {
                    items.Add(("★ Award +20 Bonus Pts", () => owner.BeginInvoke(async () =>
                    {
                        var okDlg = MessageBox.Show(owner, $"Award +20 VIP Appreciation Bonus Points to {custName}?", "Award Bonus Points", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                        if (okDlg == DialogResult.Yes)
                        {
                            var (ok, msg) = await api.AwardBonusLoyaltyPointsAsync(custId, 20, "Retention Appreciation Bonus");
                            MessageBox.Show(owner, msg, ok ? "Awarded" : "Error", MessageBoxButtons.OK, ok ? MessageBoxIcon.Information : MessageBoxIcon.Error);
                            if (ok) await LoadAsync(cmbSeg.SelectedItem?.ToString() ?? "All");
                        }
                    }), UITheme.PrimaryBurgundy));
                }

                UIComponents.ShowRowActionMenu(gridCust, e.RowIndex, e.ColumnIndex, items.ToArray());
            };

            cmbSeg.SelectedIndexChanged += async (s, e) => await LoadAsync(cmbSeg.SelectedItem?.ToString() ?? "All");
            if (btnGenerateWinBack != null)
            {
                btnGenerateWinBack.Click += async (s, e) =>
                {
                    var (ok, msg) = await api.GenerateTenantFollowUpsAsync();
                    MessageBox.Show(owner, msg, ok ? "Win-Back Follow-ups" : "Notice", MessageBoxButtons.OK, ok ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
                    await LoadAsync(cmbSeg.SelectedItem?.ToString() ?? "All");
                };
            }

            await LoadAsync("All");
        }
    }
}
