using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows.Forms;
using Carwash.Desktop.Services;
using Carwash.Desktop.UI;

namespace Carwash.Desktop.Views
{
    public class BusinessIntelligenceView : UserControl
    {
        private readonly ApiClient _api;
        private readonly Panel _tabBody;
        private readonly List<Button> _tabButtons = new();
        private string _activeTab = "KPI";

        private JsonElement? _overviewCache;
        private JsonElement? _reportsCache;
        private JsonElement? _actionsCache;

        public BusinessIntelligenceView(ApiClient api)
        {
            _api = api;
            Dock = DockStyle.Fill;
            BackColor = UITheme.SurfaceBg;

            var btnRefresh = UIComponents.CreateRoundedButton("↻ Refresh BI", UITheme.PrimaryBurgundy, Color.White, 145, 36);
            btnRefresh.Click += async (_, _) => await RefreshAllAsync();

            var topPanel = UIComponents.CreatePageHeader(
                "Platform Business Intelligence",
                "SaaS recurring revenue, cross-tenant wash volume, subscription health, and executive BI actions",
                "📊",
                btnRefresh,
                "★ PLATFORM BI",
                isGoldBadge: true);

            // Tab Strip
            var tabBar = new Panel
            {
                Dock = DockStyle.Top,
                Height = 56,
                BackColor = UITheme.CardBg,
                Padding = new Padding(20, 10, 20, 10)
            };
            tabBar.Controls.Add(new Panel { Dock = DockStyle.Bottom, Height = 1, BackColor = UITheme.SoftBorder });

            void AddTab(string key, string text)
            {
                var b = UIComponents.CreateRoundedButton(text, UITheme.CardBg, UITheme.PrimaryBurgundy, 175, 34, outline: true);
                b.Tag = key;
                b.Click += async (_, _) =>
                {
                    _activeTab = key;
                    StyleTabs();
                    await RenderActiveTabAsync();
                };
                _tabButtons.Add(b);
                tabBar.Controls.Add(b);
            }

            AddTab("KPI", "📊 KPI Dashboard");
            AddTab("Graphs", "📈 Platform Graphs");
            AddTab("Reports", "📄 BI Reports (PDF)");
            AddTab("Actions", "⚡ Platform Actions");
            UIComponents.ApplyDynamicFilterLayout(tabBar, leftPad: 20, gap: 10);

            _tabBody = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = UITheme.SurfaceBg,
                Padding = new Padding(18, 12, 18, 18),
                AutoScroll = true
            };
            UIComponents.EnableDoubleBuffering(_tabBody);

            Controls.Add(_tabBody);
            Controls.Add(tabBar);
            Controls.Add(topPanel);
            _tabBody.BringToFront();

            StyleTabs();
            Load += async (_, _) => await RefreshAllAsync();
        }

        private void StyleTabs()
        {
            foreach (var b in _tabButtons)
            {
                bool active = string.Equals(b.Tag?.ToString(), _activeTab, StringComparison.OrdinalIgnoreCase);
                b.BackColor = active ? UITheme.PrimaryBurgundy : UITheme.CardBg;
                b.ForeColor = active ? Color.White : UITheme.PrimaryBurgundy;
                b.Invalidate();
            }
        }

        public async Task RefreshAllAsync()
        {
            UseWaitCursor = true;
            try
            {
                var t1 = _api.GetSuperAdminBiOverviewAsync();
                var t2 = _api.GetSuperAdminBiReportsAsync();
                var t3 = _api.GetSuperAdminBiActionsAsync();
                await Task.WhenAll(t1, t2, t3);
                _overviewCache = t1.Result;
                _reportsCache = t2.Result;
                _actionsCache = t3.Result;
                await RenderActiveTabAsync();
            }
            finally
            {
                if (!IsDisposed) UseWaitCursor = false;
            }
        }

        private Task RenderActiveTabAsync()
        {
            if (IsDisposed || _tabBody.IsDisposed) return Task.CompletedTask;
            _tabBody.SuspendLayout();
            _tabBody.Controls.Clear();

            switch (_activeTab)
            {
                case "Graphs":
                    RenderGraphsTab();
                    break;
                case "Reports":
                    RenderReportsTab();
                    break;
                case "Actions":
                    RenderActionsTab();
                    break;
                default:
                    RenderKpiTab();
                    break;
            }

            _tabBody.ResumeLayout(true);
            return Task.CompletedTask;
        }

        private void RenderKpiTab()
        {
            if (!_overviewCache.HasValue || !_overviewCache.Value.TryGetProperty("kpis", out var kpis))
            {
                _tabBody.Controls.Add(new Label
                {
                    Text = "Unable to load Super Admin BI metrics. Please click Refresh BI.",
                    Font = UITheme.BodyFont,
                    ForeColor = UITheme.TextMuted,
                    Dock = DockStyle.Fill,
                    TextAlign = ContentAlignment.MiddleCenter
                });
                return;
            }

            decimal mrr = GetDec(kpis, "mrr");
            decimal arr = GetDec(kpis, "arr");
            decimal collected = GetDec(kpis, "totalCollected");
            double collRate = GetDbl(kpis, "collectionRate");
            int activeTenants = GetInt(kpis, "activeTenants");
            int totalTenants = GetInt(kpis, "totalTenants");
            int washTx = GetInt(kpis, "platformWashTransactions");
            decimal gmv = GetDec(kpis, "platformGmv");
            int custs = GetInt(kpis, "platformCustomers");
            int expiring = GetInt(kpis, "expiringSoon");

            var row1 = UIComponents.CreateKpiGrid(4, 118);
            row1.Dock = DockStyle.Top;
            row1.Controls.Add(UIComponents.CreateKpiCard("Monthly Recurring Revenue", $"₱{mrr:N0}", $"ARR: ₱{arr:N0} / yr", UITheme.PrimaryBurgundy, "💰"), 0, 0);
            row1.Controls.Add(UIComponents.CreateKpiCard("Subscription Collected", $"₱{collected:N0}", $"Collection Rate: {collRate:N1}%", UITheme.SuccessGreen, "✅"), 1, 0);
            row1.Controls.Add(UIComponents.CreateKpiCard("Platform Wash Volume", $"{washTx:N0}", $"Across {activeTenants}/{totalTenants} active tenants", UITheme.InfoBlue, "🚗"), 2, 0);
            row1.Controls.Add(UIComponents.CreateKpiCard("Platform Gross GMV", $"₱{gmv:N0}", $"{custs:N0} active carwash customers", UITheme.GoldAccent, "🏆"), 3, 0);

            var spacer = new Panel { Dock = DockStyle.Top, Height = 12, BackColor = Color.Transparent };

            var grid = UIComponents.CreateModernGrid("No tenant telemetry available.");
            grid.Columns.Add("Code", "Tenant Code");
            grid.Columns.Add("Name", "Company Name");
            grid.Columns.Add("Plan", "Subscription Tier");
            grid.Columns.Add("Branches", "Branches");
            grid.Columns.Add("Customers", "Active Customers");
            grid.Columns.Add("Bookings", "Total Washes");
            grid.Columns.Add("GMV", "Gross Wash Volume");
            grid.Columns.Add("Rating", "Avg Rating");

            if (_overviewCache.Value.TryGetProperty("tenantComparison", out var tc) && tc.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in tc.EnumerateArray())
                {
                    grid.Rows.Add(
                        GetStr(item, "companyCode"),
                        GetStr(item, "label"),
                        GetStr(item, "planName"),
                        GetInt(item, "branches"),
                        GetInt(item, "customers").ToString("N0"),
                        GetInt(item, "bookings").ToString("N0"),
                        $"₱{GetDec(item, "gmv"):N2}",
                        $"{GetDbl(item, "avgRating"):N2} / 5.0");
                }
            }

            var scorecard = UIComponents.CreateSectionCard(
                "Cross-Tenant Performance & Adoption Scorecard",
                $"Live operational rollup across all tenant databases  •  Expiring within 30 days: {expiring}",
                grid,
                UITheme.GoldAccent);
            scorecard.Dock = DockStyle.Fill;

            _tabBody.Controls.Add(scorecard);
            _tabBody.Controls.Add(spacer);
            _tabBody.Controls.Add(row1);
        }

        private void RenderGraphsTab()
        {
            if (!_overviewCache.HasValue)
            {
                _tabBody.Controls.Add(new Label { Text = "No graph data available.", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter });
                return;
            }

            var root = _overviewCache.Value;

            // Extract 4 datasets
            var trendPts = new List<(string Label, double Value)>();
            if (root.TryGetProperty("monthlySubscriptionRevenue", out var mr) && mr.ValueKind == JsonValueKind.Array)
            {
                foreach (var el in mr.EnumerateArray())
                    trendPts.Add((GetStr(el, "label"), (double)GetDec(el, "value")));
            }

            var tierPts = new List<(string Label, double Value)>();
            if (root.TryGetProperty("tierDistribution", out var td) && td.ValueKind == JsonValueKind.Array)
            {
                foreach (var el in td.EnumerateArray())
                    tierPts.Add((GetStr(el, "label"), (double)GetDec(el, "mrr") > 0 ? (double)GetDec(el, "mrr") : GetInt(el, "count")));
            }

            var tenantPts = new List<(string Label, double Value)>();
            if (root.TryGetProperty("tenantComparison", out var tc) && tc.ValueKind == JsonValueKind.Array)
            {
                foreach (var el in tc.EnumerateArray())
                    tenantPts.Add((GetStr(el, "label"), (double)GetDec(el, "gmv")));
            }

            var healthPts = new List<(string Label, double Value)>();
            if (root.TryGetProperty("paymentHealth", out var ph) && ph.ValueKind == JsonValueKind.Array)
            {
                foreach (var el in ph.EnumerateArray())
                    healthPts.Add((GetStr(el, "label"), GetInt(el, "value")));
            }

            var grid2x2 = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 2,
                BackColor = Color.Transparent
            };
            grid2x2.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            grid2x2.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            grid2x2.RowStyles.Add(new RowStyle(SizeType.Percent, 50f));
            grid2x2.RowStyles.Add(new RowStyle(SizeType.Percent, 50f));

            grid2x2.Controls.Add(BuildClickableChartCard("1. Monthly Subscription Revenue Trend", "12-month SaaS billing trajectory (Click to expand)", "Line", trendPts, "₱"), 0, 0);
            grid2x2.Controls.Add(BuildClickableChartCard("2. MRR Share by Subscription Tier", "Basic vs Platinum vs Gold plan mix (Click to expand)", "Donut", tierPts, "₱"), 1, 0);
            grid2x2.Controls.Add(BuildClickableChartCard("3. Cross-Tenant Wash GMV Comparison", "Gross carwash revenue across Tenant A, B, and C (Click to expand)", "Bar", tenantPts, "₱"), 0, 1);
            grid2x2.Controls.Add(BuildClickableChartCard("4. Subscription Invoice Collection Health", "Paid vs Pending vs Due vs Overdue invoices (Click to expand)", "HBar", healthPts, ""), 1, 1);

            _tabBody.Controls.Add(grid2x2);
        }

        private Panel BuildClickableChartCard(string title, string subtitle, string chartType, List<(string Label, double Value)> data, string valuePrefix)
        {
            var canvas = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = UITheme.CardBg,
                Cursor = Cursors.Hand
            };
            UIComponents.EnableDoubleBuffering(canvas);
            canvas.Paint += (_, e) => DrawChart(e.Graphics, canvas.ClientRectangle, chartType, data, valuePrefix, isZoomed: false);
            canvas.Resize += (_, _) => canvas.Invalidate();
            canvas.Click += (_, _) => OpenExpandedChartDialog(title, subtitle, chartType, data, valuePrefix);

            var card = UIComponents.CreateSectionCard(title, subtitle, canvas, UITheme.PrimaryBurgundy);
            card.Cursor = Cursors.Hand;
            return card;
        }

        private void OpenExpandedChartDialog(string title, string subtitle, string chartType, List<(string Label, double Value)> data, string valuePrefix)
        {
            var ownerForm = FindForm();
            var wa = (ownerForm != null ? Screen.FromControl(ownerForm) : Screen.FromPoint(Cursor.Position)).WorkingArea;
            int w = Math.Clamp((int)(wa.Width * 0.76), Math.Min(960, wa.Width - 60), Math.Min(1480, wa.Width - 80));
            int h = Math.Clamp((int)(wa.Height * 0.78), Math.Min(640, wa.Height - 60), Math.Min(1000, wa.Height - 80));
            using var dlg = UIComponents.CreateModalDialog(ownerForm, title, w, h);

            var btnPdf = UIComponents.CreateRoundedButton("📄 Export Chart Data PDF", UITheme.SuccessGreen, Color.White, 195, 34);
            btnPdf.Click += (_, _) =>
            {
                var headers = new List<string> { "Category / Period", "Value" };
                var rows = data.Select(d => new List<string>
                {
                    d.Label,
                    valuePrefix == "₱" ? $"PHP {d.Value:N2}" : d.Value.ToString("N0")
                }).ToList();
                PdfExportHelper.ExportTableToPdf(dlg, title, subtitle, headers, rows, "SuperAdmin_BI_Chart");
            };

            var hdr = UIComponents.CreatePageHeader(title, subtitle, "📈", btnPdf, "EXPANDED VIEW", isGoldBadge: true);

            var zoomCanvas = new Panel { Dock = DockStyle.Fill, BackColor = UITheme.CardBg, Padding = new Padding(16) };
            UIComponents.EnableDoubleBuffering(zoomCanvas);
            zoomCanvas.Paint += (_, e) => DrawChart(e.Graphics, zoomCanvas.ClientRectangle, chartType, data, valuePrefix, isZoomed: true);
            zoomCanvas.Resize += (_, _) => zoomCanvas.Invalidate();

            dlg.Controls.Add(zoomCanvas);
            dlg.Controls.Add(hdr);
            zoomCanvas.BringToFront();
            dlg.ShowDialog(FindForm());
        }

        private static void DrawChart(Graphics g, Rectangle bounds, string chartType, List<(string Label, double Value)> data, string prefix, bool isZoomed)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(UITheme.CardBg);

            if (data.Count == 0 || data.All(d => d.Value <= 0))
            {
                TextRenderer.DrawText(g, "No data points yet.", UITheme.BodyFont, bounds, UITheme.TextMuted,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                return;
            }

            Color[] palette =
            {
                UITheme.PrimaryBurgundy,
                UITheme.GoldAccent,
                UITheme.InfoBlue,
                UITheme.SuccessGreen,
                UITheme.WarningAmber,
                Color.FromArgb(139, 92, 246)
            };

            int padL = isZoomed ? 76 : 56;
            int padR = isZoomed ? 36 : 22;
            int padT = isZoomed ? 28 : 18;
            int padB = isZoomed ? 56 : 42;
            var plot = new Rectangle(bounds.X + padL, bounds.Y + padT, Math.Max(60, bounds.Width - padL - padR), Math.Max(60, bounds.Height - padT - padB));
            double maxVal = Math.Max(1.0, data.Max(d => d.Value));
            using var gridPen = new Pen(Color.FromArgb(232, 236, 242), 1f);
            using var axisFont = new Font("Segoe UI", isZoomed ? 9f : 8f, FontStyle.Regular);
            using var valFont = new Font("Segoe UI", isZoomed ? 9f : 7.8f, FontStyle.Bold);

            if (chartType == "Donut")
            {
                double sum = data.Sum(d => Math.Max(0, d.Value));
                int dia = Math.Max(80, Math.Min(plot.Height, plot.Width / 2) - 10);
                var pieRect = new Rectangle(bounds.X + 24, bounds.Y + (bounds.Height - dia) / 2, dia, dia);
                float start = -90f;
                for (int i = 0; i < data.Count; i++)
                {
                    float sweep = (float)(data[i].Value / sum * 360.0);
                    using var br = new SolidBrush(palette[i % palette.Length]);
                    g.FillPie(br, pieRect, start, Math.Max(1f, sweep));
                    start += sweep;
                }
                int hole = (int)(dia * 0.52);
                var holeRect = new Rectangle(pieRect.X + (dia - hole) / 2, pieRect.Y + (dia - hole) / 2, hole, hole);
                using (var whiteBr = new SolidBrush(UITheme.CardBg)) g.FillEllipse(whiteBr, holeRect);
                string centerTxt = prefix == "₱" ? $"₱{sum:N0}" : $"{sum:N0}";
                TextRenderer.DrawText(g, centerTxt, valFont, holeRect, UITheme.PrimaryBurgundy,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);

                int legX = pieRect.Right + 24;
                int legY = pieRect.Top + 10;
                for (int i = 0; i < data.Count; i++)
                {
                    using var br = new SolidBrush(palette[i % palette.Length]);
                    g.FillRectangle(br, legX, legY + 3, 12, 12);
                    double pct = sum > 0 ? data[i].Value * 100.0 / sum : 0;
                    string lbl = $"{data[i].Label}: {(prefix == "₱" ? $"₱{data[i].Value:N0}" : data[i].Value.ToString("N0"))} ({pct:N1}%)";
                    TextRenderer.DrawText(g, lbl, axisFont, new Rectangle(legX + 18, legY, Math.Max(80, bounds.Right - legX - 24), 22),
                        UITheme.TextDark, TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
                    legY += isZoomed ? 30 : 24;
                }
                return;
            }

            if (chartType == "HBar")
            {
                int rowH = Math.Max(26, plot.Height / Math.Max(1, data.Count));
                int labelW = isZoomed ? 160 : 120;
                int barStartX = bounds.X + labelW + 12;
                int maxBarW = Math.Max(40, bounds.Right - barStartX - 70);
                for (int i = 0; i < data.Count; i++)
                {
                    int y = plot.Top + i * rowH + 4;
                    int bh = Math.Max(16, rowH - 12);
                    TextRenderer.DrawText(g, data[i].Label, axisFont, new Rectangle(bounds.X + 8, y, labelW, bh),
                        UITheme.TextDark, TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
                    int bw = Math.Max(4, (int)(data[i].Value / maxVal * maxBarW));
                    var r = new Rectangle(barStartX, y, bw, bh);
                    using var path = UIComponents.GetRoundedRect(r, 4);
                    using var br = new SolidBrush(palette[i % palette.Length]);
                    g.FillPath(br, path);
                    TextRenderer.DrawText(g, $"{prefix}{data[i].Value:N0}", valFont, new Rectangle(r.Right + 6, y, 60, bh),
                        UITheme.TextDark, TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
                }
                return;
            }

            // Grid lines for Line & Vertical Bar
            for (int step = 0; step <= 4; step++)
            {
                int gy = plot.Bottom - (int)(plot.Height * step / 4.0);
                g.DrawLine(gridPen, plot.Left, gy, plot.Right, gy);
                double gv = maxVal * step / 4.0;
                string gLbl = prefix == "₱" ? (gv >= 1000 ? $"₱{gv / 1000:N0}k" : $"₱{gv:N0}") : gv.ToString("N0");
                TextRenderer.DrawText(g, gLbl, axisFont, new Rectangle(bounds.X + 2, gy - 9, padL - 6, 18),
                    UITheme.TextMuted, TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
            }

            if (chartType == "Line")
            {
                var pts = new List<PointF>();
                float stepX = data.Count > 1 ? (float)plot.Width / (data.Count - 1) : plot.Width / 2f;
                for (int i = 0; i < data.Count; i++)
                {
                    float px = data.Count > 1 ? plot.Left + i * stepX : plot.Left + plot.Width / 2f;
                    float py = plot.Bottom - (float)(data[i].Value / maxVal * plot.Height);
                    pts.Add(new PointF(px, py));
                }
                if (pts.Count > 1)
                {
                    var poly = new List<PointF>(pts) { new PointF(pts[^1].X, plot.Bottom), new PointF(pts[0].X, plot.Bottom) };
                    using var areaBr = new SolidBrush(Color.FromArgb(35, UITheme.PrimaryBurgundy));
                    g.FillPolygon(areaBr, poly.ToArray());
                    using var linePen = new Pen(UITheme.PrimaryBurgundy, 2.5f);
                    g.DrawLines(linePen, pts.ToArray());
                }
                for (int i = 0; i < pts.Count; i++)
                {
                    using var dotBr = new SolidBrush(UITheme.GoldAccent);
                    g.FillEllipse(dotBr, pts[i].X - 4, pts[i].Y - 4, 8, 8);
                    if (isZoomed || i % 2 == 0 || i == pts.Count - 1)
                    {
                        TextRenderer.DrawText(g, data[i].Label, axisFont, new Rectangle((int)pts[i].X - 24, plot.Bottom + 6, 48, 20),
                            UITheme.TextMuted, TextFormatFlags.HorizontalCenter);
                    }
                }
                return;
            }

            // Vertical Bar Chart
            int slotW = Math.Max(28, plot.Width / Math.Max(1, data.Count));
            int barW = Math.Clamp((int)(slotW * 0.56), 18, isZoomed ? 84 : 58);
            for (int i = 0; i < data.Count; i++)
            {
                int cx = plot.Left + i * slotW + slotW / 2;
                int bh = Math.Max(4, (int)(data[i].Value / maxVal * plot.Height));
                var r = new Rectangle(cx - barW / 2, plot.Bottom - bh, barW, bh);
                using var path = UIComponents.GetRoundedRect(r, 5);
                using var br = new SolidBrush(palette[i % palette.Length]);
                g.FillPath(br, path);

                string vTxt = prefix == "₱" ? $"₱{data[i].Value:N0}" : data[i].Value.ToString("N0");
                TextRenderer.DrawText(g, vTxt, valFont, new Rectangle(cx - slotW / 2, r.Top - 18, slotW, 18),
                    UITheme.PrimaryBurgundy, TextFormatFlags.HorizontalCenter);
                TextRenderer.DrawText(g, data[i].Label, axisFont, new Rectangle(cx - slotW / 2, plot.Bottom + 6, slotW, 24),
                    UITheme.TextDark, TextFormatFlags.HorizontalCenter | TextFormatFlags.EndEllipsis);
            }
        }

        private void RenderReportsTab()
        {
            var bar = new Panel { Dock = DockStyle.Top, Height = 56, BackColor = UITheme.CardBg };
            var lbl = new Label { Text = "Executive Report:", Font = UITheme.BoldSmallFont, ForeColor = UITheme.TextDark, AutoSize = true };
            var cmbReport = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = UITheme.BodyFont,
                Width = 310
            };
            cmbReport.Items.AddRange(new object[]
            {
                "Tenant Adoption & Wash Revenue Report",
                "Subscription Tier & MRR Performance Report",
                "Subscription Billing & Renewal Health Report"
            });
            cmbReport.SelectedIndex = 0;

            var btnPdf = UIComponents.CreateRoundedButton("📄 Export Report PDF", UITheme.SuccessGreen, Color.White, 175, 34);
            bar.Controls.AddRange(new Control[] { lbl, cmbReport, btnPdf });
            UIComponents.ApplyDynamicFilterLayout(bar, leftPad: 16, gap: 12);

            var grid = UIComponents.CreateModernGrid("No report rows found.");

            void PopulateReport()
            {
                grid.Columns.Clear();
                grid.Rows.Clear();
                if (!_reportsCache.HasValue) return;
                var root = _reportsCache.Value;

                if (cmbReport.SelectedIndex == 0 && root.TryGetProperty("tenantAdoptionReport", out var r0))
                {
                    grid.Columns.Add("Code", "Tenant Code");
                    grid.Columns.Add("Name", "Company Name");
                    grid.Columns.Add("Plan", "Plan Tier");
                    grid.Columns.Add("Branches", "Branches");
                    grid.Columns.Add("Customers", "Active Customers");
                    grid.Columns.Add("Bookings", "Total Bookings");
                    grid.Columns.Add("GMV", "Gross Wash Volume");
                    grid.Columns.Add("Rating", "Avg Rating");
                    grid.Columns.Add("Status", "Status");
                    foreach (var el in r0.EnumerateArray())
                    {
                        grid.Rows.Add(GetStr(el, "companyCode"), GetStr(el, "companyName"), GetStr(el, "planName"),
                            GetInt(el, "branches"), GetInt(el, "activeCustomers"), GetInt(el, "totalBookings"),
                            $"₱{GetDec(el, "grossWashVolume"):N2}", $"{GetDbl(el, "avgRating"):N2}", GetStr(el, "status"));
                    }
                }
                else if (cmbReport.SelectedIndex == 1 && root.TryGetProperty("tierPerformanceReport", out var r1))
                {
                    grid.Columns.Add("Plan", "Subscription Plan");
                    grid.Columns.Add("Tenants", "Tenants");
                    grid.Columns.Add("Branches", "Total Branches");
                    grid.Columns.Add("MRR", "Monthly MRR");
                    grid.Columns.Add("ARR", "Annual ARR");
                    grid.Columns.Add("Bookings", "Platform Bookings");
                    grid.Columns.Add("GMV", "Platform Wash GMV");
                    foreach (var el in r1.EnumerateArray())
                    {
                        grid.Rows.Add(GetStr(el, "planName"), GetInt(el, "tenantCount"), GetInt(el, "totalBranches"),
                            $"₱{GetDec(el, "monthlyMrr"):N2}", $"₱{GetDec(el, "annualArr"):N2}",
                            GetInt(el, "totalBookings"), $"₱{GetDec(el, "totalGmv"):N2}");
                    }
                }
                else if (root.TryGetProperty("billingHealthReport", out var r2))
                {
                    grid.Columns.Add("Code", "Tenant Code");
                    grid.Columns.Add("Name", "Company Name");
                    grid.Columns.Add("Plan", "Plan");
                    grid.Columns.Add("Status", "Sub Status");
                    grid.Columns.Add("Start", "Start Date");
                    grid.Columns.Add("End", "End Date");
                    grid.Columns.Add("DaysLeft", "Days Remaining");
                    grid.Columns.Add("Invoices", "Paid Invoices");
                    grid.Columns.Add("Paid", "Total Collected");
                    foreach (var el in r2.EnumerateArray())
                    {
                        grid.Rows.Add(GetStr(el, "companyCode"), GetStr(el, "companyName"), GetStr(el, "planName"),
                            GetStr(el, "status"), GetStr(el, "startDate"), GetStr(el, "endDate"),
                            GetInt(el, "daysRemaining"), GetInt(el, "paidInvoices"), $"₱{GetDec(el, "totalPaid"):N2}");
                    }
                }
            }

            cmbReport.SelectedIndexChanged += (_, _) => PopulateReport();
            btnPdf.Click += (_, _) =>
            {
                string title = cmbReport.SelectedItem?.ToString() ?? "Platform BI Report";
                PdfExportHelper.ExportGridToPdf((IWin32Window?)FindForm() ?? this, grid, $"SuperAdmin_{title}", title.Replace(" ", "_"));
            };

            PopulateReport();

            var card = UIComponents.CreateCardSurface();
            UIComponents.GetCardInner(card).Controls.Add(grid);
            _tabBody.Controls.Add(card);
            _tabBody.Controls.Add(bar);
        }

        private void RenderActionsTab()
        {
            var grid = UIComponents.CreateModernGrid("No urgent platform actions right now. All tenants are healthy!");
            grid.Columns.Add("ActionType", "ActionType");
            grid.Columns["ActionType"]!.Visible = false;
            grid.Columns.Add("TargetId", "TargetId");
            grid.Columns["TargetId"]!.Visible = false;
            grid.Columns.Add("Priority", "Priority");
            grid.Columns.Add("Category", "Category");
            grid.Columns.Add("Tenant", "Tenant Company");
            grid.Columns.Add("Insight", "BI Insight");
            grid.Columns.Add("Recommended", "Recommended Action");
            grid.Columns.Add(UIComponents.CreateRowMenuColumn("ColActions", "Actions"));

            if (_actionsCache.HasValue && _actionsCache.Value.ValueKind == JsonValueKind.Array)
            {
                foreach (var a in _actionsCache.Value.EnumerateArray())
                {
                    grid.Rows.Add(
                        GetStr(a, "actionType"),
                        GetInt(a, "targetId"),
                        GetStr(a, "priority"),
                        GetStr(a, "category"),
                        GetStr(a, "targetName"),
                        GetStr(a, "insight"),
                        GetStr(a, "recommendedAction"));
                }
            }

            grid.CellContentClick += (_, e) =>
            {
                if (e.RowIndex < 0 || e.RowIndex >= grid.Rows.Count || grid.Columns["ColActions"] == null || e.ColumnIndex != grid.Columns["ColActions"]!.Index) return;
                string actType = grid.Rows[e.RowIndex].Cells["ActionType"].Value?.ToString() ?? "";
                int.TryParse(grid.Rows[e.RowIndex].Cells["TargetId"].Value?.ToString(), out int targetId);
                string tenant = grid.Rows[e.RowIndex].Cells["Tenant"].Value?.ToString() ?? "";
                string rec = grid.Rows[e.RowIndex].Cells["Recommended"].Value?.ToString() ?? "Execute Action";

                UIComponents.ShowRowActionMenu(
                    grid,
                    e.RowIndex,
                    e.ColumnIndex,
                    ($"⚡ {rec}", async () =>
                    {
                        var (ok, msg) = await _api.ExecuteSuperAdminBiActionAsync(actType, targetId);
                        MessageBox.Show(FindForm(), msg, ok ? "Action Executed" : "Error",
                            MessageBoxButtons.OK, ok ? MessageBoxIcon.Information : MessageBoxIcon.Error);
                        if (ok) await RefreshAllAsync();
                    }, UITheme.PrimaryBurgundy));
            };

            var card = UIComponents.CreateSectionCard(
                "Actionable Platform BI Recommendations",
                "Click the ••• menu on any row to dispatch renewal notices, billing reminders, or tier upgrade offers directly to the Tenant Admin mailbox",
                grid,
                UITheme.GoldAccent);
            card.Dock = DockStyle.Fill;
            _tabBody.Controls.Add(card);
        }

        private static string GetStr(JsonElement el, string prop) =>
            el.TryGetProperty(prop, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";
        private static int GetInt(JsonElement el, string prop) =>
            el.TryGetProperty(prop, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetInt32() : 0;
        private static decimal GetDec(JsonElement el, string prop) =>
            el.TryGetProperty(prop, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDecimal() : 0m;
        private static double GetDbl(JsonElement el, string prop) =>
            el.TryGetProperty(prop, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : 0.0;
    }
}
