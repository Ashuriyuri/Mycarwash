using System;
using System.Collections.Generic;
using System.Drawing;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows.Forms;
using Carwash.Desktop.Services;
using Carwash.Desktop.UI;

namespace Carwash.Desktop.Forms
{
    [System.ComponentModel.DesignerCategory("Code")]
    public class ManagerDashboardForm : Form
    {
        private readonly ApiClient _api;
        private Panel _sidebar = null!;
        private Panel _contentPanel = null!;
        private Button? _activeNavBtn;
        private Button? _btnBiNav;
        private int _navVersion = 0;

        public ManagerDashboardForm(ApiClient api)
        {
            _api = api;
            InitializeLayout();
        }

        private void InitializeLayout()
        {
            string tenantName = _api.CurrentUserCompanyName ?? "Tenant 1";
            string planName = _api.CurrentUserPlanName ?? (_api.IsPlatinumPlan ? "Platinum Plan" : "Basic Plan");
            string dbName = _api.CurrentUserDatabaseName ?? (_api.CurrentUserCompanyCode == "TENANT-002" ? "db82087" : "db81477");
            bool isPlatinum = _api.IsPlatinumPlan;

            Text = $"Carwash Services CRM – {tenantName} Manager Console ({planName} • {dbName})";
            AutoScaleMode = AutoScaleMode.None;
            UIComponents.ConfigureResponsiveWindow(this);
            BackColor = UITheme.LightBg;
            DoubleBuffered = true;

            // 1. Sidebar Panel
            _sidebar = new Panel
            {
                Dock = DockStyle.Left,
                Width = 286,
                BackColor = Color.FromArgb(85, 20, 32)
            };
            UIComponents.EnableDoubleBuffering(_sidebar);

            var pnlBrand = new Panel
            {
                Dock = DockStyle.Top,
                Height = 92,
                BackColor = Color.FromArgb(60, 10, 20)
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
                Text = _api.IsGoldPlan
                    ? $"{tenantName.ToUpperInvariant()} • ★ GOLD MANAGER"
                    : (isPlatinum
                        ? $"{tenantName.ToUpperInvariant()} • ★ PLATINUM MANAGER"
                        : $"{tenantName.ToUpperInvariant()} • BASIC MANAGER"),
                Font = new Font("Segoe UI", 7.5f, FontStyle.Bold),
                ForeColor = UITheme.GoldAccent,
                Location = new Point(20, 48),
                Size = new Size(252, 20),
                AutoEllipsis = true
            };

            pnlBrand.Controls.AddRange(new Control[] { lblBrand, lblSub });
            _sidebar.Controls.Add(pnlBrand);

            // Pinned Bottom User Profile + Sign Out
            var branchBadge = string.IsNullOrWhiteSpace(_api.CurrentUserBranchName)
                ? ""
                : $" • {_api.CurrentUserBranchName}";
            var pnlFooter = UIComponents.BuildSidebarFooter(
                _api.CurrentUserEmail ?? "manager@carwashcrm.com",
                $"Operations Manager ({planName}){branchBadge}",
                () => _ = HandleLogoutAsync(),
                Color.FromArgb(58, 10, 20));
            _sidebar.Controls.Add(pnlFooter);

            // Navigation
            var navContainer = new Panel { Dock = DockStyle.Fill, AutoScroll = true, Padding = new Padding(0, 4, 0, 12) };
            UIComponents.EnableDoubleBuffering(navContainer);
            int btnTop = 6;
            Color sidebarBg = Color.FromArgb(85, 20, 32);

            void SetActiveNav(Button btn)
            {
                _navVersion++;
                if (_activeNavBtn != null)
                {
                    _activeNavBtn.BackColor = sidebarBg;
                    _activeNavBtn.ForeColor = Color.White;
                }
                _activeNavBtn = btn;
                _activeNavBtn.BackColor = UITheme.SidebarActive;
                _activeNavBtn.ForeColor = UITheme.GoldAccent;
            }

            void AddSection(string sectionTitle, bool isGold = false)
            {
                btnTop += 6;
                navContainer.Controls.Add(UIComponents.CreateSidebarSectionHeader(sectionTitle, btnTop, isGold));
                btnTop += 24;
            }

            Button CreateNavBtn(string icon, string title, Func<Task> onClick)
            {
                var btn = new Button
                {
                    Text = $"  {icon}   {title}",
                    Location = new Point(0, btnTop),
                    Size = new Size(286, 40),
                    FlatStyle = FlatStyle.Flat,
                    BackColor = sidebarBg,
                    ForeColor = Color.White,
                    Font = UITheme.BoldSmallFont,
                    TextAlign = ContentAlignment.MiddleLeft,
                    Cursor = Cursors.Hand,
                    Padding = new Padding(16, 0, 8, 0),
                    UseMnemonic = false
                };
                btn.FlatAppearance.BorderSize = 0;
                btn.FlatAppearance.MouseOverBackColor = Color.FromArgb(100, 24, 38);
                btn.MouseEnter += (s, e) =>
                {
                    if (_activeNavBtn != btn) btn.BackColor = Color.FromArgb(100, 24, 38);
                };
                btn.MouseLeave += (s, e) =>
                {
                    if (_activeNavBtn != btn) btn.BackColor = sidebarBg;
                };
                btn.Paint += (s, e) =>
                {
                    if (_activeNavBtn == btn)
                    {
                        using var goldBrush = new SolidBrush(UITheme.GoldAccent);
                        e.Graphics.FillRectangle(goldBrush, 0, 0, 5, btn.Height);
                    }
                };
                btn.Click += async (s, e) =>
                {
                    SetActiveNav(btn);
                    try
                    {
                        await onClick();
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show(this, $"Error loading {title}: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                };
                btnTop += 41;
                navContainer.Controls.Add(btn);
                return btn;
            }

            AddSection("Core Operations");
            var btnDashboard = CreateNavBtn("▣", "Dashboard", () => ShowOverviewAsync());
            CreateNavBtn("📅", "Bookings & Wash Queue", () => ShowBookingsAsync());
            CreateNavBtn("✨", "Service Packages", () => ShowServicesAsync());
            CreateNavBtn("👥", "Customer Records", () => ShowCustomersAsync());
            CreateNavBtn("★", "Customer Feedback", () => ShowFeedbacksAsync());

            bool showPlatinumCrm = _api.HasModule("ManageLeads")
                || _api.HasModule("ActivitiesFollowUps")
                || _api.HasModule("PromotionOffers")
                || _api.HasModule("CustomerReferrals");

            if (showPlatinumCrm)
            {
                AddSection("★ Platinum CRM", isGold: true);
                if (_api.HasModule("ManageLeads")) CreateNavBtn("🎯", "Manage Leads", () => ShowLeadsAsync());
                if (_api.HasModule("ActivitiesFollowUps")) CreateNavBtn("🔔", "Activities & Follow-ups", () => ShowActivitiesAsync());
                if (_api.HasModule("PromotionOffers")) CreateNavBtn("🏷", "Promotion Offers", () => ShowPromotionsAsync());
            }

            if (_api.HasModule("BIAnalytics"))
            {
                AddSection("★ Business Intelligence", isGold: true);
                _btnBiNav = CreateNavBtn("📊", "Business Intelligence", () => PlatinumBiViews.ShowBusinessIntelligenceHubAsync(this, _contentPanel, _api, canManage: true));
            }

            if ((_api.IsGoldPlan || _api.HasModule("MultiBranch")) && string.IsNullOrWhiteSpace(_api.CurrentUserBranchName))
            {
                AddSection("★ Gold Multi-Branch", isGold: true);
                CreateNavBtn("🏢", "Multi-Branch Management", () => OperationalWorkflowViews.ShowMultiBranchManagementViewAsync(this, _contentPanel, _api));
            }

            AddSection("Administration");
            CreateNavBtn("🧑‍🔧", "Team & Staff", () => OperationalWorkflowViews.ShowManagerEmployeesViewAsync(this, _contentPanel, _api));
            CreateNavBtn("👤", "My Account", () => ShowMyAccountAsync());

            UIComponents.SyncSidebarButtonWidths(navContainer);

            _sidebar.Controls.Add(navContainer);
            _sidebar.Controls.SetChildIndex(navContainer, 0);
            _sidebar.Controls.SetChildIndex(pnlFooter, 1);
            _sidebar.Controls.SetChildIndex(pnlBrand, 2);
            Controls.Add(_sidebar);

            // 2. Content Panel
            _contentPanel = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = UITheme.SurfaceBg,
                Padding = new Padding(22)
            };
            UIComponents.EnableDoubleBuffering(_contentPanel);
            Controls.Add(_contentPanel);
            _contentPanel.BringToFront();

            SetActiveNav(btnDashboard);
            _ = ShowOverviewAsync();
        }

        private DataGridView CreateBaseGrid() => UIComponents.CreateModernGrid("No records found.");

        private void ArrangeContentPanels(Control topPanel, Control? subTopPanel, Control fillPanel)
        {
            if (IsDisposed || _contentPanel.IsDisposed || !_contentPanel.Controls.Contains(topPanel))
            {
                if (_contentPanel.Controls.Contains(fillPanel)) _contentPanel.Controls.Remove(fillPanel);
                if (subTopPanel != null && _contentPanel.Controls.Contains(subTopPanel)) _contentPanel.Controls.Remove(subTopPanel);
                return;
            }

            if (subTopPanel != null && _contentPanel.Controls.Contains(subTopPanel))
            {
                if (_contentPanel.Controls.Contains(fillPanel)) _contentPanel.Controls.SetChildIndex(fillPanel, 0);
                _contentPanel.Controls.SetChildIndex(subTopPanel, 1);
                _contentPanel.Controls.SetChildIndex(topPanel, 2);
            }
            else
            {
                if (_contentPanel.Controls.Contains(fillPanel)) _contentPanel.Controls.SetChildIndex(fillPanel, 0);
                _contentPanel.Controls.SetChildIndex(topPanel, 1);
            }
        }

        private static void AddBottomDivider(Panel bar)
        {
            var border = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 1,
                BackColor = UITheme.SoftBorder
            };
            bar.Controls.Add(border);
        }

        private Panel CreateHeaderPanel(string title, string subtitle, Control? rightButton = null)
        {
            return UIComponents.CreatePageHeader(
                title,
                subtitle,
                null,
                rightButton,
                _api.IsGoldPlan ? "★ GOLD PLAN" : (_api.IsPlatinumPlan ? "★ PLATINUM PLAN" : "BASIC PLAN"),
                _api.IsPlatinumPlan);
        }

        // ==========================================
        // 1. OVERVIEW (LIVE DASHBOARD & KPI TELEMETRY)
        // ==========================================
        private async Task ShowOverviewAsync()
        {
            int navVer = ++_navVersion;
            _contentPanel.Controls.Clear();

            var btnRefresh = UIComponents.CreateRoundedButton("↻ Refresh Dashboard", UITheme.PrimaryBurgundy, Color.White, 170, 36);
            btnRefresh.Click += async (s, e) => await ShowOverviewAsync();

            var topPanel = CreateHeaderPanel(
                $"{_api.CurrentUserCompanyName ?? "Tenant 1"} • Operations Control Board",
                $"{(_api.IsGoldPlan ? "Gold Multi-Branch CRM & Business Intelligence Plan" : (_api.IsPlatinumPlan ? "Platinum CRM & Business Intelligence Plan" : "Simplified Operations CRM (Basic Plan)"))} • Live Shift Operations & Performance",
                btnRefresh);

            _contentPanel.Controls.Add(topPanel);

            var pnlMainScroll = new Panel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                BackColor = UITheme.SurfaceBg,
                Padding = new Padding(0, 12, 0, 12)
            };
            UIComponents.EnableDoubleBuffering(pnlMainScroll);

            var doc = await _api.GetTenantDashboardAsync();
            if (navVer != _navVersion || IsDisposed || _contentPanel.IsDisposed || !_contentPanel.Controls.Contains(topPanel)) return;

            bool hasPlatinumCrm = _api.HasModule("ManageLeads") || _api.HasModule("PromotionOffers") || _api.HasModule("ActivitiesFollowUps");

            int totalCustomers = 0, totalLeads = 0, newLeads = 0, convertedLeads = 0;
            int todayBookings = 0, pendingBookings = 0, confirmedBookings = 0, inProgressBookings = 0, completedBookings = 0, cancelledBookings = 0;
            int activeServices = 0, activePromotions = 0, pendingFollowUps = 0, overdueActivities = 0;
            int totalFeedback = 0;
            double avgRating = 5.0;

            if (doc.HasValue)
            {
                var root = doc.Value;
                totalCustomers = root.TryGetProperty("totalCustomers", out var tc) ? tc.GetInt32() : 0;
                totalLeads = root.TryGetProperty("totalLeads", out var tl) ? tl.GetInt32() : 0;
                newLeads = root.TryGetProperty("newLeads", out var nl) ? nl.GetInt32() : 0;
                convertedLeads = root.TryGetProperty("convertedLeads", out var cl) ? cl.GetInt32() : 0;

                todayBookings = root.TryGetProperty("todayBookings", out var tb) ? tb.GetInt32() : 0;
                pendingBookings = root.TryGetProperty("pendingBookings", out var pb) ? pb.GetInt32() : 0;
                confirmedBookings = root.TryGetProperty("confirmedBookings", out var cb) ? cb.GetInt32() : 0;
                inProgressBookings = root.TryGetProperty("inProgressBookings", out var ipb) ? ipb.GetInt32() : 0;
                completedBookings = root.TryGetProperty("completedBookings", out var cpb) ? cpb.GetInt32() : 0;
                cancelledBookings = root.TryGetProperty("cancelledBookings", out var cab) ? cab.GetInt32() : 0;

                activeServices = root.TryGetProperty("activeServices", out var asv) ? asv.GetInt32() : 0;
                activePromotions = root.TryGetProperty("activePromotions", out var apm) ? apm.GetInt32() : 0;
                pendingFollowUps = root.TryGetProperty("pendingFollowUps", out var pfu) ? pfu.GetInt32() : 0;
                overdueActivities = root.TryGetProperty("overdueActivities", out var oa) ? oa.GetInt32() : 0;
                totalFeedback = root.TryGetProperty("totalFeedback", out var tf) ? tf.GetInt32() : 0;
                avgRating = root.TryGetProperty("avgRating", out var ar) ? ar.GetDouble() : 5.0;
            }

            var kpiGrid = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 276,
                ColumnCount = 3,
                RowCount = 2,
                BackColor = Color.Transparent,
                Margin = new Padding(0, 0, 0, 8)
            };
            kpiGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33f));
            kpiGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33f));
            kpiGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.34f));
            kpiGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 50f));
            kpiGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 50f));

            int activeQueue = pendingBookings + confirmedBookings + inProgressBookings;
            kpiGrid.Controls.Add(UIComponents.CreateKpiCard("Registered Customers", totalCustomers.ToString(), "Click to view directory", UITheme.PrimaryBurgundy, "👥", () => _ = ShowCustomersAsync()), 0, 0);
            if (hasPlatinumCrm)
            {
                kpiGrid.Controls.Add(UIComponents.CreateKpiCard("Leads Pipeline", totalLeads.ToString(), $"{newLeads} new • {convertedLeads} converted", UITheme.InfoBlue, "🎯", () => _ = ShowLeadsAsync()), 1, 0);
            }
            else
            {
                kpiGrid.Controls.Add(UIComponents.CreateKpiCard("Customer Feedback", $"{avgRating:F1} ★", $"{totalFeedback} customer reviews", UITheme.GoldAccent, "★", () => _ = ShowFeedbacksAsync()), 1, 0);
            }
            kpiGrid.Controls.Add(UIComponents.CreateKpiCard("Active Wash Queue", activeQueue.ToString(), $"{todayBookings} today • {inProgressBookings} washing", UITheme.WarningAmber, "📅", () => _ = ShowBookingsAsync()), 2, 0);
            kpiGrid.Controls.Add(UIComponents.CreateKpiCard("Completed Washes", completedBookings.ToString(), $"{cancelledBookings} cancelled", UITheme.SuccessGreen, "✓", () => _ = ShowBookingsAsync()), 0, 1);
            if (hasPlatinumCrm)
            {
                kpiGrid.Controls.Add(UIComponents.CreateKpiCard("Services & Promos", activeServices.ToString(), $"{activePromotions} active promos", UITheme.GoldAccent, "✨", () => _ = ShowServicesAsync()), 1, 1);
                kpiGrid.Controls.Add(UIComponents.CreateKpiCard("Retention Follow-ups", pendingFollowUps.ToString(), $"{overdueActivities} overdue alerts", overdueActivities > 0 ? UITheme.DangerRed : UITheme.DarkBurgundy, "🔔", () => _ = ShowActivitiesAsync()), 2, 1);
            }
            else
            {
                kpiGrid.Controls.Add(UIComponents.CreateKpiCard("Service Packages", activeServices.ToString(), "Active carwash service offerings", UITheme.GoldAccent, "✨", () => _ = ShowServicesAsync()), 1, 1);
                kpiGrid.Controls.Add(UIComponents.CreateKpiCard("Today's Bookings", todayBookings.ToString(), "Scheduled & walk-in washes today", UITheme.DarkBurgundy, "⏱", () => _ = ShowBookingsAsync()), 2, 1);
            }

            var queueBar = UIComponents.CreateSegmentedBar("Live Booking Queue Breakdown", new List<(string, int, Color)>
            {
                ("Pending", pendingBookings, UITheme.WarningAmber),
                ("Confirmed", confirmedBookings, UITheme.InfoBlue),
                ("In Progress", inProgressBookings, UITheme.PrimaryBurgundy),
                ("Completed", completedBookings, UITheme.SuccessGreen),
                ("Cancelled", cancelledBookings, UITheme.DangerRed)
            });

            // Quick Operations Toolbar
            var pnlActions = new Panel { Dock = DockStyle.Top, Height = 58, BackColor = Color.Transparent, Padding = new Padding(4, 8, 4, 8) };

            var b1 = UIComponents.CreateRoundedButton("+ New Booking", UITheme.PrimaryBurgundy, Color.White, 150, 36);
            b1.Click += async (s, e) => { await ShowNewBookingDialogAsync(); await ShowOverviewAsync(); };

            var b2 = UIComponents.CreateRoundedButton("+ Register Customer", UITheme.DarkBurgundy, Color.White, 175, 36);
            b2.Click += async (s, e) => { await ShowAddCustomerDialogAsync(); await ShowOverviewAsync(); };

            var b3 = UIComponents.CreateRoundedButton("+ Add Service Package", UITheme.GoldAccent, Color.Black, 185, 36);
            b3.Click += async (s, e) => { await ShowAddServiceDialogAsync(); await ShowOverviewAsync(); };

            pnlActions.Controls.AddRange(new Control[] { b1, b2, b3 });
            if (_api.HasModule("PromotionOffers"))
            {
                var b4 = UIComponents.CreateRoundedButton("+ Add Promo Offer", UITheme.SuccessGreen, Color.White, 165, 36);
                b4.Click += async (s, e) => { await ShowAddPromotionDialogAsync(); await ShowOverviewAsync(); };
                pnlActions.Controls.Add(b4);
            }
            if (_api.HasModule("BIAnalytics"))
            {
                var bBi = UIComponents.CreateRoundedButton("📊 Business Intelligence", UITheme.InfoBlue, Color.White, 185, 36);
                bBi.Click += async (s, e) =>
                {
                    if (_btnBiNav != null) { _btnBiNav.PerformClick(); return; }
                    await PlatinumBiViews.ShowBusinessIntelligenceHubAsync(this, _contentPanel, _api, canManage: true);
                };
                pnlActions.Controls.Add(bBi);
            }
            UIComponents.ApplyDynamicFilterLayout(pnlActions, leftPad: 4, gap: 10);

            var pnlGrids = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 360,
                ColumnCount = 2,
                RowCount = 1,
                Padding = new Padding(0, 6, 0, 6),
                BackColor = Color.Transparent
            };
            pnlGrids.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            pnlGrids.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            pnlGrids.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            var gridBookings = CreateBaseGrid();
            gridBookings.Columns.Add("Code", "Ref");
            gridBookings.Columns.Add("Customer", "Customer");
            gridBookings.Columns.Add("Service", "Service");
            gridBookings.Columns.Add("Amount", "Amount");
            gridBookings.Columns.Add("Status", "Status");

            if (doc.HasValue && doc.Value.TryGetProperty("recentBookings", out var bookingsArr) && bookingsArr.ValueKind == JsonValueKind.Array)
            {
                foreach (var b in bookingsArr.EnumerateArray())
                {
                    var code = b.GetProperty("bookingCode").GetString() ?? "";
                    var cust = b.GetProperty("customerName").GetString() ?? "";
                    var svc = b.GetProperty("serviceName").GetString() ?? "";
                    var amt = b.GetProperty("totalAmount").GetDecimal();
                    var st = b.GetProperty("bookingStatus").GetString() ?? "";
                    gridBookings.Rows.Add(code, cust, svc, $"₱{amt:N2}", st);
                }
            }
            var cardBookings = UIComponents.CreateSectionCard("Recent Bookings & Live Queue", "Latest bay appointments & walk-ins", gridBookings, UITheme.PrimaryBurgundy);
            cardBookings.Margin = new Padding(0, 0, 8, 0);

            Control rightCard;
            if (hasPlatinumCrm)
            {
                var gridLeads = CreateBaseGrid();
                gridLeads.Columns.Add("Name", "Prospect");
                gridLeads.Columns.Add("Phone", "Phone");
                gridLeads.Columns.Add("Source", "Source");
                gridLeads.Columns.Add("Status", "Status");

                if (doc.HasValue && doc.Value.TryGetProperty("recentLeads", out var leadsArr) && leadsArr.ValueKind == JsonValueKind.Array)
                {
                    foreach (var l in leadsArr.EnumerateArray())
                    {
                        var name = l.GetProperty("customerName").GetString() ?? "";
                        var phone = l.TryGetProperty("contactNumber", out var ph) ? ph.GetString() ?? "" : "";
                        var src = l.TryGetProperty("leadSource", out var lsrc) ? lsrc.GetString() ?? "" : "";
                        var st = l.GetProperty("status").GetString() ?? "";
                        gridLeads.Rows.Add(name, phone, src, st);
                    }
                }
                rightCard = UIComponents.CreateSectionCard("Inbound Prospect Leads", "Recent inquiries awaiting follow-up", gridLeads, UITheme.DarkBurgundy);
            }
            else
            {
                var gridFb = CreateBaseGrid();
                gridFb.Columns.Add("Customer", "Customer");
                gridFb.Columns.Add("Type", "Category");
                gridFb.Columns.Add("Rating", "Rating");
                gridFb.Columns.Add("Comments", "Comments");

                if (doc.HasValue && doc.Value.TryGetProperty("recentFeedbacks", out var fbArr) && fbArr.ValueKind == JsonValueKind.Array)
                {
                    foreach (var f in fbArr.EnumerateArray())
                    {
                        var cust = f.TryGetProperty("customerName", out var fc) ? fc.GetString() ?? "" : "";
                        var typ = f.TryGetProperty("feedbackType", out var ft) ? ft.GetString() ?? "" : "";
                        int rt = f.TryGetProperty("rating", out var fr) ? fr.GetInt32() : 5;
                        var com = f.TryGetProperty("comments", out var fcm) ? fcm.GetString() ?? "" : "";
                        gridFb.Rows.Add(cust, typ, $"{rt} ★", com);
                    }
                }
                rightCard = UIComponents.CreateSectionCard("Recent Customer Feedback", "Latest service ratings & reviews", gridFb, UITheme.GoldAccent);
            }
            rightCard.Margin = new Padding(8, 0, 0, 0);

            pnlGrids.Controls.Add(cardBookings, 0, 0);
            pnlGrids.Controls.Add(rightCard, 1, 0);

            pnlMainScroll.Controls.Add(pnlGrids);
            pnlMainScroll.Controls.Add(pnlActions);
            pnlMainScroll.Controls.Add(queueBar);
            pnlMainScroll.Controls.Add(kpiGrid);
            pnlMainScroll.Controls.SetChildIndex(pnlGrids, 0);
            pnlMainScroll.Controls.SetChildIndex(pnlActions, 1);
            pnlMainScroll.Controls.SetChildIndex(queueBar, 2);
            pnlMainScroll.Controls.SetChildIndex(kpiGrid, 3);

            void SyncManagerGridHeight()
            {
                if (pnlMainScroll.IsDisposed || pnlGrids.IsDisposed) return;
                int topUsed = kpiGrid.Height + queueBar.Height + pnlActions.Height + pnlMainScroll.Padding.Vertical + 12;
                int avail = pnlMainScroll.ClientSize.Height - topUsed;
                int desired = Math.Max(400, avail);
                if (pnlGrids.Height != desired) pnlGrids.Height = desired;
            }
            pnlMainScroll.Resize += (_, _) => SyncManagerGridHeight();
            pnlMainScroll.HandleCreated += (_, _) => SyncManagerGridHeight();
            pnlActions.SizeChanged += (_, _) => SyncManagerGridHeight();
            SyncManagerGridHeight();

            _contentPanel.Controls.Add(pnlMainScroll);
            ArrangeContentPanels(topPanel, null, pnlMainScroll);
        }

        // ==========================================
        // 2. BOOKINGS QUEUE
        // ==========================================
        private async Task ShowBookingsAsync()
        {
            int navVer = ++_navVersion;
            _contentPanel.Controls.Clear();

            var btnAdd = new Button
            {
                Text = "+ Add Booking",
                Size = new Size(160, 34),
                BackColor = UITheme.PrimaryBurgundy,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = UITheme.BoldSmallFont,
                Cursor = Cursors.Hand
            };
            btnAdd.FlatAppearance.BorderSize = 0;
            btnAdd.Click += async (s, e) =>
            {
                await ShowNewBookingDialogAsync();
                await ShowBookingsAsync();
            };

            var topPanel = CreateHeaderPanel("Bookings, Schedule & Service Bay Queue", "Manage customer service appointments, wash bays, and status • Click Customer or View for full details", btnAdd);
            _contentPanel.Controls.Add(topPanel);

            var filterBar = new Panel { Dock = DockStyle.Top, Height = 56, BackColor = UITheme.CardBg, Padding = new Padding(20, 10, 20, 10), AutoScroll = true };
            var txtSearch = new TextBox
            {
                Location = new Point(20, 13),
                Size = new Size(180, 26),
                Font = UITheme.BodyFont,
                PlaceholderText = "Search code, customer, plate, staff..."
            };
            var lblStatus = new Label { Text = "Status:", Location = new Point(208, 16), AutoSize = true, Font = UITheme.BoldSmallFont };
            var cmbStatus = new ComboBox
            {
                Location = new Point(256, 13),
                Size = new Size(105, 26),
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = UITheme.BodyFont
            };
            cmbStatus.Items.AddRange(new object[] { "All", "Pending", "In Queue", "In Progress", "Completed", "Cancelled" });
            cmbStatus.SelectedIndex = 0;

            var lblPayFilter = new Label { Text = "Pay:", Location = new Point(368, 16), AutoSize = true, Font = UITheme.BoldSmallFont };
            var cmbPayFilter = new ComboBox
            {
                Location = new Point(400, 13),
                Size = new Size(104, 26),
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = UITheme.BodyFont
            };
            cmbPayFilter.Items.AddRange(new object[] { "All Payments", "Unpaid", "Paid" });
            cmbPayFilter.SelectedIndex = 0;

            var lblDate = new Label { Text = "Date:", Location = new Point(512, 16), AutoSize = true, Font = UITheme.BoldSmallFont };
            var cmbDate = new ComboBox
            {
                Location = new Point(550, 13),
                Size = new Size(118, 26),
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = UITheme.BodyFont
            };
            cmbDate.Items.AddRange(new object[] { "Today", "Tomorrow", "Yesterday", "Past 7 Days", "This Month", "All Dates", "Calendar Date" });
            cmbDate.SelectedIndex = 0;

            var dtFilterDate = new DateTimePicker
            {
                Location = new Point(674, 13),
                Size = new Size(112, 26),
                Format = DateTimePickerFormat.Short,
                Font = UITheme.BodyFont,
                Value = DateTime.Today
            };

            var btnRefresh = new Button
            {
                Text = "Refresh",
                Location = new Point(794, 10),
                Size = new Size(76, 32),
                BackColor = UITheme.CardBg,
                ForeColor = UITheme.PrimaryBurgundy,
                FlatStyle = FlatStyle.Flat,
                Font = UITheme.BoldSmallFont,
                Cursor = Cursors.Hand
            };
            btnRefresh.FlatAppearance.BorderColor = UITheme.PrimaryBurgundy;

            var btnExportBookings = new Button
            {
                Text = "Export PDF",
                Location = new Point(876, 10),
                Size = new Size(92, 32),
                BackColor = UITheme.SuccessGreen,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = UITheme.BoldSmallFont,
                Cursor = Cursors.Hand
            };
            btnExportBookings.FlatAppearance.BorderSize = 0;
            filterBar.Controls.AddRange(new Control[] { txtSearch, lblStatus, cmbStatus, lblPayFilter, cmbPayFilter, lblDate, cmbDate, dtFilterDate, btnRefresh, btnExportBookings });
            AddBottomDivider(filterBar);
            UIComponents.ApplyDynamicFilterLayout(filterBar);
            _contentPanel.Controls.Add(filterBar);

            var pnlBody = new Panel { Dock = DockStyle.Fill, BackColor = UITheme.CardBg, Padding = new Padding(20) };
            var grid = CreateBaseGrid();
            grid.Columns.Add("ID", "ID");
            grid.Columns["ID"]!.Visible = false;
            grid.Columns.Add("CustomerId", "CustomerId");
            grid.Columns["CustomerId"]!.Visible = false;
            grid.Columns.Add("Code", "Booking Code");
            grid.Columns.Add("Customer", "Customer");
            grid.Columns.Add("Phone", "Phone");
            grid.Columns.Add("Vehicle", "Vehicle / Plate");
            grid.Columns.Add("Service", "Service Package");
            grid.Columns.Add("Staff", "Detailer");
            grid.Columns.Add("Amount", "Amount (PHP)");
            grid.Columns.Add("Source", "Booking Source");
            grid.Columns.Add("Date", "Date & Time");
            grid.Columns.Add("Status", "Queue Status");
            grid.Columns.Add("Payment", "Payment");

            grid.Columns.Add(UIComponents.CreateRowMenuColumn("ColBookingActions", "Actions"));

            pnlBody.Controls.Add(grid);
            _contentPanel.Controls.Add(pnlBody);
            ArrangeContentPanels(topPanel, filterBar, pnlBody);

            var bookingJsonCache = new Dictionary<int, JsonElement>();
            var rawBookings = new List<JsonElement>();
            bool syncingDateFilter = false;

            void ApplyBookingsFilters()
            {
                if (grid.IsDisposed || grid.Columns.Count == 0) return;
                string q = txtSearch.Text.Trim();
                string pFilter = cmbPayFilter.SelectedItem?.ToString() ?? "All Payments";
                string dFilter = cmbDate.SelectedItem?.ToString() ?? "Today";

                grid.Rows.Clear();
                foreach (var b in rawBookings)
                {
                    var id = b.GetProperty("bookingId").GetInt32();
                    var custId = b.TryGetProperty("customerId", out var ci) ? ci.GetInt32() : 0;
                    var code = b.GetProperty("bookingCode").GetString() ?? "";
                    var cust = b.GetProperty("customerName").GetString() ?? "";
                    var phone = b.TryGetProperty("customerPhone", out var cp) ? cp.GetString() ?? "" : "";
                    var veh = b.TryGetProperty("vehicleDetails", out var vd) ? vd.GetString() ?? "" : "";
                    var svc = b.GetProperty("serviceName").GetString() ?? "";
                    var emp = b.TryGetProperty("employeeName", out var em) ? em.GetString() ?? "Unassigned" : (b.TryGetProperty("assignedEmployeeName", out var aem) ? aem.GetString() ?? "Unassigned" : "Unassigned");
                    var amt = b.GetProperty("totalAmount").GetDecimal();
                    var bStatus = b.GetProperty("bookingStatus").GetString() ?? "";
                    var rawPay = b.TryGetProperty("paymentStatus", out var ps) ? ps.GetString() ?? "Unpaid" : "Unpaid";
                    var pStatus = rawPay.Equals("Paid", StringComparison.OrdinalIgnoreCase) ? "Paid" : "Unpaid";
                    var notes = b.TryGetProperty("notes", out var nt) ? nt.GetString() ?? "" : "";

                    if (pFilter != "All Payments" && !pStatus.Equals(pFilter, StringComparison.OrdinalIgnoreCase)) continue;

                    DateTime? bDateVal = b.TryGetProperty("bookingDate", out var bd) && bd.TryGetDateTime(out var bdt) ? bdt : null;
                    if (!OperationalWorkflowViews.MatchesBookingDateFilter(bDateVal, dFilter, dtFilterDate.Value)) continue;

                    if (!string.IsNullOrEmpty(q))
                    {
                        bool match = code.Contains(q, StringComparison.OrdinalIgnoreCase)
                            || cust.Contains(q, StringComparison.OrdinalIgnoreCase)
                            || phone.Contains(q, StringComparison.OrdinalIgnoreCase)
                            || veh.Contains(q, StringComparison.OrdinalIgnoreCase)
                            || svc.Contains(q, StringComparison.OrdinalIgnoreCase)
                            || emp.Contains(q, StringComparison.OrdinalIgnoreCase);
                        if (!match) continue;
                    }

                    string source = "Walk-in";
                    if (notes.Contains("[Source:"))
                    {
                        int start = notes.IndexOf("[Source:") + 8;
                        int end = notes.IndexOf(']', start);
                        if (end > start) source = notes.Substring(start, end - start).Trim();
                    }

                    var bDateStr = bDateVal.HasValue ? bDateVal.Value.ToLocalTime().ToString("MMM dd, yyyy hh:mm tt") : "—";
                    string vehDisp = string.IsNullOrWhiteSpace(veh) ? "—" : veh;

                    var idx = grid.Rows.Add(id, custId, code, cust, phone, vehDisp, svc, emp, $"₱{amt:N2}", source, bDateStr, bStatus, pStatus);
                    grid.Rows[idx].Tag = id;
                    grid.Rows[idx].Cells["Payment"].Style.Font = UITheme.BoldBodyFont;
                    grid.Rows[idx].Cells["Payment"].Style.ForeColor = pStatus == "Paid" ? UITheme.SuccessGreen : UITheme.WarningAmber;

                    if (bStatus == "In Queue" || bStatus == "Pending") grid.Rows[idx].Cells["Status"].Style.ForeColor = UITheme.WarningAmber;
                    else if (bStatus == "In Progress") grid.Rows[idx].Cells["Status"].Style.ForeColor = UITheme.PrimaryBurgundy;
                    else if (bStatus == "Completed") grid.Rows[idx].Cells["Status"].Style.ForeColor = UITheme.SuccessGreen;
                    else if (bStatus == "Cancelled") grid.Rows[idx].Cells["Status"].Style.ForeColor = UITheme.DangerRed;
                }
            }

            async Task LoadBookingsAsync(string st)
            {
                var data = await _api.GetTenantBookingsAsync(st == "All" ? null : st);
                if (navVer != _navVersion || grid.IsDisposed || grid.Columns.Count == 0) return;
                rawBookings.Clear();
                bookingJsonCache.Clear();
                if (data.HasValue && data.Value.ValueKind == JsonValueKind.Array)
                {
                    foreach (var b in data.Value.EnumerateArray())
                    {
                        var clone = b.Clone();
                        rawBookings.Add(clone);
                        bookingJsonCache[clone.GetProperty("bookingId").GetInt32()] = clone;
                    }
                }
                ApplyBookingsFilters();
            }

            txtSearch.TextChanged += (s, e) => ApplyBookingsFilters();
            cmbPayFilter.SelectedIndexChanged += (s, e) => ApplyBookingsFilters();
            cmbDate.SelectedIndexChanged += (s, e) =>
            {
                if (syncingDateFilter) return;
                string sel = cmbDate.SelectedItem?.ToString() ?? "Today";
                syncingDateFilter = true;
                if (sel == "Today") dtFilterDate.Value = DateTime.Today;
                else if (sel == "Tomorrow") dtFilterDate.Value = DateTime.Today.AddDays(1);
                else if (sel == "Yesterday") dtFilterDate.Value = DateTime.Today.AddDays(-1);
                syncingDateFilter = false;
                ApplyBookingsFilters();
            };
            dtFilterDate.ValueChanged += (s, e) =>
            {
                if (syncingDateFilter) return;
                syncingDateFilter = true;
                cmbDate.SelectedItem = "Calendar Date";
                syncingDateFilter = false;
                ApplyBookingsFilters();
            };
            cmbStatus.SelectedIndexChanged += async (s, e) => await LoadBookingsAsync(cmbStatus.SelectedItem?.ToString() ?? "All");
            btnRefresh.Click += async (s, e) => await LoadBookingsAsync(cmbStatus.SelectedItem?.ToString() ?? "All");
            btnExportBookings.Click += (s, e) => CsvExportHelper.ExportGridToCsv(this, grid, "Carwash_Bookings");

            void OpenBookingDetails(int bookingId)
            {
                if (bookingJsonCache.TryGetValue(bookingId, out var bkElem))
                {
                    OperationalWorkflowViews.ShowBookingDetailsDialog(this, bkElem, custId => _ = ShowCustomerProfileDialogAsync(custId));
                }
            }

            grid.CellDoubleClick += (s, e) =>
            {
                if (e.RowIndex < 0) return;
                if (grid.Columns[e.ColumnIndex] is DataGridViewButtonColumn) return;
                int bookingId = Convert.ToInt32(grid.Rows[e.RowIndex].Cells["ID"].Value);
                OpenBookingDetails(bookingId);
            };

            grid.CellContentClick += (s, e) =>
            {
                if (e.RowIndex < 0) return;
                int bookingId = Convert.ToInt32(grid.Rows[e.RowIndex].Cells["ID"].Value);
                string bCode = grid.Rows[e.RowIndex].Cells["Code"].Value?.ToString() ?? "";
                string cName = grid.Rows[e.RowIndex].Cells["Customer"].Value?.ToString() ?? "";
                string currentStatus = grid.Rows[e.RowIndex].Cells["Status"].Value?.ToString() ?? "Pending";
                string curPay = grid.Rows[e.RowIndex].Cells["Payment"].Value?.ToString() ?? "Unpaid";

                if (e.ColumnIndex == grid.Columns["Customer"]!.Index)
                {
                    OpenBookingDetails(bookingId);
                    return;
                }

                if (e.ColumnIndex != grid.Columns["ColBookingActions"]!.Index) return;

                void OpenStatusPicker()
                {
                    using var dlgStatus = new Form
                    {
                        Text = $"Select Status for Booking #{bookingId}",
                        Size = new Size(360, 280),
                        StartPosition = FormStartPosition.CenterParent,
                        FormBorderStyle = FormBorderStyle.FixedDialog,
                        MaximizeBox = false,
                        MinimizeBox = false,
                        BackColor = UITheme.CardBg
                    };

                    var lblInfo = new Label
                    {
                        Text = $"Current Status: {currentStatus}\nChoose new queue status:",
                        Location = new Point(25, 20),
                        AutoSize = true,
                        Font = UITheme.BoldBodyFont
                    };
                    dlgStatus.Controls.Add(lblInfo);

                    int btnY = 65;
                    var statuses = new[]
                    {
                        ("Pending / In Queue", "In Queue", UITheme.WarningAmber),
                        ("In Progress (Washing)", "In Progress", UITheme.PrimaryBurgundy),
                        ("Completed (Done)", "Completed", UITheme.SuccessGreen),
                        ("Cancelled", "Cancelled", UITheme.DangerRed)
                    };

                    foreach (var (label, val, col) in statuses)
                    {
                        var btn = new Button
                        {
                            Text = label,
                            Location = new Point(25, btnY),
                            Size = new Size(290, 36),
                            BackColor = col,
                            ForeColor = Color.White,
                            FlatStyle = FlatStyle.Flat,
                            Font = UITheme.BoldSmallFont,
                            Cursor = Cursors.Hand
                        };
                        btn.FlatAppearance.BorderSize = 0;
                        btn.Click += async (sender, args) =>
                        {
                            dlgStatus.Enabled = false;
                            var (ok, msg) = await _api.UpdateTenantBookingStatusAsync(bookingId, val);
                            dlgStatus.Enabled = true;
                            if (ok)
                            {
                                dlgStatus.Close();
                                await LoadBookingsAsync(cmbStatus.SelectedItem?.ToString() ?? "All");
                            }
                            else
                            {
                                MessageBox.Show(dlgStatus, $"Failed to update: {msg}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                            }
                        };
                        dlgStatus.Controls.Add(btn);
                        btnY += 44;
                    }

                    UIComponents.ShowScaledDialog(dlgStatus, this);
                }

                async Task MarkPaidAsync()
                {
                    if (curPay.Equals("Paid", StringComparison.OrdinalIgnoreCase))
                    {
                        MessageBox.Show(this, $"Booking {bCode} is already marked as Paid and cannot be reverted back to Unpaid.", "Payment Locked", MessageBoxButtons.OK, MessageBoxIcon.Information);
                        return;
                    }
                    if (currentStatus.Equals("Cancelled", StringComparison.OrdinalIgnoreCase))
                    {
                        MessageBox.Show(this, $"Booking {bCode} is Cancelled and cannot be marked as Paid.", "Payment Blocked", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                    string bBranchLoc = grid.Columns.Contains("Branch") ? (grid.Rows[e.RowIndex].Cells["Branch"].Value?.ToString() ?? "") : "";
                    string bVehLoc = grid.Rows[e.RowIndex].Cells["Vehicle"].Value?.ToString() ?? "";
                    string bSvcLoc = grid.Rows[e.RowIndex].Cells["Service"].Value?.ToString() ?? "";
                    string bStaffLoc = grid.Rows[e.RowIndex].Cells["Staff"].Value?.ToString() ?? "";
                    string bDateLoc = grid.Rows[e.RowIndex].Cells["Date"].Value?.ToString() ?? "";
                    string bAmtLoc = grid.Rows[e.RowIndex].Cells["Amount"].Value?.ToString() ?? "0.00";
                    decimal.TryParse(bAmtLoc.Replace("₱", "").Replace("PHP", "").Replace(",", "").Trim(), out decimal totalAmt);

                    var checkout = UIComponents.ShowPosCheckoutDialog(this, bCode, cName, bSvcLoc, totalAmt, currentStatus);
                    if (!checkout.Confirmed) return;

                    var (ok, msg) = await _api.UpdateTenantBookingPaymentStatusAsync(
                        bookingId, "Paid", checkout.PaymentMethod, checkout.ReferenceNumber, checkout.CashTendered, checkout.CompleteBooking);
                    if (!ok)
                    {
                        MessageBox.Show(this, $"Failed to update payment status: {msg}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                        return;
                    }
                    await LoadBookingsAsync(cmbStatus.SelectedItem?.ToString() ?? "All");
                    if (checkout.PrintReceipt)
                    {
                        PdfExportHelper.ExportWashReceiptPdf(
                            this, _api.CurrentUserCompanyName ?? "Carwash CRM", bBranchLoc,
                            bCode, cName, bVehLoc, bSvcLoc, bStaffLoc, bDateLoc, bAmtLoc, "Paid",
                            checkout.PaymentMethod, checkout.ReferenceNumber, checkout.CashTendered, _api.IsPremiumPlan);
                    }
                }

                async Task EditBookingAsync()
                {
                    await ShowEditBookingDialogAsync(bookingId);
                    await LoadBookingsAsync(cmbStatus.SelectedItem?.ToString() ?? "All");
                }

                async Task CancelBookingAsync()
                {
                    if (currentStatus == "Cancelled")
                    {
                        MessageBox.Show(this, $"Booking {bCode} is already cancelled.", "Info", MessageBoxButtons.OK, MessageBoxIcon.Information);
                        return;
                    }
                    if (MessageBox.Show(this, $"Cancel booking {bCode} for {cName}?", "Confirm Cancel", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes)
                    {
                        var (ok, msg) = await _api.DeleteTenantBookingAsync(bookingId);
                        if (!ok) MessageBox.Show(this, $"Failed to cancel booking: {msg}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                        await LoadBookingsAsync(cmbStatus.SelectedItem?.ToString() ?? "All");
                    }
                }

                string bVeh = grid.Rows[e.RowIndex].Cells["Vehicle"].Value?.ToString() ?? "";
                string bSvc = grid.Rows[e.RowIndex].Cells["Service"].Value?.ToString() ?? "";
                string bStaff = grid.Rows[e.RowIndex].Cells["Staff"].Value?.ToString() ?? "";
                string bDate = grid.Rows[e.RowIndex].Cells["Date"].Value?.ToString() ?? "";
                string bAmt = grid.Rows[e.RowIndex].Cells["Amount"].Value?.ToString() ?? "0";

                UIComponents.ShowRowActionMenu(
                    grid,
                    e.RowIndex,
                    e.ColumnIndex,
                    ("👁 View Details", () => OpenBookingDetails(bookingId), UITheme.PrimaryBurgundy),
                    ("🔄 Set Queue Status", OpenStatusPicker, UITheme.TextDark),
                    (curPay.Equals("Paid", StringComparison.OrdinalIgnoreCase) ? "✓ Paid (Locked)" : "💳 Mark as Paid", () => _ = MarkPaidAsync(), UITheme.SuccessGreen),
                    ("🧾 Print Receipt PDF", () => PdfExportHelper.ExportWashReceiptPdf(this, _api.CurrentUserCompanyName ?? "Carwash CRM", _api.CurrentUserBranchName, bCode, cName, bVeh, bSvc, bStaff, bDate, bAmt, curPay), UITheme.InfoBlue),
                    ("-", () => { }, null),
                    ("✏ Edit Booking", () => _ = EditBookingAsync(), UITheme.PrimaryBurgundy),
                    ("📦 Cancel / Archive", () => _ = CancelBookingAsync(), Color.FromArgb(146, 64, 14)));
            };

            await LoadBookingsAsync("All");
        }

        private async Task ShowNewBookingDialogAsync(int? preselectedCustomerId = null, string? preselectedCustomerName = null, bool isWalkIn = false)
        {
            using var dlg = new Form
            {
                Text = isWalkIn
                    ? $"Record Walk-in Service - {preselectedCustomerName ?? "Existing Customer"}"
                    : "Add New Carwash Booking",
                Size = new Size(740, Math.Min(900, Screen.FromControl(this).WorkingArea.Height - 40)),
                MinimumSize = new Size(680, 620),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.Sizable,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = UITheme.LightBg
            };

            // 1. Fixed Top Header (always readable)
            var pnlTop = new Panel
            {
                Dock = DockStyle.Top,
                Height = 58,
                BackColor = UITheme.PrimaryBurgundy,
                Padding = new Padding(20, 12, 20, 10)
            };
            var lblHeader = new Label
            {
                Text = isWalkIn ? "Record Walk-in Service (Repeat Customer)" : "Create New Booking & Queue Service",
                Font = UITheme.SubHeaderFont,
                ForeColor = Color.White,
                Location = new Point(20, 16),
                AutoSize = true,
                UseMnemonic = false
            };
            pnlTop.Controls.Add(lblHeader);

            // 2. Fixed Bottom Footer (Submit button always accessible)
            var pnlBottom = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 64,
                BackColor = UITheme.CardBg,
                Padding = new Padding(20, 10, 20, 10)
            };
            var btnSubmit = new Button
            {
                Text = isWalkIn ? "Save Walk-in Service" : "Create & Queue Booking",
                Dock = DockStyle.Fill,
                BackColor = UITheme.PrimaryBurgundy,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = UITheme.BoldBodyFont,
                Cursor = Cursors.Hand,
                UseMnemonic = false
            };
            btnSubmit.FlatAppearance.BorderSize = 0;
            pnlBottom.Controls.Add(btnSubmit);

            // 3. Scrollable Middle Form Body
            var pnl = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = UITheme.CardBg,
                AutoScroll = true,
                AutoScrollMargin = new Size(0, 24),
                Padding = new Padding(20, 12, 20, 20)
            };

            int top = 12;
            const int W = 640;

            // Mode Selector: Existing Customer vs New / Manual Customer
            var rbExisting = new RadioButton { Text = "Existing Customer", Location = new Point(20, top), AutoSize = true, Checked = true, Font = UITheme.BoldBodyFont, ForeColor = UITheme.PrimaryBurgundy };
            var rbNew = new RadioButton { Text = "+ New / Manual Customer", Location = new Point(260, top), AutoSize = true, Font = UITheme.BoldBodyFont, ForeColor = UITheme.PrimaryBurgundy };
            if (preselectedCustomerId.HasValue)
            {
                rbNew.Enabled = false;
            }
            top += 30;

            // Panel for Existing Customer Search
            var pnlExisting = new Panel { Location = new Point(20, top), Size = new Size(W, 86), BackColor = Color.FromArgb(248, 245, 245) };
            var lSearch = new Label { Text = "Search Customer (Name / Phone / Plate):", Location = new Point(10, 8), AutoSize = true, Font = UITheme.BoldSmallFont };
            var txtSearchCust = new TextBox { Location = new Point(10, 28), Size = new Size(W - 20, 24), Font = UITheme.BodyFont, PlaceholderText = "Type to search..." };
            var cmbCust = new ComboBox { Location = new Point(10, 56), Size = new Size(W - 20, 26), DropDownStyle = ComboBoxStyle.DropDownList, Font = UITheme.BodyFont };
            pnlExisting.Controls.AddRange(new Control[] { lSearch, txtSearchCust, cmbCust });

            // Panel for New Customer Details
            var pnlNew = new Panel { Location = new Point(20, top), Size = new Size(W, 146), BackColor = Color.FromArgb(248, 245, 245), Visible = false };
            var lNewName = new Label { Text = "Customer Name *", Location = new Point(10, 8), AutoSize = true, Font = UITheme.BoldSmallFont };
            var txtNewName = new TextBox { Location = new Point(10, 28), Size = new Size(255, 24), Font = UITheme.BodyFont, PlaceholderText = "Full Name" };

            var lNewPhone = new Label { Text = "Contact Phone *", Location = new Point(280, 8), AutoSize = true, Font = UITheme.BoldSmallFont };
            var txtNewPhone = new TextBox { Location = new Point(280, 28), Size = new Size(W - 290, 24), Font = UITheme.BodyFont, Text = "09" };

            var lNewVeh = new Label { Text = "Vehicle Plate / Model (Optional)", Location = new Point(10, 58), AutoSize = true, Font = UITheme.BoldSmallFont };
            var txtNewVeh = new TextBox { Location = new Point(10, 78), Size = new Size(W - 20, 24), Font = UITheme.BodyFont, PlaceholderText = "Optional — e.g. ABC-1234 (Toyota Vios Silver)" };

            var lNewEmail = new Label { Text = "Email Address (Optional)", Location = new Point(10, 110), AutoSize = true, Font = UITheme.SmallFont };
            var txtNewEmail = new TextBox { Location = new Point(165, 108), Size = new Size(W - 175, 24), Font = UITheme.SmallFont, PlaceholderText = "customer@example.com" };

            pnlNew.Controls.AddRange(new Control[] { lNewName, txtNewName, lNewPhone, txtNewPhone, lNewVeh, txtNewVeh, lNewEmail, txtNewEmail });

            // Fields Container below Customer panel (moves cleanly when toggling Existing vs New)
            var pnlFields = new Panel { Location = new Point(20, top + 94), Size = new Size(W, 760), BackColor = UITheme.CardBg };
            int fTop = 0;

            var lblFollowUpAlert = new Label
            {
                Location = new Point(0, fTop),
                Size = new Size(W, 40),
                BackColor = Color.FromArgb(255, 248, 225),
                ForeColor = Color.FromArgb(140, 70, 0),
                Font = UITheme.BoldSmallFont,
                Padding = new Padding(8, 4, 8, 4),
                Text = "",
                Visible = false
            };
            fTop += 46;

            var lSvc = new Label { Text = "1. Select Services (Check one or more) *", Location = new Point(0, fTop), AutoSize = true, Font = UITheme.BoldSmallFont };
            fTop += 20;
            var clbSvc = new CheckedListBox { Location = new Point(0, fTop), Size = new Size(W, 92), Font = UITheme.BodyFont, CheckOnClick = true, BorderStyle = BorderStyle.FixedSingle, BackColor = Color.White };
            fTop += 100;

            var lDateTime = new Label { Text = "2. Pick Date & 15-Minute Time Slot(s) (8:00 AM – 6:00 PM) *", Location = new Point(0, fTop), AutoSize = true, Font = UITheme.BoldSmallFont, UseMnemonic = false };
            fTop += 20;
            var schedulePicker = new BookingSchedulePicker(_api, 30, null, W) { Location = new Point(0, fTop) };
            fTop += schedulePicker.Height + 10;

            var lSource = new Label { Text = "Visit / Booking Source *", Location = new Point(0, fTop), AutoSize = true, Font = UITheme.BoldSmallFont };
            fTop += 20;
            var cmbSource = new ComboBox { Location = new Point(0, fTop), Size = new Size(W, 26), DropDownStyle = ComboBoxStyle.DropDownList, Font = UITheme.BodyFont };
            cmbSource.Items.AddRange(new object[]
            {
                "Walk-in (Direct Bay Arrival)",
                "Phone Call",
                "Facebook Messenger / Post",
                "Instagram DM",
                "Viber / WhatsApp Message",
                "Website / Online Form",
                "SMS Text Message",
                "Customer Referral"
            });
            cmbSource.SelectedIndex = isWalkIn ? 0 : 1;
            fTop += 34;

            bool canUsePromos = _api.HasModule("PromotionOffers");
            bool canUseFollowUps = _api.HasModule("ActivitiesFollowUps");
            bool canUseLoyalty = _api.HasModule("BIAnalytics") || canUsePromos;
            bool canUseReferrals = _api.HasModule("CustomerReferrals");

            var lPromo = new Label { Text = "Apply Promotion / Freebie Offer (Optional)", Location = new Point(0, fTop), AutoSize = true, Font = UITheme.BoldSmallFont, Visible = canUsePromos };
            if (canUsePromos) fTop += 20;
            var cmbPromo = new ComboBox { Location = new Point(0, fTop), Size = new Size(W, 26), DropDownStyle = ComboBoxStyle.DropDownList, Font = UITheme.BodyFont, Visible = canUsePromos };
            if (canUsePromos) fTop += 32;

            var lLoyalty = new Label
            {
                Text = "Redeem Loyalty Points (Balance: 0 pts • 20 pts = ₱50 OFF)",
                Location = new Point(0, fTop),
                AutoSize = true,
                Font = UITheme.BoldSmallFont,
                Visible = canUseLoyalty,
                UseMnemonic = false
            };
            if (canUseLoyalty) fTop += 20;
            var cmbRedeemPts = new ComboBox
            {
                Location = new Point(0, fTop),
                Size = new Size(W, 26),
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = UITheme.BodyFont,
                Visible = canUseLoyalty
            };
            if (canUseLoyalty) fTop += 32;

            var chkApplyReferral = new CheckBox
            {
                Location = new Point(0, fTop),
                Size = new Size(W, 24),
                Font = UITheme.BoldSmallFont,
                ForeColor = Color.FromArgb(22, 101, 52),
                Text = "Apply Qualified Referral Reward (-₱50.00)",
                Checked = false,
                Visible = false,
                Cursor = Cursors.Hand
            };

            var lblPricePreview = new Label
            {
                Location = new Point(0, fTop),
                Size = new Size(W, 34),
                Font = UITheme.BoldSmallFont,
                ForeColor = UITheme.PrimaryBurgundy,
                Text = "Final Total: ₱0.00",
                AutoEllipsis = false,
                UseMnemonic = false
            };
            fTop += 38;

            var lStaff = new Label { Text = "Detailer / Staff (Auto-Assigned or Choose Available)", Location = new Point(0, fTop), AutoSize = true, Font = UITheme.BoldSmallFont };
            fTop += 20;
            var cmbStaff = new ComboBox { Location = new Point(0, fTop), Size = new Size(W, 26), DropDownStyle = ComboBoxStyle.DropDownList, Font = UITheme.BodyFont };
            fTop += 34;

            var lInitStat = new Label { Text = "Initial Queue Status", Location = new Point(0, fTop), AutoSize = true, Font = UITheme.BoldSmallFont };
            fTop += 20;

            var cmbInitStat = new ComboBox { Location = new Point(0, fTop), Size = new Size(W, 26), DropDownStyle = ComboBoxStyle.DropDownList, Font = UITheme.BodyFont };
            cmbInitStat.Items.AddRange(new object[] { "Pending", "In Queue", "In Progress", "Completed" });
            cmbInitStat.SelectedIndex = isWalkIn ? 2 : 1;
            fTop += 34;

            var lNotes = new Label { Text = "Service Notes / Special Requests", Location = new Point(0, fTop), AutoSize = true, Font = UITheme.BoldSmallFont };
            fTop += 20;
            var txtNotes = new TextBox { Location = new Point(0, fTop), Size = new Size(W, 50), Multiline = true, Font = UITheme.BodyFont, PlaceholderText = "e.g. Free seat cleaning included, customer waiting in lounge" };
            fTop += 60;
            pnlFields.Height = fTop + 10;

            pnlFields.Controls.AddRange(new Control[]
            {
                lblFollowUpAlert, lSvc, clbSvc, lDateTime, schedulePicker, lSource, cmbSource,
                lPromo, cmbPromo, lLoyalty, cmbRedeemPts, chkApplyReferral, lblPricePreview,
                lStaff, cmbStaff, lInitStat, cmbInitStat,
                lNotes, txtNotes
            });

            // Load Customers
            var allCustList = new List<(int Id, string Display)>();
            var custDoc = await _api.GetTenantCustomersAsync();
            if (custDoc.HasValue && custDoc.Value.ValueKind == JsonValueKind.Array)
            {
                foreach (var c in custDoc.Value.EnumerateArray())
                {
                    int cid = c.GetProperty("customerId").GetInt32();
                    string cName = c.TryGetProperty("customerName", out var cn) ? cn.GetString() ?? "" : "";
                    string cPhone = c.TryGetProperty("contactNumber", out var cp) ? cp.GetString() ?? "" : (c.TryGetProperty("phoneNumber", out var pn) ? pn.GetString() ?? "" : "");
                    string cVeh = c.TryGetProperty("address", out var a) ? a.GetString() ?? "" : "";
                    allCustList.Add((cid, $"{cName} - {cPhone} ({cVeh})"));
                }
            }

            // Load Services
            var svcIds = new List<int>();
            var svcPrices = new List<decimal>();
            var svcDurations = new List<int>();
            var svcDoc = await _api.GetTenantServicesAsync();
            if (svcDoc.HasValue && svcDoc.Value.ValueKind == JsonValueKind.Array)
            {
                foreach (var s in svcDoc.Value.EnumerateArray())
                {
                    if (s.TryGetProperty("isActive", out var ia) && !ia.GetBoolean()) continue;
                    svcIds.Add(s.GetProperty("serviceId").GetInt32());
                    decimal pr = s.GetProperty("price").GetDecimal();
                    int dur = s.TryGetProperty("durationMinutes", out var dm) && dm.ValueKind == JsonValueKind.Number && dm.GetInt32() > 0 ? dm.GetInt32() : 30;
                    svcPrices.Add(pr);
                    svcDurations.Add(dur);
                    clbSvc.Items.Add($"{s.GetProperty("serviceName").GetString()} — ₱{pr:N2} ({dur} mins)");
                }
            }
            if (clbSvc.Items.Count > 0) clbSvc.SetItemChecked(0, true);

            // Load Active Promotions (Discount + Freebie) - Platinum only
            var promoList = new List<(int? Id, string Code, string Title, string Type, decimal Val)>();
            promoList.Add((null, "", "None", "None", 0m));
            cmbPromo.Items.Add("-- No Promotion --");
            if (canUsePromos)
            {
                var promoDoc = await _api.GetTenantPromotionsAsync();
                if (promoDoc.HasValue && promoDoc.Value.ValueKind == JsonValueKind.Array)
                {
                    foreach (var p in promoDoc.Value.EnumerateArray())
                    {
                        if (p.TryGetProperty("isActive", out var ia) && !ia.GetBoolean()) continue;
                        int pid = p.GetProperty("promotionId").GetInt32();
                        string pCode = p.GetProperty("promoCode").GetString() ?? "";
                        string pTitle = p.GetProperty("title").GetString() ?? "";
                        string pType = p.GetProperty("discountType").GetString() ?? "Percentage";
                        decimal pVal = p.GetProperty("discountValue").GetDecimal();
                        promoList.Add((pid, pCode, pTitle, pType, pVal));
                        string tag = pType == "Freebie" ? "Freebie / Perk" : (pType == "Percentage" ? $"{pVal:N0}% OFF" : $"₱{pVal:N2} OFF");
                        cmbPromo.Items.Add($"[{pCode}] {pTitle} ({tag})");
                    }
                }
            }
            cmbPromo.SelectedIndex = 0;

            decimal GetCheckedSubtotal()
            {
                decimal sum = 0m;
                foreach (int idx in clbSvc.CheckedIndices)
                    if (idx >= 0 && idx < svcPrices.Count) sum += svcPrices[idx];
                return sum;
            }

            int GetCheckedDurationMinutes()
            {
                int sum = 0;
                foreach (int idx in clbSvc.CheckedIndices)
                    if (idx >= 0 && idx < svcDurations.Count) sum += svcDurations[idx];
                return sum > 0 ? sum : 30;
            }

            var loyaltyRedeemOptions = new List<int> { 0 };
            int loyaltyUnitPoints = 20;
            decimal loyaltyUnitPhp = 50m;
            decimal referralDiscountPhp = 50m;

            void PopulateLoyaltyRedeemDropdown(int balance, string? emptyReason = null)
            {
                loyaltyRedeemOptions.Clear();
                cmbRedeemPts.Items.Clear();
                loyaltyRedeemOptions.Add(0);
                cmbRedeemPts.Items.Add(emptyReason ?? (balance < loyaltyUnitPoints
                    ? $"— Need at least {loyaltyUnitPoints} pts to redeem (Current: {balance} pts) —"
                    : "— Don't redeem loyalty points —"));

                if (balance >= loyaltyUnitPoints)
                {
                    for (int pts = loyaltyUnitPoints; pts <= Math.Min(200, balance); pts += loyaltyUnitPoints)
                    {
                        decimal pesoOff = (pts / loyaltyUnitPoints) * loyaltyUnitPhp;
                        loyaltyRedeemOptions.Add(pts);
                        cmbRedeemPts.Items.Add($"Redeem {pts} pts (-₱{pesoOff:N2} OFF)");
                    }
                }
                cmbRedeemPts.SelectedIndex = 0;
                cmbRedeemPts.Enabled = canUseLoyalty && balance >= loyaltyUnitPoints;
            }
            PopulateLoyaltyRedeemDropdown(0);

            int GetSelectedRedeemPoints()
                => (canUseLoyalty && cmbRedeemPts.SelectedIndex > 0 && cmbRedeemPts.SelectedIndex < loyaltyRedeemOptions.Count)
                    ? loyaltyRedeemOptions[cmbRedeemPts.SelectedIndex]
                    : 0;

            void LayoutPerksAndTotals()
            {
                int yCursor = chkApplyReferral.Visible ? chkApplyReferral.Bottom + 4 : chkApplyReferral.Top;
                lblPricePreview.Location = new Point(0, yCursor);
                int shift = (yCursor + lblPricePreview.Height + 6) - lStaff.Top;
                if (shift != 0)
                {
                    foreach (var ctrl in new Control[] { lStaff, cmbStaff, lInitStat, cmbInitStat, lNotes, txtNotes })
                        ctrl.Top += shift;
                    pnlFields.Height = txtNotes.Bottom + 18;
                }
            }

            void UpdatePricePreview(bool syncSchedule = false)
            {
                int count = clbSvc.CheckedIndices.Count;
                decimal basePrice = GetCheckedSubtotal();
                int durMins = GetCheckedDurationMinutes();
                if (syncSchedule) schedulePicker.SetServiceDuration(durMins);

                if (count == 0)
                {
                    lblPricePreview.Text = "Select at least 1 service  •  Total: PHP 0.00";
                    return;
                }

                decimal running = basePrice;
                var parts = new List<string> { $"Services ({count}, {durMins}m): ₱{basePrice:N2}" };

                if (cmbPromo.SelectedIndex > 0 && cmbPromo.SelectedIndex < promoList.Count)
                {
                    var pr = promoList[cmbPromo.SelectedIndex];
                    if (pr.Type == "Freebie")
                    {
                        parts.Add($"Freebie: {pr.Title} ({pr.Code})");
                    }
                    else
                    {
                        decimal disc = pr.Type == "Percentage"
                            ? Math.Round(running * (pr.Val / 100m), 2)
                            : Math.Min(running, pr.Val);
                        running = Math.Max(0m, running - disc);
                        parts.Add($"Promo ({pr.Code}): -₱{disc:N2}");
                    }
                }

                if (chkApplyReferral.Visible && chkApplyReferral.Checked)
                {
                    decimal refDisc = Math.Min(running, referralDiscountPhp);
                    running = Math.Max(0m, running - refDisc);
                    parts.Add($"Referral: -₱{refDisc:N2}");
                }

                int redeemPts = GetSelectedRedeemPoints();
                if (redeemPts > 0)
                {
                    decimal ptsDisc = Math.Min(running, (redeemPts / loyaltyUnitPoints) * loyaltyUnitPhp);
                    running = Math.Max(0m, running - ptsDisc);
                    parts.Add($"Loyalty ({redeemPts} pts): -₱{ptsDisc:N2}");
                }

                parts.Add($"Final: ₱{running:N2}");
                lblPricePreview.Text = string.Join("  |  ", parts);
            }
            clbSvc.ItemCheck += (s, e) =>
            {
                if (dlg.IsHandleCreated) dlg.BeginInvoke(new Action(() => UpdatePricePreview(true)));
            };
            cmbPromo.SelectedIndexChanged += (s, e) => UpdatePricePreview(false);
            cmbRedeemPts.SelectedIndexChanged += (s, e) => UpdatePricePreview(false);
            chkApplyReferral.CheckedChanged += (s, e) => UpdatePricePreview(false);
            schedulePicker.SetServiceDuration(GetCheckedDurationMinutes());
            UpdatePricePreview(false);

            async Task CheckCustomerFollowUpAsync()
            {
                lblFollowUpAlert.Visible = false;
                chkApplyReferral.Visible = false;
                chkApplyReferral.Checked = false;

                if (!rbExisting.Checked || cmbCust.SelectedIndex < 0)
                {
                    lLoyalty.Text = "Redeem Loyalty Points (Balance: 0 pts • New customer)";
                    PopulateLoyaltyRedeemDropdown(0, "— Earn +2 to +5 pts (by service price) after Paid wash —");
                    LayoutPerksAndTotals();
                    UpdatePricePreview(false);
                    return;
                }

                if (!(canUseFollowUps || canUseLoyalty || canUseReferrals)) return;

                var selDisplay = cmbCust.SelectedItem?.ToString();
                var match = allCustList.FirstOrDefault(x => x.Display == selDisplay);
                if (match.Id <= 0) return;

                var info = await _api.GetCustomerOpenFollowUpsAsync(match.Id);
                if (info.HasValue)
                {
                    var alerts = new List<string>();
                    if (canUseFollowUps && info.Value.TryGetProperty("openFollowUps", out var fus) && fus.ValueKind == JsonValueKind.Array && fus.GetArrayLength() > 0)
                    {
                        var first = fus[0];
                        var subj = first.TryGetProperty("subject", out var sj) ? sj.GetString() ?? "" : "";
                        var fuNotes = first.TryGetProperty("notes", out var nt) ? nt.GetString() ?? "" : "";
                        string rec = fuNotes.Contains("Recommendation:") ? fuNotes.Substring(fuNotes.IndexOf("Recommendation:") + 15).Trim() : subj;
                        alerts.Add($"Open Follow-up: {rec} (auto-completes on save)");
                    }

                    if (info.Value.TryGetProperty("loyaltyRedeemUnitPoints", out var up) && up.ValueKind == JsonValueKind.Number && up.GetInt32() > 0)
                        loyaltyUnitPoints = up.GetInt32();
                    if (info.Value.TryGetProperty("loyaltyRedeemUnitPhp", out var uphp) && uphp.ValueKind == JsonValueKind.Number && uphp.GetDecimal() > 0)
                        loyaltyUnitPhp = uphp.GetDecimal();
                    if (info.Value.TryGetProperty("referralDiscountPhp", out var rphp) && rphp.ValueKind == JsonValueKind.Number && rphp.GetDecimal() > 0)
                        referralDiscountPhp = rphp.GetDecimal();

                    if (canUseLoyalty && info.Value.TryGetProperty("loyaltyPointsBalance", out var lp) && lp.ValueKind == JsonValueKind.Number)
                    {
                        int bal = Math.Max(0, lp.GetInt32());
                        lLoyalty.Text = $"Redeem Loyalty Points (Balance: {bal} pts • {loyaltyUnitPoints} pts = ₱{loyaltyUnitPhp:N0} OFF)";
                        PopulateLoyaltyRedeemDropdown(bal);
                    }

                    if (canUseReferrals && info.Value.TryGetProperty("qualifiedReferrals", out var qrs) && qrs.ValueKind == JsonValueKind.Array && qrs.GetArrayLength() > 0)
                    {
                        var qr = qrs[0];
                        var rew = qr.TryGetProperty("rewardDescription", out var rw) ? rw.GetString() ?? "Referral Reward" : "Referral Reward";
                        var fr = qr.TryGetProperty("referredCustomerName", out var rf) ? rf.GetString() ?? "a friend" : "a friend";
                        alerts.Add($"Referral Reward Ready ({fr}): {rew} (auto-marks Rewarded!)");
                        chkApplyReferral.Text = $"Apply Qualified Referral Reward (-₱{referralDiscountPhp:N2}) — referred {fr}";
                        chkApplyReferral.Checked = true;
                        chkApplyReferral.Visible = true;
                    }

                    if (alerts.Count > 0)
                    {
                        lblFollowUpAlert.Text = string.Join("\n", alerts);
                        lblFollowUpAlert.Visible = true;
                    }
                }
                LayoutPerksAndTotals();
                UpdatePricePreview(false);
            }

            void FilterCustomers(string search)
            {
                cmbCust.Items.Clear();
                var filtered = string.IsNullOrWhiteSpace(search)
                    ? allCustList
                    : allCustList.Where(x => x.Display.Contains(search, StringComparison.OrdinalIgnoreCase)).ToList();

                foreach (var item in filtered) cmbCust.Items.Add(item.Display);
                if (preselectedCustomerId.HasValue)
                {
                    var target = filtered.FindIndex(x => x.Id == preselectedCustomerId.Value);
                    if (target >= 0) cmbCust.SelectedIndex = target;
                    else if (cmbCust.Items.Count > 0) cmbCust.SelectedIndex = 0;
                }
                else if (cmbCust.Items.Count > 0)
                {
                    cmbCust.SelectedIndex = 0;
                }
            }

            cmbCust.SelectedIndexChanged += async (s, e) => await CheckCustomerFollowUpAsync();
            rbExisting.CheckedChanged += async (s, e) =>
            {
                pnlExisting.Visible = rbExisting.Checked;
                pnlNew.Visible = !rbExisting.Checked;
                pnlFields.Location = new Point(20, rbExisting.Checked ? top + 94 : top + 154);
                await CheckCustomerFollowUpAsync();
            };
            rbNew.CheckedChanged += (s, e) =>
            {
                pnlExisting.Visible = rbExisting.Checked;
                pnlNew.Visible = rbNew.Checked;
                pnlFields.Location = new Point(20, rbNew.Checked ? top + 154 : top + 94);
                if (rbNew.Checked)
                {
                    lblFollowUpAlert.Visible = false;
                    chkApplyReferral.Visible = false;
                    chkApplyReferral.Checked = false;
                    lLoyalty.Text = "Redeem Loyalty Points (Balance: 0 pts • New customer)";
                    PopulateLoyaltyRedeemDropdown(0, "— Earn +2 to +5 pts (by service price) after Paid wash —");
                    LayoutPerksAndTotals();
                    UpdatePricePreview(false);
                }
            };

            FilterCustomers("");
            txtSearchCust.TextChanged += (s, e) => FilterCustomers(txtSearchCust.Text.Trim());

            // Load Staff
            var staffIds = new List<int?>();
            var staffNames = new List<string>();
            staffIds.Add(null);
            staffNames.Add("Auto-Assign");
            cmbStaff.Items.Add("-- Auto-Assign Available Staff --");
            var staffDoc = await _api.GetTenantEmployeesAsync();
            if (staffDoc.HasValue && staffDoc.Value.ValueKind == JsonValueKind.Array)
            {
                foreach (var empItem in staffDoc.Value.EnumerateArray())
                {
                    if (empItem.TryGetProperty("isActive", out var ia) && !ia.GetBoolean()) continue;
                    string empName = empItem.GetProperty("employeeName").GetString() ?? "Staff";
                    staffIds.Add(empItem.GetProperty("employeeId").GetInt32());
                    staffNames.Add(empName);
                    cmbStaff.Items.Add(empName);
                }
            }
            cmbStaff.SelectedIndex = 0;

            bool updatingStaffLabels = false;
            void RefreshStaffDropdownLabels()
            {
                updatingStaffLabels = true;
                int prevIdx = cmbStaff.SelectedIndex;
                var availIds = schedulePicker.AvailableStaffIds;
                bool hasSel = schedulePicker.SelectedStartLocal.HasValue;
                cmbStaff.Items[0] = hasSel
                    ? $"-- Auto-Assign Available Staff ({availIds.Count} free) --"
                    : "-- Auto-Assign Available Staff --";
                for (int i = 1; i < staffIds.Count; i++)
                {
                    int eid = staffIds[i]!.Value;
                    string tag = hasSel ? (availIds.Contains(eid) ? "Available" : "Busy / Conflict") : "";
                    cmbStaff.Items[i] = string.IsNullOrEmpty(tag) ? staffNames[i] : $"{staffNames[i]} ({tag})";
                }
                if (prevIdx >= 0 && prevIdx < cmbStaff.Items.Count) cmbStaff.SelectedIndex = prevIdx;
                updatingStaffLabels = false;
            }
            schedulePicker.SelectionChanged += RefreshStaffDropdownLabels;
            cmbStaff.SelectedIndexChanged += (s, e) =>
            {
                if (updatingStaffLabels) return;
                int? selEmp = cmbStaff.SelectedIndex > 0 && cmbStaff.SelectedIndex < staffIds.Count ? staffIds[cmbStaff.SelectedIndex] : null;
                schedulePicker.SetSelectedStaffFilter(selEmp);
            };

            btnSubmit.Click += async (s, e) =>
            {
                var selectedIds = new List<int>();
                decimal price = 0m;
                foreach (int idx in clbSvc.CheckedIndices)
                {
                    if (idx >= 0 && idx < svcIds.Count)
                    {
                        selectedIds.Add(svcIds[idx]);
                        price += svcPrices[idx];
                    }
                }
                if (selectedIds.Count == 0)
                {
                    MessageBox.Show(dlg, "Please check at least one service.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                if (!schedulePicker.HasValidSelection || !schedulePicker.SelectedStartLocal.HasValue)
                {
                    MessageBox.Show(dlg, "Please select an available future date and time slot (booked/past slots cannot be selected).", "Schedule Unavailable", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                int custId = 0;
                string? newName = null;
                string? newPhone = null;
                string? newVeh = null;
                string? newEmail = null;

                if (rbExisting.Checked)
                {
                    if (cmbCust.SelectedIndex < 0)
                    {
                        MessageBox.Show(dlg, "Please select an existing customer from the list.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                    var selDisplay = cmbCust.SelectedItem?.ToString();
                    var match = allCustList.FirstOrDefault(x => x.Display == selDisplay);
                    custId = match.Id;
                }
                else
                {
                    if (string.IsNullOrWhiteSpace(txtNewName.Text) || string.IsNullOrWhiteSpace(txtNewPhone.Text))
                    {
                        MessageBox.Show(dlg, "Please enter customer name and contact phone.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                    newName = txtNewName.Text.Trim();
                    newPhone = txtNewPhone.Text.Trim();
                    newVeh = txtNewVeh.Text.Trim();
                    newEmail = txtNewEmail.Text.Trim();
                }

                int sId = selectedIds[0];
                int? empId = cmbStaff.SelectedIndex >= 0 ? staffIds[cmbStaff.SelectedIndex] : null;
                int? promoId = (cmbPromo.SelectedIndex > 0 && cmbPromo.SelectedIndex < promoList.Count) ? promoList[cmbPromo.SelectedIndex].Id : null;
                int redeemPts = GetSelectedRedeemPoints();
                bool applyRefReward = chkApplyReferral.Visible && chkApplyReferral.Checked;
                string source = cmbSource.SelectedItem?.ToString() ?? "Walk-in";
                string payMeth = "Cash";
                string initStat = cmbInitStat.SelectedItem?.ToString() ?? "In Queue";
                string notes = txtNotes.Text.Trim();
                DateTime scheduledAt = schedulePicker.SelectedStartLocal.Value;
                int durationMins = schedulePicker.SelectedDurationMinutes;

                btnSubmit.Enabled = false;
                var (ok, msg, bId) = await _api.CreateTenantBookingAdvancedAsync(
                    custId, newName, newPhone, newEmail, newVeh,
                    sId, empId, price, payMeth, source, notes, initStat, scheduledAt, promoId, selectedIds, durationMins, redeemPts, applyRefReward);
                btnSubmit.Enabled = true;

                if (ok)
                {
                    MessageBox.Show(dlg, isWalkIn
                        ? $"Walk-in service recorded under customer profile!\n{msg}"
                        : msg,
                        "Saved", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    dlg.Close();
                }
                else
                {
                    MessageBox.Show(dlg, $"Could not create booking:\n{msg}", "Scheduling Conflict / Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    await schedulePicker.RefreshAvailabilityAsync();
                }
            };

            pnl.Controls.AddRange(new Control[] { rbExisting, rbNew, pnlExisting, pnlNew, pnlFields });
            dlg.Controls.Add(pnl);
            dlg.Controls.Add(pnlBottom);
            dlg.Controls.Add(pnlTop);
            pnl.BringToFront();

            dlg.Shown += async (s, e) =>
            {
                await CheckCustomerFollowUpAsync();
                await schedulePicker.RefreshAvailabilityAsync();
            };
            UIComponents.ShowScaledDialog(dlg, this);
        }

        private async Task ShowEditBookingDialogAsync(int bookingId)
        {
            var data = await _api.GetTenantBookingsAsync(null);
            JsonElement? target = null;
            if (data.HasValue && data.Value.ValueKind == JsonValueKind.Array)
            {
                foreach (var b in data.Value.EnumerateArray())
                {
                    if (b.GetProperty("bookingId").GetInt32() == bookingId)
                    {
                        target = b;
                        break;
                    }
                }
            }

            if (!target.HasValue)
            {
                MessageBox.Show(this, "Could not load booking details.", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            var bkg = target.Value;
            var custName = bkg.GetProperty("customerName").GetString() ?? "";
            var bCode = bkg.GetProperty("bookingCode").GetString() ?? "";
            var curSvcId = bkg.GetProperty("serviceId").GetInt32();
            var curEmpId = bkg.TryGetProperty("employeeId", out var eid) && eid.ValueKind == JsonValueKind.Number ? eid.GetInt32() : (int?)null;
            var curAmount = bkg.GetProperty("totalAmount").GetDecimal();
            var curStatus = bkg.GetProperty("bookingStatus").GetString() ?? "Pending";
            var curNotes = bkg.TryGetProperty("notes", out var nts) ? nts.GetString() ?? "" : "";
            var curPayMethod = bkg.TryGetProperty("paymentMethod", out var pm) ? pm.GetString() ?? "Cash" : "Cash";
            var rawPayStatus = bkg.TryGetProperty("paymentStatus", out var ps) ? ps.GetString() ?? "Unpaid" : "Unpaid";
            var curPayStatus = rawPayStatus.Equals("Paid", StringComparison.OrdinalIgnoreCase) ? "Paid" : "Unpaid";

            var curSvcIds = new HashSet<int>();
            if (bkg.TryGetProperty("serviceIds", out var sIdsArr) && sIdsArr.ValueKind == JsonValueKind.Array)
            {
                foreach (var sidEl in sIdsArr.EnumerateArray())
                    if (sidEl.ValueKind == JsonValueKind.Number) curSvcIds.Add(sidEl.GetInt32());
            }
            if (curSvcIds.Count == 0 && curSvcId > 0) curSvcIds.Add(curSvcId);

            using var dlg = new Form
            {
                Text = $"Edit Booking {bCode} • {custName}",
                Size = new Size(520, 640), AutoScroll = true,
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = UITheme.CardBg
            };

            var pnl = new Panel { Dock = DockStyle.Fill, Padding = new Padding(25), AutoScroll = true };
            int top = 15;

            var l1 = new Label { Text = $"Customer: {custName}", Location = new Point(20, top), AutoSize = true, Font = UITheme.BoldBodyFont };
            top += 28;

            var lSvc = new Label { Text = "Services Selected (Check one or more) *", Location = new Point(20, top), AutoSize = true, Font = UITheme.BoldSmallFont };
            top += 20;
            var clbSvc = new CheckedListBox { Location = new Point(20, top), Size = new Size(440, 96), CheckOnClick = true, BorderStyle = BorderStyle.FixedSingle, BackColor = Color.White, Font = UITheme.BodyFont };
            top += 106;

            var lStaff = new Label { Text = "Assigned Detailer / Staff", Location = new Point(20, top), AutoSize = true, Font = UITheme.BoldSmallFont };
            top += 20;
            var cmbStaff = new ComboBox { Location = new Point(20, top), Size = new Size(440, 26), DropDownStyle = ComboBoxStyle.DropDownList, Font = UITheme.BodyFont };
            top += 36;

            var lAmt = new Label { Text = "Total Amount (PHP) *", Location = new Point(20, top), AutoSize = true, Font = UITheme.BoldSmallFont };
            top += 20;
            var numAmt = new NumericUpDown { Location = new Point(20, top), Size = new Size(200, 26), Minimum = 0, Maximum = 100000, DecimalPlaces = 2, Value = curAmount, Font = UITheme.BodyFont };
            top += 36;

            var lStatus = new Label { Text = "Booking Status *", Location = new Point(20, top), AutoSize = true, Font = UITheme.BoldSmallFont };
            top += 20;
            var cmbStat = new ComboBox { Location = new Point(20, top), Size = new Size(200, 26), DropDownStyle = ComboBoxStyle.DropDownList, Font = UITheme.BodyFont };
            cmbStat.Items.AddRange(new object[] { "Pending", "In Queue", "In Progress", "Completed", "Cancelled" });
            cmbStat.SelectedItem = cmbStat.Items.Contains(curStatus) ? curStatus : "Pending";
            top += 36;

            var lPay = new Label { Text = "Payment Status & Method", Location = new Point(20, top), AutoSize = true, Font = UITheme.BoldSmallFont, UseMnemonic = false };
            top += 20;
            var cmbPayStat = new ComboBox { Location = new Point(20, top), Size = new Size(180, 26), DropDownStyle = ComboBoxStyle.DropDownList, Font = UITheme.BodyFont };
            cmbPayStat.Items.AddRange(new object[] { "Unpaid", "Paid" });
            cmbPayStat.SelectedItem = cmbPayStat.Items.Contains(curPayStatus) ? curPayStatus : "Unpaid";
            cmbPayStat.Enabled = !curPayStatus.Equals("Paid", StringComparison.OrdinalIgnoreCase);

            var cmbPayMeth = new ComboBox { Location = new Point(220, top), Size = new Size(180, 26), DropDownStyle = ComboBoxStyle.DropDownList, Font = UITheme.BodyFont };
            cmbPayMeth.Items.AddRange(new object[] { "Cash", "GCash", "Maya", "Bank Transfer" });
            cmbPayMeth.SelectedItem = cmbPayMeth.Items.Contains(curPayMethod) ? curPayMethod : "Cash";
            top += 36;

            var lNotes = new Label { Text = "Booking Notes & Source", Location = new Point(20, top), AutoSize = true, Font = UITheme.BoldSmallFont, UseMnemonic = false };
            top += 20;
            var txtNotes = new TextBox { Location = new Point(20, top), Size = new Size(440, 50), Multiline = true, Text = curNotes, Font = UITheme.BodyFont };
            top += 62;

            var svcIds = new List<int>();
            var svcPrices = new List<decimal>();
            var sDoc = await _api.GetTenantServicesAsync();
            if (sDoc.HasValue && sDoc.Value.ValueKind == JsonValueKind.Array)
            {
                foreach (var s in sDoc.Value.EnumerateArray())
                {
                    int sid = s.GetProperty("serviceId").GetInt32();
                    bool active = !s.TryGetProperty("isActive", out var ia) || ia.GetBoolean();
                    if (!active && !curSvcIds.Contains(sid)) continue;
                    svcIds.Add(sid);
                    decimal pr = s.GetProperty("price").GetDecimal();
                    svcPrices.Add(pr);
                    int itemIdx = clbSvc.Items.Add($"{s.GetProperty("serviceName").GetString()} - ₱{pr:N2}");
                    if (curSvcIds.Contains(sid)) clbSvc.SetItemChecked(itemIdx, true);
                }
            }
            if (clbSvc.Items.Count > 0 && clbSvc.CheckedIndices.Count == 0) clbSvc.SetItemChecked(0, true);

            clbSvc.ItemCheck += (s, e) =>
            {
                if (!dlg.IsHandleCreated) return;
                dlg.BeginInvoke(new Action(() =>
                {
                    decimal sum = 0m;
                    foreach (int idx in clbSvc.CheckedIndices)
                    {
                        if (idx >= 0 && idx < svcPrices.Count) sum += svcPrices[idx];
                    }
                    numAmt.Value = Math.Min(numAmt.Maximum, Math.Max(numAmt.Minimum, sum));
                }));
            };

            var staffIds = new List<int?>();
            staffIds.Add(null);
            cmbStaff.Items.Add("-- Unassigned --");
            int selStaffIdx = 0;
            var stDoc = await _api.GetTenantEmployeesAsync();
            if (stDoc.HasValue && stDoc.Value.ValueKind == JsonValueKind.Array)
            {
                int idx = 1;
                foreach (var e in stDoc.Value.EnumerateArray())
                {
                    int eidVal = e.GetProperty("employeeId").GetInt32();
                    staffIds.Add(eidVal);
                    cmbStaff.Items.Add($"{e.GetProperty("employeeName").GetString()}");
                    if (curEmpId.HasValue && curEmpId.Value == eidVal) selStaffIdx = idx;
                    idx++;
                }
            }
            cmbStaff.SelectedIndex = selStaffIdx;

            var btnSave = new Button
            {
                Text = "Save Booking Changes",
                Location = new Point(20, top),
                Size = new Size(440, 40),
                BackColor = UITheme.PrimaryBurgundy,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = UITheme.BoldBodyFont,
                Cursor = Cursors.Hand
            };
            btnSave.FlatAppearance.BorderSize = 0;
            btnSave.Click += async (s, e) =>
            {
                var selectedIds = new List<int>();
                foreach (int idx in clbSvc.CheckedIndices)
                    if (idx >= 0 && idx < svcIds.Count) selectedIds.Add(svcIds[idx]);

                if (selectedIds.Count == 0)
                {
                    MessageBox.Show(dlg, "Please select at least one service.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                int? empId = cmbStaff.SelectedIndex >= 0 ? staffIds[cmbStaff.SelectedIndex] : null;
                decimal amt = numAmt.Value;
                string bStat = cmbStat.SelectedItem?.ToString() ?? "Pending";
                string pStat = cmbPayStat.SelectedItem?.ToString() ?? "Unpaid";
                string pMeth = cmbPayMeth.SelectedItem?.ToString() ?? "Cash";

                btnSave.Enabled = false;
                var (ok, msg) = await _api.UpdateTenantBookingDetailsAsync(bookingId, selectedIds[0], empId, amt, bStat, txtNotes.Text.Trim(), pMeth, pStat, selectedIds);
                btnSave.Enabled = true;

                if (ok)
                {
                    MessageBox.Show(dlg, "Booking updated successfully!", "Saved", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    dlg.Close();
                }
                else
                {
                    MessageBox.Show(dlg, $"Error: {msg}", "Failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            };

            pnl.Controls.AddRange(new Control[] { l1, lSvc, clbSvc, lStaff, cmbStaff, lAmt, numAmt, lStatus, cmbStat, lPay, cmbPayStat, cmbPayMeth, lNotes, txtNotes, btnSave });
            dlg.Controls.Add(pnl);
            UIComponents.ShowScaledDialog(dlg, this);
        }

        // ==========================================
        // 3. PROSPECTIVE LEADS & INQUIRIES
        // ==========================================
        private async Task ShowLeadsAsync()
        {
            int navVer = ++_navVersion;
            _contentPanel.Controls.Clear();

            var btnAdd = new Button
            {
                Text = "+ Add Lead",
                Size = new Size(160, 34),
                BackColor = UITheme.PrimaryBurgundy,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = UITheme.BoldSmallFont,
                Cursor = Cursors.Hand
            };
            btnAdd.FlatAppearance.BorderSize = 0;
            btnAdd.Click += async (s, e) =>
            {
                await ShowAddLeadDialogAsync();
                await ShowLeadsAsync();
            };

            var topPanel = CreateHeaderPanel("Prospective Leads & Inquiries", "Track customer inquiries, contacted status, appointment bookings, and conversions", btnAdd);
            _contentPanel.Controls.Add(topPanel);

            var filterBar = new Panel { Dock = DockStyle.Top, Height = 52, BackColor = UITheme.CardBg, Padding = new Padding(20, 10, 20, 10) };
            var lblSearch = new Label { Text = "Search Lead:", Location = new Point(20, 15), AutoSize = true, Font = UITheme.BoldBodyFont };
            var txtSearch = new TextBox { Location = new Point(115, 12), Size = new Size(220, 26), Font = UITheme.BodyFont, PlaceholderText = "Name, phone, or source..." };
            var lblFilter = new Label { Text = "Status:", Location = new Point(352, 15), AutoSize = true, Font = UITheme.BoldBodyFont };
            var cmbStatus = new ComboBox { Location = new Point(408, 12), Size = new Size(150, 26), DropDownStyle = ComboBoxStyle.DropDownList, Font = UITheme.BodyFont };
            cmbStatus.Items.AddRange(new object[] { "All", "New", "Contacted", "Interested", "Booked", "Converted", "Lost" });
            cmbStatus.SelectedIndex = 0;
            filterBar.Controls.AddRange(new Control[] { lblSearch, txtSearch, lblFilter, cmbStatus });
            AddBottomDivider(filterBar);
            UIComponents.ApplyDynamicFilterLayout(filterBar);
            _contentPanel.Controls.Add(filterBar);

            var pnlBody = new Panel { Dock = DockStyle.Fill, BackColor = UITheme.CardBg, Padding = new Padding(20) };
            var grid = CreateBaseGrid();
            grid.Columns.Add("Id", "ID");
            grid.Columns["Id"]!.Visible = false;
            grid.Columns.Add("Code", "Lead #");
            grid.Columns.Add("Name", "Prospective Name");
            grid.Columns.Add("Phone", "Phone");
            grid.Columns.Add("Source", "Source Channel");
            grid.Columns.Add("Status", "Lead Status");
            grid.Columns.Add("Staff", "Assigned Staff");

            grid.Columns.Add(UIComponents.CreateRowMenuColumn("ColLeadActions", "Actions"));

            void ApplyLeadFilter()
            {
                var q = txtSearch.Text.Trim().ToLowerInvariant();
                var st = cmbStatus.SelectedItem?.ToString() ?? "All";
                foreach (DataGridViewRow row in grid.Rows)
                {
                    var rst = row.Cells["Status"].Value?.ToString() ?? "";
                    bool okSt = st == "All" || string.Equals(rst, st, StringComparison.OrdinalIgnoreCase);
                    bool okQ = string.IsNullOrEmpty(q) ||
                        (row.Cells["Name"].Value?.ToString()?.ToLowerInvariant().Contains(q) ?? false) ||
                        (row.Cells["Phone"].Value?.ToString()?.ToLowerInvariant().Contains(q) ?? false) ||
                        (row.Cells["Source"].Value?.ToString()?.ToLowerInvariant().Contains(q) ?? false);
                    row.Visible = okSt && okQ;
                }
            }

            async Task PopulateManagerLeadsAsync()
            {
                var leads = await _api.GetTenantLeadsAsync(null);
                if (navVer != _navVersion || IsDisposed || _contentPanel.IsDisposed || !_contentPanel.Controls.Contains(topPanel)) return;
                grid.Rows.Clear();
                if (leads.HasValue && leads.Value.ValueKind == JsonValueKind.Array)
                {
                    foreach (var l in leads.Value.EnumerateArray())
                    {
                        var id = l.GetProperty("leadId").GetInt32();
                        var code = l.TryGetProperty("leadCode", out var lcp) ? lcp.GetString() ?? "" : "";
                        var name = (l.TryGetProperty("customerName", out var cn) ? cn.GetString() : null)
                                ?? (l.TryGetProperty("fullName", out var fn) ? fn.GetString() : null)
                                ?? $"Lead #{id}";
                        var phone = l.TryGetProperty("phoneNumber", out var ph) ? ph.GetString() ?? "" : "";
                        var src = l.TryGetProperty("leadSource", out var lsrc) ? lsrc.GetString() ?? "" : "";
                        var st = l.TryGetProperty("status", out var stp) ? stp.GetString() ?? "" : (l.TryGetProperty("leadStatus", out var lsp) ? lsp.GetString() ?? "" : "");
                        var staff = l.TryGetProperty("assignedEmployeeName", out var stf) ? stf.GetString() ?? "Unassigned" : "Unassigned";

                        var idx = grid.Rows.Add(id, code, name, phone, src, st, staff);
                        var row = grid.Rows[idx];

                        if (st == "Booked" || st == "Converted") row.Cells["Status"].Style.ForeColor = UITheme.SuccessGreen;
                        else if (st == "Contacted") row.Cells["Status"].Style.ForeColor = UITheme.WarningAmber;
                        else if (st == "Lost") row.Cells["Status"].Style.ForeColor = UITheme.DangerRed;
                        else row.Cells["Status"].Style.ForeColor = UITheme.PrimaryBurgundy;
                        row.Cells["Status"].Style.Font = UITheme.BoldBodyFont;
                    }
                }
                ApplyLeadFilter();
            }

            txtSearch.TextChanged += (s, e) => ApplyLeadFilter();
            cmbStatus.SelectedIndexChanged += (s, e) => ApplyLeadFilter();

            await PopulateManagerLeadsAsync();

            grid.CellContentClick += (s, e) =>
            {
                if (e.RowIndex < 0 || e.ColumnIndex != grid.Columns["ColLeadActions"]!.Index) return;
                var row = grid.Rows[e.RowIndex];
                var leadId = Convert.ToInt32(row.Cells["Id"].Value);
                string leadName = row.Cells["Name"].Value?.ToString() ?? "";
                string leadPhone = row.Cells["Phone"].Value?.ToString() ?? "";
                string leadSource = row.Cells["Source"].Value?.ToString() ?? "Walk-in";
                string currentStatus = row.Cells["Status"].Value?.ToString() ?? "New";

                void OpenLeadStatusDialog()
                {
                    using var dlg = new Form
                    {
                        Text = $"Update Status for Lead #{leadId}",
                        Size = new Size(360, 260),
                        StartPosition = FormStartPosition.CenterParent,
                        FormBorderStyle = FormBorderStyle.FixedDialog,
                        MaximizeBox = false,
                        MinimizeBox = false,
                        BackColor = UITheme.LightBg
                    };

                    var pnlD = new Panel { Dock = DockStyle.Fill, Padding = new Padding(25), BackColor = UITheme.CardBg };
                    var lblPrompt = new Label { Text = "Choose Lead Status:", Font = UITheme.BoldBodyFont, Location = new Point(20, 15), AutoSize = true };
                    var cmbQuick = new ComboBox { Location = new Point(20, 45), Size = new Size(300, 26), DropDownStyle = ComboBoxStyle.DropDownList, Font = UITheme.BodyFont };
                    cmbQuick.Items.AddRange(new object[] { "New", "Contacted", "Interested", "Booked", "Lost" });
                    cmbQuick.SelectedItem = cmbQuick.Items.Contains(currentStatus) ? currentStatus : "New";

                    var btnSave = new Button
                    {
                        Text = "Update Status",
                        Location = new Point(20, 100),
                        Size = new Size(300, 38),
                        BackColor = UITheme.PrimaryBurgundy,
                        ForeColor = Color.White,
                        FlatStyle = FlatStyle.Flat,
                        Font = UITheme.BoldBodyFont,
                        Cursor = Cursors.Hand
                    };
                    btnSave.FlatAppearance.BorderSize = 0;
                    btnSave.Click += async (sender, ev) =>
                    {
                        var newSt = cmbQuick.SelectedItem?.ToString() ?? "New";
                        btnSave.Enabled = false;
                        var (ok, msg) = await _api.UpdateTenantLeadStatusAsync(leadId, newSt, null);
                        btnSave.Enabled = true;

                        if (ok)
                        {
                            dlg.Close();
                            if (newSt == "Booked")
                            {
                                var ans = MessageBox.Show(this,
                                    $"Lead status updated to 'Booked'.\n\nWould you like to schedule an appointment booking and assign a worker now?",
                                    "Schedule Booking Now?",
                                    MessageBoxButtons.YesNo,
                                    MessageBoxIcon.Question);

                                if (ans == DialogResult.Yes)
                                {
                                    await ShowAddBookingForLeadDialogAsync(leadId, leadName, leadPhone, "", leadSource);
                                }
                            }
                            await ShowLeadsAsync();
                        }
                        else
                        {
                            MessageBox.Show(dlg, $"Error updating lead status: {msg}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                        }
                    };

                    pnlD.Controls.AddRange(new Control[] { lblPrompt, cmbQuick, btnSave });
                    dlg.Controls.Add(pnlD);
                    UIComponents.ShowScaledDialog(dlg, this);
                }

                UIComponents.ShowRowActionMenu(
                    grid,
                    e.RowIndex,
                    e.ColumnIndex,
                    ("🔄 Set Status", OpenLeadStatusDialog, UITheme.TextDark),
                    ("📅 Book Appointment", () => this.BeginInvoke(async () => { await ShowAddBookingForLeadDialogAsync(leadId, leadName, leadPhone, "", leadSource); await ShowLeadsAsync(); }), UITheme.SuccessGreen),
                    ("★ Convert to Customer", () => this.BeginInvoke(async () => { await ShowConvertLeadToCustomerDialogAsync(leadId, leadName, leadPhone, "", leadSource); await ShowLeadsAsync(); }), UITheme.SuccessGreen),
                    ("-", () => { }, null),
                    ("✏ Edit Lead", () => this.BeginInvoke(async () => { await ShowEditLeadDialogAsync(leadId); await ShowLeadsAsync(); }), UITheme.PrimaryBurgundy),
                    ("📦 Archive Lead", () => this.BeginInvoke(async () =>
                    {
                        if (MessageBox.Show(this, $"Archive lead '{leadName}'?\n\nOnly Admin can restore archived records from My Account > Archive Center.", "Confirm Archive", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes)
                        {
                            var (ok, msg) = await _api.DeleteTenantLeadAsync(leadId);
                            if (!ok) MessageBox.Show(this, $"Failed to archive lead: {msg}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                            await PopulateManagerLeadsAsync();
                        }
                    }), Color.FromArgb(146, 64, 14)));
            };

            pnlBody.Controls.Add(grid);
            _contentPanel.Controls.Add(pnlBody);
            ArrangeContentPanels(topPanel, filterBar, pnlBody);
        }

        private async Task ShowAddLeadDialogAsync()
        {
            using var dlg = new Form
            {
                Text = "Add Prospective Lead",
                Size = new Size(460, 440),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = UITheme.LightBg
            };

            var pnl = new Panel { Dock = DockStyle.Fill, Padding = new Padding(25), BackColor = UITheme.CardBg };
            int top = 15;

            var l1 = new Label { Text = "Prospective Customer Name *", Location = new Point(20, top), AutoSize = true, Font = UITheme.BoldBodyFont };
            top += 24;
            var tName = new TextBox { Location = new Point(20, top), Size = new Size(400, 26), Font = UITheme.BodyFont };
            top += 36;

            var l2 = new Label { Text = "Phone / Contact Number", Location = new Point(20, top), AutoSize = true, Font = UITheme.BoldBodyFont };
            top += 24;
            var tPhone = new TextBox { Location = new Point(20, top), Size = new Size(400, 26), Font = UITheme.BodyFont };
            top += 36;

            var l3 = new Label { Text = "Lead Source Channel *", Location = new Point(20, top), AutoSize = true, Font = UITheme.BoldBodyFont };
            top += 24;
            var cmbSource = new ComboBox { Location = new Point(20, top), Size = new Size(400, 26), DropDownStyle = ComboBoxStyle.DropDownList, Font = UITheme.BodyFont };
            cmbSource.Items.AddRange(new object[] { "Phone Call", "Facebook Messenger", "Instagram DM", "Walk-in", "SMS / Text Message", "Website" });
            cmbSource.SelectedIndex = 0;
            top += 36;

            var l4 = new Label { Text = "Initial Inquiry / Needs", Location = new Point(20, top), AutoSize = true, Font = UITheme.BoldBodyFont };
            top += 24;
            var tNotes = new TextBox { Location = new Point(20, top), Size = new Size(400, 50), Multiline = true, Font = UITheme.BodyFont };
            top += 60;

            var btnSave = new Button
            {
                Text = "Save Lead Record",
                Location = new Point(20, top),
                Size = new Size(400, 40),
                BackColor = UITheme.PrimaryBurgundy,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = UITheme.BoldBodyFont,
                Cursor = Cursors.Hand
            };
            btnSave.FlatAppearance.BorderSize = 0;

            btnSave.Click += async (s, e) =>
            {
                if (string.IsNullOrWhiteSpace(tName.Text))
                {
                    MessageBox.Show(dlg, "Customer name is required.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                btnSave.Enabled = false;
                var (ok, msg) = await _api.CreateTenantLeadAsync(
                    tName.Text.Trim(),
                    string.IsNullOrWhiteSpace(tPhone.Text) ? "" : tPhone.Text.Trim(),
                    "",
                    "",
                    0m,
                    cmbSource.SelectedItem?.ToString() ?? "Walk-in",
                    string.IsNullOrWhiteSpace(tNotes.Text) ? "" : tNotes.Text.Trim());

                btnSave.Enabled = true;
                if (ok)
                {
                    MessageBox.Show(dlg, "Lead created successfully!", "Success", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    dlg.Close();
                }
                else
                {
                    MessageBox.Show(dlg, $"Error creating lead: {msg}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            };

            pnl.Controls.AddRange(new Control[] { l1, tName, l2, tPhone, l3, cmbSource, l4, tNotes, btnSave });
            dlg.Controls.Add(pnl);
            UIComponents.ShowScaledDialog(dlg, this);
        }

        private async Task ShowEditLeadDialogAsync(int leadId)
        {
            var leads = await _api.GetTenantLeadsAsync();
            JsonElement? target = null;
            if (leads.HasValue && leads.Value.ValueKind == JsonValueKind.Array)
            {
                foreach (var l in leads.Value.EnumerateArray())
                {
                    if (l.GetProperty("leadId").GetInt32() == leadId)
                    {
                        target = l;
                        break;
                    }
                }
            }

            if (!target.HasValue)
            {
                MessageBox.Show(this, "Lead details not found.", "Notice", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            var lItem = target.Value;
            var curName = (lItem.TryGetProperty("customerName", out var cn) ? cn.GetString() : null)
                       ?? (lItem.TryGetProperty("fullName", out var fn) ? fn.GetString() : null)
                       ?? $"Lead #{leadId}";
            var curPhone = lItem.TryGetProperty("phoneNumber", out var ph) ? ph.GetString() ?? "" : "";
            var curStatus = lItem.TryGetProperty("status", out var stp) ? stp.GetString() ?? "New" : (lItem.TryGetProperty("leadStatus", out var lsp) ? lsp.GetString() ?? "New" : "New");
            var curNotes = lItem.TryGetProperty("notes", out var nt) ? nt.GetString() ?? "" : "";

            using var dlg = new Form
            {
                Text = $"Edit Lead #{leadId} – {curName}",
                Size = new Size(460, 360),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = UITheme.LightBg
            };

            var pnl = new Panel { Dock = DockStyle.Fill, Padding = new Padding(25), BackColor = UITheme.CardBg };
            int top = 15;

            var l1 = new Label { Text = $"Prospect: {curName} ({curPhone})", Location = new Point(20, top), AutoSize = true, Font = UITheme.BoldBodyFont, ForeColor = UITheme.PrimaryBurgundy };
            top += 30;

            var l2 = new Label { Text = "Lead Status *", Location = new Point(20, top), AutoSize = true, Font = UITheme.BoldBodyFont };
            top += 24;
            var cmbStatus = new ComboBox { Location = new Point(20, top), Size = new Size(400, 26), DropDownStyle = ComboBoxStyle.DropDownList, Font = UITheme.BodyFont };
            cmbStatus.Items.AddRange(new object[] { "New", "Contacted", "Interested", "Booked", "Lost" });
            cmbStatus.SelectedItem = cmbStatus.Items.Contains(curStatus) ? curStatus : "New";
            top += 36;

            var l3 = new Label { Text = "Agent Discussion Notes / Next Follow-up", Location = new Point(20, top), AutoSize = true, Font = UITheme.BoldBodyFont };
            top += 24;
            var txtNotes = new TextBox { Location = new Point(20, top), Size = new Size(400, 60), Multiline = true, Font = UITheme.BodyFont, Text = curNotes };
            top += 70;

            var btnSave = new Button
            {
                Text = "Update Lead",
                Location = new Point(20, top),
                Size = new Size(400, 40),
                BackColor = UITheme.PrimaryBurgundy,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = UITheme.BoldBodyFont,
                Cursor = Cursors.Hand
            };
            btnSave.FlatAppearance.BorderSize = 0;

            btnSave.Click += async (s, e) =>
            {
                btnSave.Enabled = false;
                var (ok, msg) = await _api.UpdateTenantLeadStatusAsync(leadId, cmbStatus.SelectedItem?.ToString() ?? "New", txtNotes.Text.Trim());
                btnSave.Enabled = true;

                if (ok)
                {
                    MessageBox.Show(dlg, "Lead updated successfully!", "Success", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    dlg.Close();
                }
                else
                {
                    MessageBox.Show(dlg, $"Error updating lead: {msg}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            };

            pnl.Controls.AddRange(new Control[] { l1, l2, cmbStatus, l3, txtNotes, btnSave });
            dlg.Controls.Add(pnl);
            UIComponents.ShowScaledDialog(dlg, this);
        }

        private async Task ShowAddBookingForLeadDialogAsync(int leadId, string leadName, string leadPhone, string leadVeh, string leadSource)
        {
            using var dlg = new Form
            {
                Text = $"Schedule Booking for Lead #{leadId} • {leadName}",
                Size = new Size(600, Math.Min(760, Screen.FromControl(this).WorkingArea.Height - 40)),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.Sizable,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = UITheme.LightBg
            };

            var pnl = new Panel { Dock = DockStyle.Fill, Padding = new Padding(20), BackColor = UITheme.CardBg, AutoScroll = true, AutoScrollMargin = new Size(0, 20) };
            int top = 12;
            const int LW = 530;

            var lblHeader = new Label
            {
                Text = $"Schedule Booking & Assign Worker",
                Font = UITheme.HeaderFont,
                ForeColor = UITheme.PrimaryBurgundy,
                Location = new Point(20, top),
                AutoSize = true
            };
            top += 32;

            var lCustInfo = new Label
            {
                Text = $"Prospect: {leadName}  |  Phone: {leadPhone}",
                Font = UITheme.BoldBodyFont,
                ForeColor = UITheme.DarkBurgundy,
                Location = new Point(20, top),
                AutoSize = true
            };
            top += 28;

            var lVeh = new Label { Text = "Vehicle Plate / Model Details (Optional)", Location = new Point(20, top), AutoSize = true, Font = UITheme.BoldSmallFont };
            top += 20;
            var txtVeh = new TextBox { Location = new Point(20, top), Size = new Size(LW, 24), Font = UITheme.BodyFont, Text = leadVeh, PlaceholderText = "Optional — e.g. ABC-1234 (Toyota Fortuner Black)" };
            top += 32;

            var lSvc = new Label { Text = "1. Services Wanted (Check one or more) *", Location = new Point(20, top), AutoSize = true, Font = UITheme.BoldSmallFont };
            top += 20;
            var clbSvc = new CheckedListBox { Location = new Point(20, top), Size = new Size(LW, 90), CheckOnClick = true, BorderStyle = BorderStyle.FixedSingle, BackColor = Color.White, Font = UITheme.BodyFont };
            var svcIds = new List<int>();
            var svcPrices = new List<decimal>();
            var svcDurations = new List<int>();
            var svcDoc = await _api.GetTenantServicesAsync(includeInactive: false);
            if (svcDoc.HasValue && svcDoc.Value.ValueKind == JsonValueKind.Array)
            {
                foreach (var s in svcDoc.Value.EnumerateArray())
                {
                    svcIds.Add(s.GetProperty("serviceId").GetInt32());
                    decimal pr = s.GetProperty("price").GetDecimal();
                    int dur = s.TryGetProperty("durationMinutes", out var dm) && dm.ValueKind == JsonValueKind.Number && dm.GetInt32() > 0 ? dm.GetInt32() : 30;
                    svcPrices.Add(pr);
                    svcDurations.Add(dur);
                    clbSvc.Items.Add($"{s.GetProperty("serviceName").GetString()} — ₱{pr:N2} ({dur} mins)");
                }
            }
            if (clbSvc.Items.Count > 0) clbSvc.SetItemChecked(0, true);
            top += 96;

            var lblLeadTotal = new Label { Text = "Selected Services Total: ₱0.00", Location = new Point(20, top), AutoSize = true, Font = UITheme.BoldSmallFont, ForeColor = UITheme.PrimaryBurgundy };
            top += 24;

            var lDateTime = new Label { Text = "2. Appointment Date & 15-Minute Time Slot(s) *", Location = new Point(20, top), AutoSize = true, Font = UITheme.BoldSmallFont, UseMnemonic = false };
            top += 20;
            var schedulePicker = new BookingSchedulePicker(_api, 30, null, LW) { Location = new Point(20, top) };
            top += schedulePicker.Height + 10;

            void UpdateLeadTotal(bool syncSched = false)
            {
                decimal sum = 0m;
                int durSum = 0;
                foreach (int idx in clbSvc.CheckedIndices)
                {
                    if (idx >= 0 && idx < svcPrices.Count)
                    {
                        sum += svcPrices[idx];
                        durSum += svcDurations[idx];
                    }
                }
                int mins = durSum > 0 ? durSum : 30;
                lblLeadTotal.Text = $"Selected Services ({clbSvc.CheckedIndices.Count}, {mins} mins) Total: ₱{sum:N2}";
                if (syncSched) schedulePicker.SetServiceDuration(mins);
            }
            clbSvc.ItemCheck += (s, e) => { if (dlg.IsHandleCreated) dlg.BeginInvoke(new Action(() => UpdateLeadTotal(true))); };
            UpdateLeadTotal(true);

            var lStaff = new Label { Text = "Assign Worker / Bay Detailer (Auto-Assigned or Choose Available)", Location = new Point(20, top), AutoSize = true, Font = UITheme.BoldSmallFont };
            top += 20;
            var cmbStaff = new ComboBox { Location = new Point(20, top), Size = new Size(LW, 26), DropDownStyle = ComboBoxStyle.DropDownList, Font = UITheme.BodyFont };
            var staffIds = new List<int?> { null };
            var staffNames = new List<string> { "Auto-Assign" };
            cmbStaff.Items.Add("-- Auto-Assign Available Staff --");
            var staffDoc = await _api.GetTenantEmployeesAsync();
            if (staffDoc.HasValue && staffDoc.Value.ValueKind == JsonValueKind.Array)
            {
                foreach (var emp in staffDoc.Value.EnumerateArray())
                {
                    if (emp.TryGetProperty("isActive", out var ia) && !ia.GetBoolean()) continue;
                    staffIds.Add(emp.GetProperty("employeeId").GetInt32());
                    string empName = emp.TryGetProperty("employeeName", out var en) ? en.GetString() ?? ""
                                   : emp.TryGetProperty("fullName", out var fn) ? fn.GetString() ?? "" : "";
                    staffNames.Add(empName);
                    cmbStaff.Items.Add(empName);
                }
            }
            cmbStaff.SelectedIndex = 0;
            top += 34;

            bool updatingLeadStaff = false;
            schedulePicker.SelectionChanged += () =>
            {
                updatingLeadStaff = true;
                int prev = cmbStaff.SelectedIndex;
                var availIds = schedulePicker.AvailableStaffIds;
                bool hasSel = schedulePicker.SelectedStartLocal.HasValue;
                cmbStaff.Items[0] = hasSel ? $"-- Auto-Assign Available Staff ({availIds.Count} free) --" : "-- Auto-Assign Available Staff --";
                for (int i = 1; i < staffIds.Count; i++)
                {
                    string tag = hasSel ? (availIds.Contains(staffIds[i]!.Value) ? "Available" : "Busy / Conflict") : "";
                    cmbStaff.Items[i] = string.IsNullOrEmpty(tag) ? staffNames[i] : $"{staffNames[i]} ({tag})";
                }
                if (prev >= 0 && prev < cmbStaff.Items.Count) cmbStaff.SelectedIndex = prev;
                updatingLeadStaff = false;
            };
            cmbStaff.SelectedIndexChanged += (s, e) =>
            {
                if (updatingLeadStaff) return;
                int? selEmp = cmbStaff.SelectedIndex > 0 && cmbStaff.SelectedIndex < staffIds.Count ? staffIds[cmbStaff.SelectedIndex] : null;
                schedulePicker.SetSelectedStaffFilter(selEmp);
            };

            var lPay = new Label { Text = "Payment Method", Location = new Point(20, top), AutoSize = true, Font = UITheme.BoldSmallFont };
            top += 20;
            var cmbPay = new ComboBox { Location = new Point(20, top), Size = new Size(245, 26), DropDownStyle = ComboBoxStyle.DropDownList, Font = UITheme.BodyFont };
            cmbPay.Items.AddRange(new object[] { "Cash", "GCash", "Maya", "Bank Transfer" });
            cmbPay.SelectedIndex = 0;

            var lSource = new Label { Text = "Booking Source", Location = new Point(280, top - 20), AutoSize = true, Font = UITheme.BoldSmallFont };
            var cmbSource = new ComboBox { Location = new Point(280, top), Size = new Size(LW - 260, 26), DropDownStyle = ComboBoxStyle.DropDownList, Font = UITheme.BodyFont };
            cmbSource.Items.AddRange(new object[] { "Phone Call", "Facebook Messenger / Post", "Walk-in (Direct Bay Arrival)", "SMS Text Message", "Instagram DM", "Website Online", "Customer Referral" });
            cmbSource.SelectedItem = cmbSource.Items.Contains(leadSource) ? leadSource : "Phone Call";
            if (cmbSource.SelectedIndex < 0) cmbSource.SelectedIndex = 0;
            top += 34;

            var lNotes = new Label { Text = "Special Instructions & Notes", Location = new Point(20, top), AutoSize = true, Font = UITheme.BoldSmallFont, UseMnemonic = false };
            top += 20;
            var txtNotes = new TextBox { Location = new Point(20, top), Size = new Size(LW, 44), Multiline = true, Font = UITheme.BodyFont, Text = $"Booking converted from Lead #{leadId}" };
            top += 54;

            var btnSubmit = new Button
            {
                Text = "✔ Confirm Booking & Assign to Queue",
                Location = new Point(20, top),
                Size = new Size(LW, 42),
                BackColor = UITheme.PrimaryBurgundy,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = UITheme.BoldBodyFont,
                Cursor = Cursors.Hand,
                UseMnemonic = false
            };
            btnSubmit.FlatAppearance.BorderSize = 0;

            btnSubmit.Click += async (s, e) =>
            {
                var selectedIds = new List<int>();
                decimal price = 0m;
                foreach (int idx in clbSvc.CheckedIndices)
                {
                    if (idx >= 0 && idx < svcIds.Count)
                    {
                        selectedIds.Add(svcIds[idx]);
                        price += svcPrices[idx];
                    }
                }
                if (selectedIds.Count == 0)
                {
                    MessageBox.Show(dlg, "Please check at least one service.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                if (!schedulePicker.HasValidSelection || !schedulePicker.SelectedStartLocal.HasValue)
                {
                    MessageBox.Show(dlg, "Please select an available future date and time slot.", "Schedule Unavailable", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                int sId = selectedIds[0];
                int? empId = cmbStaff.SelectedIndex >= 0 ? staffIds[cmbStaff.SelectedIndex] : null;
                string source = cmbSource.SelectedItem?.ToString() ?? leadSource;
                string payMeth = cmbPay.SelectedItem?.ToString() ?? "Cash";
                string vehDetails = txtVeh.Text.Trim();
                string notes = txtNotes.Text.Trim();
                DateTime scheduledAt = schedulePicker.SelectedStartLocal.Value;
                int durMins = schedulePicker.SelectedDurationMinutes;

                btnSubmit.Enabled = false;
                var (ok, msg, bId) = await _api.CreateTenantBookingAdvancedAsync(
                    0, leadName, leadPhone, "", vehDetails,
                    sId, empId, price, payMeth, source, notes, "In Queue", scheduledAt, null, selectedIds, durMins);
                btnSubmit.Enabled = true;

                if (ok)
                {
                    await _api.UpdateTenantLeadStatusAsync(leadId, "Booked", $"Appointment booked (#{bId}) for {scheduledAt:yyyy-MM-dd hh:mm tt}");
                    MessageBox.Show(dlg, $"Booking successfully scheduled (Ref: #{bId}) and added to Washing Queue!\n{msg}", "Booking Confirmed", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    dlg.Close();
                }
                else
                {
                    MessageBox.Show(dlg, $"Could not create booking:\n{msg}", "Scheduling Conflict / Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    await schedulePicker.RefreshAvailabilityAsync();
                }
            };

            pnl.Controls.AddRange(new Control[]
            {
                lblHeader, lCustInfo, lVeh, txtVeh, lSvc, clbSvc, lblLeadTotal,
                lDateTime, schedulePicker, lStaff, cmbStaff, lPay, cmbPay, lSource, cmbSource,
                lNotes, txtNotes, btnSubmit
            });

            dlg.Controls.Add(pnl);
            dlg.Shown += async (s, e) => await schedulePicker.RefreshAvailabilityAsync();
            UIComponents.ShowScaledDialog(dlg, this);
        }

        private async Task ShowConvertLeadToCustomerDialogAsync(int leadId, string leadName, string leadPhone, string leadVeh, string leadSource)
        {
            using var dlg = new Form
            {
                Text = $"Convert Lead #{leadId} to Customer • {leadName}",
                Size = new Size(500, 600),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = UITheme.LightBg
            };

            var pnl = new Panel { Dock = DockStyle.Fill, Padding = new Padding(25), BackColor = UITheme.CardBg, AutoScroll = true };
            int top = 15;

            var lblHeader = new Label
            {
                Text = "Convert Lead to Registered Customer",
                Font = UITheme.HeaderFont,
                ForeColor = UITheme.PrimaryBurgundy,
                Location = new Point(20, top),
                AutoSize = true
            };
            top += 32;

            var l1 = new Label { Text = "Customer Full Name *", Location = new Point(20, top), AutoSize = true, Font = UITheme.BoldSmallFont };
            top += 20;
            var txtName = new TextBox { Location = new Point(20, top), Size = new Size(440, 24), Font = UITheme.BodyFont, Text = leadName };
            top += 34;

            var l2 = new Label { Text = "Contact Phone Number *", Location = new Point(20, top), AutoSize = true, Font = UITheme.BoldSmallFont };
            top += 20;
            var txtPhone = new TextBox { Location = new Point(20, top), Size = new Size(440, 24), Font = UITheme.BodyFont, Text = leadPhone };
            top += 34;

            var l3 = new Label { Text = "Vehicle Details (Plate & Model) (Optional)", Location = new Point(20, top), AutoSize = true, Font = UITheme.BoldSmallFont, UseMnemonic = false };
            top += 20;
            var txtVeh = new TextBox { Location = new Point(20, top), Size = new Size(440, 24), Font = UITheme.BodyFont, Text = leadVeh, PlaceholderText = "Optional — e.g. ABC-1234 (Toyota Vios Silver)" };
            top += 34;

            var l4 = new Label { Text = "Email Address (Optional)", Location = new Point(20, top), AutoSize = true, Font = UITheme.BoldSmallFont };
            top += 20;
            var txtEmail = new TextBox { Location = new Point(20, top), Size = new Size(440, 24), Font = UITheme.BodyFont, PlaceholderText = "customer@example.com" };
            top += 34;

            var l5 = new Label { Text = "Residential / Billing Address", Location = new Point(20, top), AutoSize = true, Font = UITheme.BoldSmallFont };
            top += 20;
            var txtAddress = new TextBox { Location = new Point(20, top), Size = new Size(440, 24), Font = UITheme.BodyFont, PlaceholderText = "City / District" };
            top += 34;

            var l6 = new Label { Text = "Conversion Notes / Walk-in History", Location = new Point(20, top), AutoSize = true, Font = UITheme.BoldSmallFont };
            top += 20;
            var txtNotes = new TextBox { Location = new Point(20, top), Size = new Size(440, 48), Multiline = true, Font = UITheme.BodyFont, Text = $"Converted from walk-in/inquiry Lead #{leadId} (Source: {leadSource})" };
            top += 58;

            var btnSubmit = new Button
            {
                Text = "Convert & Register Only",
                Location = new Point(20, top),
                Size = new Size(212, 42),
                BackColor = UITheme.GoldAccent,
                ForeColor = Color.Black,
                FlatStyle = FlatStyle.Flat,
                Font = UITheme.BoldSmallFont,
                Cursor = Cursors.Hand,
                UseMnemonic = false
            };
            btnSubmit.FlatAppearance.BorderSize = 0;

            var btnConvertAndBook = new Button
            {
                Text = "✔ Convert & Schedule Wash",
                Location = new Point(242, top),
                Size = new Size(218, 42),
                BackColor = UITheme.PrimaryBurgundy,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = UITheme.BoldSmallFont,
                Cursor = Cursors.Hand,
                UseMnemonic = false
            };
            btnConvertAndBook.FlatAppearance.BorderSize = 0;

            async Task ExecuteConversionAsync(bool openBookingAfter)
            {
                if (string.IsNullOrWhiteSpace(txtName.Text) || string.IsNullOrWhiteSpace(txtPhone.Text))
                {
                    MessageBox.Show(dlg, "Customer name and contact number are required.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                btnSubmit.Enabled = false;
                btnConvertAndBook.Enabled = false;
                var (ok, msg, newCustId) = await _api.ConvertTenantLeadWithIdAsync(
                    leadId,
                    null,
                    txtName.Text.Trim(),
                    txtPhone.Text.Trim(),
                    txtVeh.Text.Trim(),
                    txtEmail.Text.Trim(),
                    txtAddress.Text.Trim(),
                    txtNotes.Text.Trim());
                btnSubmit.Enabled = true;
                btnConvertAndBook.Enabled = true;

                if (ok)
                {
                    string cname = txtName.Text.Trim();
                    if (openBookingAfter)
                    {
                        dlg.Close();
                        await ShowNewBookingDialogAsync(newCustId > 0 ? newCustId : null, cname, isWalkIn: false);
                    }
                    else
                    {
                        MessageBox.Show(dlg, $"Lead '{cname}' successfully converted to Customer with full car & contact details!", "Customer Registered", MessageBoxButtons.OK, MessageBoxIcon.Information);
                        dlg.Close();
                    }
                }
                else
                {
                    MessageBox.Show(dlg, $"Conversion failed: {msg}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }

            btnSubmit.Click += async (s, e) => await ExecuteConversionAsync(openBookingAfter: false);
            btnConvertAndBook.Click += async (s, e) => await ExecuteConversionAsync(openBookingAfter: true);

            pnl.Controls.AddRange(new Control[]
            {
                lblHeader, l1, txtName, l2, txtPhone, l3, txtVeh,
                l4, txtEmail, l5, txtAddress, l6, txtNotes, btnSubmit, btnConvertAndBook
            });

            dlg.Controls.Add(pnl);
            UIComponents.ShowScaledDialog(dlg, this);
        }

        // ==========================================
        // PROMOTIONS & OFFERS (WITH ELIGIBILITY TARGETING)
        // ==========================================
        private async Task ShowPromotionsAsync()
        {
            int navVer = ++_navVersion;
            _contentPanel.Controls.Clear();

            var btnAdd = new Button
            {
                Text = "+ Add Promotion",
                Size = new Size(160, 34),
                BackColor = UITheme.PrimaryBurgundy,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = UITheme.BoldSmallFont,
                Cursor = Cursors.Hand
            };
            btnAdd.FlatAppearance.BorderSize = 0;
            btnAdd.Click += async (s, e) =>
            {
                await ShowAddPromotionDialogAsync();
                await ShowPromotionsAsync();
            };

            var topPanel = CreateHeaderPanel("Promotion Offers & Eligibility Targeting", "Create promo codes, set inactivity eligibility (e.g. 90+ days for Welcome Back), and generate promo follow-ups", btnAdd);
            _contentPanel.Controls.Add(topPanel);

            var pnlBody = new Panel { Dock = DockStyle.Fill, BackColor = UITheme.CardBg, Padding = new Padding(20) };
            var grid = CreateBaseGrid();
            grid.Columns.Add("Id", "ID");
            grid.Columns["Id"]!.Visible = false;
            grid.Columns.Add("PromoCode", "Promo Code");
            grid.Columns.Add("Title", "Promotion Title");
            grid.Columns.Add("Description", "Terms & Details");
            grid.Columns.Add("Discount", "Discount");
            grid.Columns.Add("Eligibility", "Eligibility");
            grid.Columns.Add("Status", "Status");
            grid.Columns.Add("Validity", "Valid Period");

            grid.Columns["Description"]!.FillWeight = 140;

            grid.Columns.Add(UIComponents.CreateRowMenuColumn("ColPromoActions", "Actions"));

            var promos = await _api.GetTenantPromotionsAsync();
            if (navVer != _navVersion || IsDisposed || _contentPanel.IsDisposed || !_contentPanel.Controls.Contains(topPanel)) return;
            if (promos.HasValue && promos.Value.ValueKind == JsonValueKind.Array)
            {
                foreach (var p in promos.Value.EnumerateArray())
                {
                    bool isActive = p.TryGetProperty("isActive", out var ia) && ia.GetBoolean();
                    if (!isActive) continue;

                    var id = p.GetProperty("promotionId").GetInt32();
                    var code = p.GetProperty("promoCode").GetString() ?? "";
                    var title = p.GetProperty("title").GetString() ?? "";
                    var desc = p.TryGetProperty("description", out var ds) ? ds.GetString() ?? "" : "";
                    var type = p.GetProperty("discountType").GetString() ?? "";
                    var val = p.GetProperty("discountValue").GetDecimal();
                    int minDays = p.TryGetProperty("minInactiveDays", out var md) ? md.GetInt32() : 0;
                    string disc = type == "Freebie" ? "Freebie / Perk" : (type == "Percentage" ? $"{val:N0}% OFF" : $"₱{val:N2} OFF");
                    string elig = minDays <= 0 ? "All Customers" : $"{minDays}+ days inactive";
                    var start = p.TryGetProperty("startDate", out var sd) ? sd.GetString()?.Split('T')[0] ?? "" : "";
                    var end = p.TryGetProperty("endDate", out var ed) ? ed.GetString()?.Split('T')[0] ?? "" : "";
                    string validity = $"{start} to {end}";

                    var idx = grid.Rows.Add(id, code, title, desc, disc, elig, "Active", validity);
                    var row = grid.Rows[idx];
                    row.Cells["Status"].Style.ForeColor = UITheme.SuccessGreen;
                    row.Cells["Status"].Style.Font = UITheme.BoldBodyFont;
                }
            }

            grid.CellContentClick += (s, e) =>
            {
                if (e.RowIndex < 0 || e.ColumnIndex != grid.Columns["ColPromoActions"]!.Index) return;
                var id = Convert.ToInt32(grid.Rows[e.RowIndex].Cells["Id"].Value);
                var code = grid.Rows[e.RowIndex].Cells["PromoCode"].Value?.ToString() ?? "";
                var title = grid.Rows[e.RowIndex].Cells["Title"].Value?.ToString() ?? "";

                UIComponents.ShowRowActionMenu(
                    grid,
                    e.RowIndex,
                    e.ColumnIndex,
                    ("👥 Eligible Customers", () => this.BeginInvoke(async () => await ShowEligibleCustomersDialogAsync(id, code, title)), UITheme.SuccessGreen),
                    ("✏ Edit Promotion", () => this.BeginInvoke(async () => { await ShowEditPromotionDialogAsync(id); await ShowPromotionsAsync(); }), UITheme.PrimaryBurgundy),
                    ("📦 Archive Promotion", () => this.BeginInvoke(async () =>
                    {
                        if (MessageBox.Show(this, $"Archive promotion '{code} - {title}'?\n\nOnly Admin can restore it from My Account > Archive Center.", "Confirm Archive", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                            return;
                        var (ok, msg) = await _api.DeleteTenantPromotionAsync(id);
                        if (!ok)
                        {
                            MessageBox.Show(this, $"Failed to archive promotion: {msg}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                        }
                        await ShowPromotionsAsync();
                    }), Color.FromArgb(146, 64, 14)));
            };

            pnlBody.Controls.Add(grid);
            _contentPanel.Controls.Add(pnlBody);
            ArrangeContentPanels(topPanel, null, pnlBody);
        }

        private async Task ShowEligibleCustomersDialogAsync(int promoId, string promoCode, string promoTitle)
        {
            using var dlg = new Form
            {
                Text = $"Eligible Customers - {promoCode} ({promoTitle})",
                Size = new Size(860, 560),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.Sizable,
                MinimumSize = new Size(720, 440),
                BackColor = UITheme.LightBg
            };

            var topBar = new Panel { Dock = DockStyle.Top, Height = 64, BackColor = UITheme.CardBg, Padding = new Padding(20, 12, 20, 12) };
            var lblInfo = new Label { Text = $"Loading eligible customers for {promoCode}...", Location = new Point(20, 14), AutoSize = true, Font = UITheme.BoldBodyFont, ForeColor = UITheme.PrimaryBurgundy };
            var lblSub = new Label { Text = "Customers meeting this promo's inactivity rule can be added directly to Activities & Follow-ups", Location = new Point(20, 38), AutoSize = true, Font = UITheme.SmallFont, ForeColor = UITheme.TextMuted, UseMnemonic = false };

            var btnGenAll = new Button
            {
                Text = "+ Follow-up All Eligible",
                Size = new Size(195, 34),
                Location = new Point(625, 15),
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                BackColor = UITheme.PrimaryBurgundy,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = UITheme.BoldSmallFont,
                Cursor = Cursors.Hand
            };
            btnGenAll.FlatAppearance.BorderSize = 0;
            topBar.Controls.AddRange(new Control[] { lblInfo, lblSub, btnGenAll });

            var pnlGrid = new Panel { Dock = DockStyle.Fill, Padding = new Padding(16), BackColor = UITheme.CardBg };
            var grid = CreateBaseGrid();
            grid.Columns.Add("CustomerId", "ID");
            grid.Columns["CustomerId"]!.Visible = false;
            grid.Columns.Add("CustomerName", "Customer Name");
            grid.Columns.Add("Phone", "Contact Number");
            grid.Columns.Add("LastVisit", "Last Visit");
            grid.Columns.Add("InactiveDays", "Days Inactive");
            grid.Columns.Add("FollowUpStatus", "Follow-up Status");

            var colCreate = new DataGridViewButtonColumn
            {
                Name = "ColCreateFU",
                HeaderText = "Action",
                Text = "+ Follow-up",
                UseColumnTextForButtonValue = true,
                FillWeight = 95
            };
            grid.Columns.Add(colCreate);

            async Task LoadEligibleAsync()
            {
                if (dlg.IsDisposed || grid.IsDisposed || grid.Columns.Count == 0) return;
                grid.Rows.Clear();
                var data = await _api.GetPromotionEligibleCustomersAsync(promoId);
                if (dlg.IsDisposed || grid.IsDisposed || grid.Columns.Count == 0) return;
                if (!data.HasValue)
                {
                    lblInfo.Text = $"Could not load eligible customers for {promoCode}.";
                    return;
                }
                int minDays = data.Value.TryGetProperty("minInactiveDays", out var md) ? md.GetInt32() : 0;
                int count = data.Value.TryGetProperty("eligibleCount", out var ec) ? ec.GetInt32() : 0;
                string ruleTxt = minDays <= 0 ? "All active customers" : $"Inactive {minDays}+ days";
                lblInfo.Text = $"{promoCode} ({ruleTxt}) - {count} Eligible Customer(s)";

                if (data.Value.TryGetProperty("customers", out var arr) && arr.ValueKind == JsonValueKind.Array)
                {
                    foreach (var c in arr.EnumerateArray())
                    {
                        if (dlg.IsDisposed || grid.IsDisposed || grid.Columns.Count == 0) return;
                        var cid = c.GetProperty("customerId").GetInt32();
                        var cname = c.TryGetProperty("customerName", out var cn) ? cn.GetString() ?? "" : "";
                        var phone = c.TryGetProperty("phone", out var ph) ? ph.GetString() ?? "" : "";
                        var lv = c.TryGetProperty("lastVisit", out var lvp) ? lvp.GetString() ?? "" : "";
                        var idays = c.TryGetProperty("inactiveDays", out var idp) ? idp.GetInt32() : 0;
                        var fust = c.TryGetProperty("openFollowUpStatus", out var fs) ? fs.GetString() ?? "Eligible" : "Eligible";

                        var idx = grid.Rows.Add(cid, cname, phone, lv, $"{idays} days", fust);
                        var row = grid.Rows[idx];
                        if (fust == "Eligible")
                        {
                            row.Cells["FollowUpStatus"].Style.ForeColor = UITheme.SuccessGreen;
                            row.Cells["FollowUpStatus"].Style.Font = UITheme.BoldBodyFont;
                        }
                        else
                        {
                            row.Cells["FollowUpStatus"].Style.ForeColor = UITheme.WarningAmber;
                        }
                    }
                }
            }

            btnGenAll.Click += async (s, e) =>
            {
                btnGenAll.Enabled = false;
                var (ok, msg) = await _api.GeneratePromotionFollowUpsAsync(promoId, null);
                btnGenAll.Enabled = true;
                MessageBox.Show(dlg, msg, ok ? "Promo Follow-ups" : "Error", MessageBoxButtons.OK, ok ? MessageBoxIcon.Information : MessageBoxIcon.Error);
                await LoadEligibleAsync();
            };

            grid.CellContentClick += async (s, e) =>
            {
                if (e.RowIndex < 0) return;
                if (e.ColumnIndex != grid.Columns["ColCreateFU"]!.Index) return;
                int cid = Convert.ToInt32(grid.Rows[e.RowIndex].Cells["CustomerId"].Value);
                var (ok, msg) = await _api.GeneratePromotionFollowUpsAsync(promoId, cid);
                MessageBox.Show(dlg, msg, ok ? "Follow-up Created" : "Notice", MessageBoxButtons.OK, ok ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
                await LoadEligibleAsync();
            };

            pnlGrid.Controls.Add(grid);
            dlg.Controls.Add(pnlGrid);
            dlg.Controls.Add(topBar);
            pnlGrid.BringToFront();

            dlg.Shown += async (s, e) => await LoadEligibleAsync();
            UIComponents.ShowScaledDialog(dlg, this);
            await Task.CompletedTask;
        }

        private async Task ShowAddPromotionDialogAsync()
        {
            using var dlg = new Form
            {
                Text = "Create New Promotion Offer",
                Size = new Size(510, 600),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = UITheme.LightBg
            };

            var pnl = new Panel { Dock = DockStyle.Fill, Padding = new Padding(25), BackColor = UITheme.CardBg, AutoScroll = true };
            int top = 15;

            var l1 = new Label { Text = "Promo Code *", Location = new Point(20, top), AutoSize = true, Font = UITheme.BoldBodyFont };
            top += 24;
            var tCode = new TextBox { Location = new Point(20, top), Size = new Size(440, 26), Font = UITheme.BodyFont, PlaceholderText = "e.g. WELCOMEBACK3MONTHS, SUMMER25" };
            top += 36;

            var l2 = new Label { Text = "Promotion Title *", Location = new Point(20, top), AutoSize = true, Font = UITheme.BoldBodyFont };
            top += 24;
            var tTitle = new TextBox { Location = new Point(20, top), Size = new Size(440, 26), Font = UITheme.BodyFont, PlaceholderText = "e.g. Welcome Back 3 Months Special" };
            top += 36;

            var l3 = new Label { Text = "Discount Type & Value *", Location = new Point(20, top), AutoSize = true, Font = UITheme.BoldBodyFont, UseMnemonic = false };
            top += 24;
            var cmbType = new ComboBox { Location = new Point(20, top), Size = new Size(180, 26), DropDownStyle = ComboBoxStyle.DropDownList, Font = UITheme.BodyFont };
            cmbType.Items.AddRange(new object[] { "Percentage", "FixedAmount", "Freebie" });
            cmbType.SelectedIndex = 0;

            var numVal = new NumericUpDown { Location = new Point(210, top), Size = new Size(160, 26), Font = UITheme.BodyFont, Maximum = 100000, DecimalPlaces = 2, Value = 15 };
            cmbType.SelectedIndexChanged += (s, e) => { bool isFree = cmbType.SelectedItem?.ToString() == "Freebie"; numVal.Enabled = !isFree; if (isFree) numVal.Value = 0; };
            top += 36;

            var lElig = new Label { Text = "Customer Eligibility (Min Inactive Days)", Location = new Point(20, top), AutoSize = true, Font = UITheme.BoldBodyFont };
            top += 24;
            var cmbElig = new ComboBox { Location = new Point(20, top), Size = new Size(290, 26), DropDownStyle = ComboBoxStyle.DropDownList, Font = UITheme.BodyFont };
            cmbElig.Items.AddRange(new object[]
            {
                "All Customers (0 days)",
                "Inactive 15+ Days",
                "Inactive 1 Month (30+ days)",
                "Inactive 2 Months (60+ days)",
                "Inactive 3 Months (90+ days)",
                "Custom Days"
            });
            cmbElig.SelectedIndex = 0;
            var numMinDays = new NumericUpDown { Location = new Point(320, top), Size = new Size(140, 26), Font = UITheme.BodyFont, Minimum = 0, Maximum = 3650, Value = 0 };
            cmbElig.SelectedIndexChanged += (s, e) =>
            {
                int[] presets = { 0, 15, 30, 60, 90 };
                if (cmbElig.SelectedIndex >= 0 && cmbElig.SelectedIndex < presets.Length)
                    numMinDays.Value = presets[cmbElig.SelectedIndex];
            };
            top += 36;

            var l4 = new Label { Text = "Terms & Description", Location = new Point(20, top), AutoSize = true, Font = UITheme.BoldBodyFont, UseMnemonic = false };
            top += 24;
            var tDesc = new TextBox { Location = new Point(20, top), Size = new Size(440, 55), Multiline = true, Font = UITheme.BodyFont, PlaceholderText = "Valid for returning clients who have not visited for 3 months..." };
            top += 65;

            var l5 = new Label { Text = "Validity (Start Date -> End Date) *", Location = new Point(20, top), AutoSize = true, Font = UITheme.BoldBodyFont };
            top += 24;
            var dtStart = new DateTimePicker { Location = new Point(20, top), Size = new Size(210, 26), Value = DateTime.Today };
            var dtEnd = new DateTimePicker { Location = new Point(240, top), Size = new Size(220, 26), Value = DateTime.Today.AddDays(30) };
            top += 46;

            var btnSave = new Button
            {
                Text = "Save Promotion Offer",
                Location = new Point(20, top),
                Size = new Size(440, 40),
                BackColor = UITheme.PrimaryBurgundy,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = UITheme.BoldBodyFont,
                Cursor = Cursors.Hand
            };
            btnSave.FlatAppearance.BorderSize = 0;

            btnSave.Click += async (s, e) =>
            {
                if (string.IsNullOrWhiteSpace(tCode.Text) || string.IsNullOrWhiteSpace(tTitle.Text))
                {
                    MessageBox.Show(dlg, "Promo Code and Title are required.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                btnSave.Enabled = false;
                var (ok, msg) = await _api.CreateTenantPromotionAsync(
                    tCode.Text.Trim().ToUpperInvariant(),
                    tTitle.Text.Trim(),
                    string.IsNullOrWhiteSpace(tDesc.Text) ? null : tDesc.Text.Trim(),
                    cmbType.SelectedItem?.ToString() ?? "Percentage",
                    numVal.Value,
                    dtStart.Value,
                    dtEnd.Value,
                    (int)numMinDays.Value);

                btnSave.Enabled = true;
                if (ok)
                {
                    MessageBox.Show(dlg, "Promotion created successfully!", "Success", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    dlg.Close();
                }
                else
                {
                    MessageBox.Show(dlg, $"Error creating promotion: {msg}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            };

            pnl.Controls.AddRange(new Control[] { l1, tCode, l2, tTitle, l3, cmbType, numVal, lElig, cmbElig, numMinDays, l4, tDesc, l5, dtStart, dtEnd, btnSave });
            dlg.Controls.Add(pnl);
            UIComponents.ShowScaledDialog(dlg, this);
        }

        private async Task ShowEditPromotionDialogAsync(int promoId)
        {
            var promos = await _api.GetTenantPromotionsAsync();
            JsonElement? target = null;
            if (promos.HasValue && promos.Value.ValueKind == JsonValueKind.Array)
            {
                foreach (var p in promos.Value.EnumerateArray())
                {
                    if (p.GetProperty("promotionId").GetInt32() == promoId)
                    {
                        target = p;
                        break;
                    }
                }
            }

            if (!target.HasValue)
            {
                MessageBox.Show(this, "Promotion details could not be found.", "Notice", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            var pItem = target.Value;
            var curTitle = pItem.GetProperty("title").GetString() ?? "";
            var curDesc = pItem.TryGetProperty("description", out var ds) ? ds.GetString() ?? "" : "";
            var curType = pItem.GetProperty("discountType").GetString() ?? "Percentage";
            var curVal = pItem.GetProperty("discountValue").GetDecimal();
            int curMinDays = pItem.TryGetProperty("minInactiveDays", out var md) ? md.GetInt32() : 0;
            var curStart = pItem.TryGetProperty("startDate", out var sdt) && sdt.TryGetDateTime(out var sDate) ? sDate : DateTime.Today;
            var curEnd = pItem.TryGetProperty("endDate", out var edt) && edt.TryGetDateTime(out var eDate) ? eDate : DateTime.Today.AddDays(30);

            using var dlg = new Form
            {
                Text = $"Edit Promotion #{promoId} - {pItem.GetProperty("promoCode").GetString()}",
                Size = new Size(510, 560),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = UITheme.LightBg
            };

            var pnl = new Panel { Dock = DockStyle.Fill, Padding = new Padding(25), BackColor = UITheme.CardBg, AutoScroll = true };
            int top = 15;

            var l2 = new Label { Text = "Promotion Title *", Location = new Point(20, top), AutoSize = true, Font = UITheme.BoldBodyFont };
            top += 24;
            var tTitle = new TextBox { Location = new Point(20, top), Size = new Size(440, 26), Font = UITheme.BodyFont, Text = curTitle };
            top += 36;

            var l3 = new Label { Text = "Discount Type & Value *", Location = new Point(20, top), AutoSize = true, Font = UITheme.BoldBodyFont, UseMnemonic = false };
            top += 24;
            var cmbType = new ComboBox { Location = new Point(20, top), Size = new Size(180, 26), DropDownStyle = ComboBoxStyle.DropDownList, Font = UITheme.BodyFont };
            cmbType.Items.AddRange(new object[] { "Percentage", "FixedAmount", "Freebie" });
            cmbType.SelectedItem = curType;

            var numVal = new NumericUpDown { Location = new Point(210, top), Size = new Size(160, 26), Font = UITheme.BodyFont, Maximum = 100000, DecimalPlaces = 2, Value = curVal };
            numVal.Enabled = curType != "Freebie";
            cmbType.SelectedIndexChanged += (s, e) => { bool isFree = cmbType.SelectedItem?.ToString() == "Freebie"; numVal.Enabled = !isFree; if (isFree) numVal.Value = 0; };
            top += 36;

            var lElig = new Label { Text = "Customer Eligibility (Min Inactive Days)", Location = new Point(20, top), AutoSize = true, Font = UITheme.BoldBodyFont };
            top += 24;
            var cmbElig = new ComboBox { Location = new Point(20, top), Size = new Size(290, 26), DropDownStyle = ComboBoxStyle.DropDownList, Font = UITheme.BodyFont };
            cmbElig.Items.AddRange(new object[]
            {
                "All Customers (0 days)",
                "Inactive 15+ Days",
                "Inactive 1 Month (30+ days)",
                "Inactive 2 Months (60+ days)",
                "Inactive 3 Months (90+ days)",
                "Custom Days"
            });
            var numMinDays = new NumericUpDown { Location = new Point(320, top), Size = new Size(140, 26), Font = UITheme.BodyFont, Minimum = 0, Maximum = 3650, Value = Math.Clamp(curMinDays, 0, 3650) };
            cmbElig.SelectedIndex = curMinDays switch { 0 => 0, 15 => 1, 30 => 2, 60 => 3, 90 => 4, _ => 5 };
            cmbElig.SelectedIndexChanged += (s, e) =>
            {
                int[] presets = { 0, 15, 30, 60, 90 };
                if (cmbElig.SelectedIndex >= 0 && cmbElig.SelectedIndex < presets.Length)
                    numMinDays.Value = presets[cmbElig.SelectedIndex];
            };
            top += 36;

            var l4 = new Label { Text = "Terms & Description", Location = new Point(20, top), AutoSize = true, Font = UITheme.BoldBodyFont, UseMnemonic = false };
            top += 24;
            var tDesc = new TextBox { Location = new Point(20, top), Size = new Size(440, 55), Multiline = true, Font = UITheme.BodyFont, Text = curDesc };
            top += 65;

            var l5 = new Label { Text = "Validity (Start Date -> End Date) *", Location = new Point(20, top), AutoSize = true, Font = UITheme.BoldBodyFont };
            top += 24;
            var dtStart = new DateTimePicker { Location = new Point(20, top), Size = new Size(210, 26), Value = curStart };
            var dtEnd = new DateTimePicker { Location = new Point(240, top), Size = new Size(220, 26), Value = curEnd };
            top += 46;

            var btnSave = new Button
            {
                Text = "Update Promotion Offer",
                Location = new Point(20, top),
                Size = new Size(440, 40),
                BackColor = UITheme.PrimaryBurgundy,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = UITheme.BoldBodyFont,
                Cursor = Cursors.Hand
            };
            btnSave.FlatAppearance.BorderSize = 0;

            btnSave.Click += async (s, e) =>
            {
                if (string.IsNullOrWhiteSpace(tTitle.Text))
                {
                    MessageBox.Show(dlg, "Promotion Title is required.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                btnSave.Enabled = false;
                var (ok, msg) = await _api.UpdateTenantPromotionAsync(
                    promoId,
                    tTitle.Text.Trim(),
                    string.IsNullOrWhiteSpace(tDesc.Text) ? null : tDesc.Text.Trim(),
                    cmbType.SelectedItem?.ToString() ?? "Percentage",
                    numVal.Value,
                    dtStart.Value,
                    dtEnd.Value,
                    (int)numMinDays.Value);

                btnSave.Enabled = true;
                if (ok)
                {
                    MessageBox.Show(dlg, "Promotion updated successfully!", "Success", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    dlg.Close();
                }
                else
                {
                    MessageBox.Show(dlg, $"Error updating promotion: {msg}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            };

            pnl.Controls.AddRange(new Control[] { l2, tTitle, l3, cmbType, numVal, lElig, cmbElig, numMinDays, l4, tDesc, l5, dtStart, dtEnd, btnSave });
            dlg.Controls.Add(pnl);
            UIComponents.ShowScaledDialog(dlg, this);
        }

        // ==========================================
        // ACTIVITIES & AUTOMATED RETENTION FOLLOW-UPS
        // ==========================================
        private async Task ShowActivitiesAsync()
        {
            await OperationalWorkflowViews.ShowActivitiesAndFollowUpsHubAsync(
                this,
                _contentPanel,
                _api,
                (custId, custName) => _ = OpenBookingFromFollowUpAsync(custId, custName));
        }

        private async Task OpenBookingFromFollowUpAsync(int custId, string custName)
        {
            await ShowNewBookingDialogAsync(custId, custName, isWalkIn: false);
            await ShowActivitiesAsync();
        }

        // ==========================================
        // 5. MANAGE CUSTOMER REFERRALS (FULL CRM REFERRAL FLOW)
        // ==========================================
        private async Task ShowFeedbacksAsync()
        {
            int navVer = ++_navVersion;
            _contentPanel.Controls.Clear();

            var btnAdd = new Button
            {
                Text = "+ Add Feedback",
                Size = new Size(160, 34),
                BackColor = UITheme.PrimaryBurgundy,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = UITheme.BoldSmallFont,
                Cursor = Cursors.Hand
            };
            btnAdd.FlatAppearance.BorderSize = 0;
            btnAdd.Click += async (s, e) =>
            {
                await ShowAddFeedbackDialogAsync();
                await ShowFeedbacksAsync();
            };

            var topPanel = CreateHeaderPanel("Customer Reviews & Satisfaction", "Quality ratings and operational feedback from completed washes", btnAdd);
            _contentPanel.Controls.Add(topPanel);

            var fbBar = new Panel { Dock = DockStyle.Top, Height = 50, BackColor = UITheme.CardBg, Padding = new Padding(20, 10, 20, 10) };
            var lblRatingFilter = new Label { Text = "Filter by Rating:", Location = new Point(20, 15), AutoSize = true, Font = UITheme.BoldBodyFont };
            var cmbRatingFilter = new ComboBox { Location = new Point(140, 12), Size = new Size(155, 26), DropDownStyle = ComboBoxStyle.DropDownList, Font = UITheme.BodyFont };
            cmbRatingFilter.Items.AddRange(new object[] { "All Ratings", "5 Stars", "4 Stars", "3 Stars", "2 Stars", "1 Star" });
            cmbRatingFilter.SelectedIndex = 0;
            var btnExportFb = UIComponents.CreateRoundedButton("⬇ Export PDF", UITheme.SuccessGreen, Color.White, 120, 30);
            btnExportFb.Location = new Point(310, 10);
            var lblAvgBadge = new Label { Text = "★ Avg Rating: —", Location = new Point(445, 13), AutoSize = true, Font = UITheme.BadgeFont, ForeColor = Color.FromArgb(145, 95, 0), BackColor = UITheme.GoldPillBg, Padding = new Padding(10, 4, 10, 4) };
            fbBar.Controls.AddRange(new Control[] { lblRatingFilter, cmbRatingFilter, btnExportFb, lblAvgBadge });
            AddBottomDivider(fbBar);
            UIComponents.ApplyDynamicFilterLayout(fbBar);
            _contentPanel.Controls.Add(fbBar);

            var pnlBody = new Panel { Dock = DockStyle.Fill, BackColor = UITheme.CardBg, Padding = new Padding(20) };
            var grid = CreateBaseGrid();
            grid.Columns.Add("Id", "ID");
            grid.Columns["Id"]!.Visible = false;
            grid.Columns.Add("Customer", "Customer");
            grid.Columns.Add("Booking", "Booking Ref");
            grid.Columns.Add("Type", "Feedback Category / Type");
            grid.Columns.Add("Rating", "Rating");
            grid.Columns.Add("RatingNum", "RatingNum");
            grid.Columns["RatingNum"]!.Visible = false;
            grid.Columns.Add("Comments", "Customer Review Comments");

            grid.Columns["Type"]!.FillWeight = 130;
            grid.Columns["Comments"]!.FillWeight = 220;

            grid.Columns.Add(UIComponents.CreateRowMenuColumn("ColFeedbackActions", "Actions"));

            double sumRating = 0;
            int cntRating = 0;
            btnExportFb.Click += (s, e) => CsvExportHelper.ExportGridToCsv(this, grid, "Carwash_Feedbacks");
            var fbs = await _api.GetTenantFeedbacksAsync();
            if (navVer != _navVersion || IsDisposed || _contentPanel.IsDisposed || !_contentPanel.Controls.Contains(topPanel)) return;
            if (fbs.HasValue && fbs.Value.ValueKind == JsonValueKind.Array)
            {
                foreach (var f in fbs.Value.EnumerateArray())
                {
                    var id = f.GetProperty("feedbackId").GetInt32();
                    var cust = f.GetProperty("customerName").GetString() ?? "";
                    var bk = f.TryGetProperty("bookingCode", out var bkc) ? bkc.GetString() ?? "Direct Visit" : "Direct Visit";
                    var type = f.TryGetProperty("feedbackType", out var ft) ? ft.GetString() ?? "General / Overall Experience" : "General / Overall Experience";
                    var rating = f.GetProperty("rating").GetInt32();
                    var comments = f.TryGetProperty("comments", out var cm) ? cm.GetString() ?? "" : "";
                    string stars = new string('★', Math.Clamp(rating, 1, 5)) + new string('☆', Math.Clamp(5 - rating, 0, 4));
                    sumRating += rating;
                    cntRating++;

                    var idx = grid.Rows.Add(id, cust, bk, type, $"{stars} ({rating}/5)", rating, comments);
                    grid.Rows[idx].DefaultCellStyle.ForeColor = UITheme.TextDark;
                    grid.Rows[idx].Cells["Rating"].Style.ForeColor = UITheme.WarningAmber;
                    grid.Rows[idx].Cells["Rating"].Style.Font = UITheme.BoldBodyFont;
                }
            }
            lblAvgBadge.Text = cntRating > 0 ? $"★ Avg Rating: {(sumRating / cntRating):F1} / 5.0 ({cntRating} reviews)" : "★ No reviews yet";
            cmbRatingFilter.SelectedIndexChanged += (s, e) =>
            {
                int target = cmbRatingFilter.SelectedIndex == 0 ? 0 : 6 - cmbRatingFilter.SelectedIndex;
                foreach (DataGridViewRow row in grid.Rows)
                {
                    int rn = Convert.ToInt32(row.Cells["RatingNum"].Value ?? 0);
                    row.Visible = target == 0 || rn == target;
                }
            };

            grid.CellContentClick += (s, e) =>
            {
                if (e.RowIndex < 0 || e.ColumnIndex != grid.Columns["ColFeedbackActions"]!.Index) return;
                var id = Convert.ToInt32(grid.Rows[e.RowIndex].Cells["Id"].Value);
                var cust = grid.Rows[e.RowIndex].Cells["Customer"].Value?.ToString() ?? "";
                var currentType = grid.Rows[e.RowIndex].Cells["Type"].Value?.ToString() ?? "General / Overall Experience";
                var currentRating = Convert.ToInt32(grid.Rows[e.RowIndex].Cells["RatingNum"].Value);
                var currentComments = grid.Rows[e.RowIndex].Cells["Comments"].Value?.ToString() ?? "";

                void OpenEditFeedback()
                {
                    using var dlg = new Form
                    {
                        Text = $"Edit Feedback for {cust}",
                        Size = new Size(480, 420),
                        StartPosition = FormStartPosition.CenterParent,
                        FormBorderStyle = FormBorderStyle.FixedDialog,
                        MaximizeBox = false,
                        MinimizeBox = false,
                        BackColor = UITheme.LightBg
                    };

                    var pnl = new Panel { Dock = DockStyle.Fill, Padding = new Padding(25), BackColor = UITheme.CardBg, AutoScroll = true };
                    int top = 15;

                    var l1 = new Label { Text = $"Customer: {cust}", Location = new Point(20, top), AutoSize = true, Font = UITheme.BoldBodyFont, ForeColor = UITheme.PrimaryBurgundy };
                    top += 30;

                    var lType = new Label { Text = "Feedback Category / Type *", Location = new Point(20, top), AutoSize = true, Font = UITheme.BoldBodyFont };
                    top += 24;
                    var cmbType = new ComboBox { Location = new Point(20, top), Size = new Size(420, 26), DropDownStyle = ComboBoxStyle.DropDownList, Font = UITheme.BodyFont };
                    cmbType.Items.AddRange(new object[]
                    {
                        "Service Feedback",
                        "Recommendation / Suggestion",
                        "Complaint / Issue",
                        "Service Quality & Cleanliness",
                        "Staff Politeness & Professionalism",
                        "Speed & Waiting Time",
                        "Pricing & Value",
                        "Facility & Amenities",
                        "General / Overall Experience"
                    });
                    cmbType.SelectedItem = cmbType.Items.Contains(currentType) ? currentType : "General / Overall Experience";
                    if (cmbType.SelectedIndex < 0) cmbType.SelectedIndex = 0;
                    top += 36;

                    var l2 = new Label { Text = "Customer Rating (1 to 5 Stars) *", Location = new Point(20, top), AutoSize = true, Font = UITheme.BoldBodyFont };
                    top += 24;
                    var cmbRating = new ComboBox { Location = new Point(20, top), Size = new Size(200, 26), DropDownStyle = ComboBoxStyle.DropDownList, Font = UITheme.BodyFont };
                    cmbRating.Items.AddRange(new object[] { "5 Stars - Excellent ★★★★★", "4 Stars - Very Good ★★★★☆", "3 Stars - Average ★★★☆☆", "2 Stars - Fair ★★☆☆☆", "1 Star - Poor ★☆☆☆☆" });
                    cmbRating.SelectedIndex = Math.Clamp(5 - currentRating, 0, 4);
                    top += 36;

                    var l3 = new Label { Text = "Review Comments", Location = new Point(20, top), AutoSize = true, Font = UITheme.BoldBodyFont };
                    top += 24;
                    var txtComments = new TextBox { Location = new Point(20, top), Size = new Size(420, 80), Multiline = true, Font = UITheme.BodyFont, Text = currentComments };
                    top += 90;

                    var btnSave = new Button
                    {
                        Text = "Update Feedback",
                        Location = new Point(20, top),
                        Size = new Size(420, 40),
                        BackColor = UITheme.PrimaryBurgundy,
                        ForeColor = Color.White,
                        FlatStyle = FlatStyle.Flat,
                        Font = UITheme.BoldBodyFont,
                        Cursor = Cursors.Hand
                    };
                    btnSave.FlatAppearance.BorderSize = 0;

                    btnSave.Click += async (sender, ev) =>
                    {
                        int newRating = 5 - cmbRating.SelectedIndex;
                        string newType = cmbType.SelectedItem?.ToString() ?? currentType;
                        btnSave.Enabled = false;
                        var (ok, msg) = await _api.UpdateTenantFeedbackAsync(id, newRating, txtComments.Text.Trim(), newType);
                        btnSave.Enabled = true;

                        if (ok)
                        {
                            dlg.Close();
                            await ShowFeedbacksAsync();
                        }
                        else
                        {
                            MessageBox.Show(dlg, $"Error updating feedback: {msg}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                        }
                    };

                    pnl.Controls.AddRange(new Control[] { l1, lType, cmbType, l2, cmbRating, l3, txtComments, btnSave });
                    dlg.Controls.Add(pnl);
                    UIComponents.ShowScaledDialog(dlg, this);
                }

                UIComponents.ShowRowActionMenu(
                    grid,
                    e.RowIndex,
                    e.ColumnIndex,
                    ("✏ Edit Feedback", OpenEditFeedback, UITheme.PrimaryBurgundy),
                    ("📦 Archive Feedback", () => this.BeginInvoke(async () =>
                    {
                        if (MessageBox.Show(this, $"Archive feedback from '{cust}'?", "Confirm Archive", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes)
                        {
                            var (ok, msg) = await _api.DeleteTenantFeedbackAsync(id);
                            if (!ok) MessageBox.Show(this, $"Failed to archive feedback: {msg}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                            await ShowFeedbacksAsync();
                        }
                    }), Color.FromArgb(146, 64, 14)));
            };

            pnlBody.Controls.Add(grid);
            _contentPanel.Controls.Add(pnlBody);
            ArrangeContentPanels(topPanel, fbBar, pnlBody);
        }

        private async Task ShowAddFeedbackDialogAsync()
        {
            using var dlg = new Form
            {
                Text = "Record Customer Feedback",
                Size = new Size(480, 480),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = UITheme.LightBg
            };

            var pnl = new Panel { Dock = DockStyle.Fill, Padding = new Padding(25), BackColor = UITheme.CardBg, AutoScroll = true };
            int top = 15;

            var l1 = new Label { Text = "Select Customer *", Location = new Point(20, top), AutoSize = true, Font = UITheme.BoldBodyFont };
            top += 24;
            var cmbCust = new ComboBox { Location = new Point(20, top), Size = new Size(420, 26), DropDownStyle = ComboBoxStyle.DropDownList, Font = UITheme.BodyFont };
            var custMap = new List<(int Id, string Name)>();

            var custJson = await _api.GetTenantCustomersAsync();
            if (custJson.HasValue && custJson.Value.ValueKind == JsonValueKind.Array)
            {
                foreach (var c in custJson.Value.EnumerateArray())
                {
                    var cid = c.GetProperty("customerId").GetInt32();
                    var name = (c.TryGetProperty("customerName", out var cn) ? cn.GetString() : null)
                            ?? (c.TryGetProperty("fullName", out var fn) ? fn.GetString() : null)
                            ?? $"Customer #{cid}";
                    custMap.Add((cid, name));
                    cmbCust.Items.Add(name);
                }
            }
            if (cmbCust.Items.Count > 0) cmbCust.SelectedIndex = 0;
            top += 36;

            var lType = new Label { Text = "Feedback Category / Type *", Location = new Point(20, top), AutoSize = true, Font = UITheme.BoldBodyFont };
            top += 24;
            var cmbType = new ComboBox { Location = new Point(20, top), Size = new Size(420, 26), DropDownStyle = ComboBoxStyle.DropDownList, Font = UITheme.BodyFont };
            cmbType.Items.AddRange(new object[]
            {
                "Service Feedback",
                "Recommendation / Suggestion",
                "Complaint / Issue",
                "Service Quality & Cleanliness",
                "Staff Politeness & Professionalism",
                "Speed & Waiting Time",
                "Pricing & Value",
                "Facility & Amenities",
                "General / Overall Experience"
            });
            cmbType.SelectedIndex = 0;
            top += 36;

            var l2 = new Label { Text = "Customer Rating (1 to 5 Stars) *", Location = new Point(20, top), AutoSize = true, Font = UITheme.BoldBodyFont };
            top += 24;
            var cmbRating = new ComboBox { Location = new Point(20, top), Size = new Size(200, 26), DropDownStyle = ComboBoxStyle.DropDownList, Font = UITheme.BodyFont };
            cmbRating.Items.AddRange(new object[] { "5 Stars - Excellent ★★★★★", "4 Stars - Very Good ★★★★☆", "3 Stars - Average ★★★☆☆", "2 Stars - Fair ★★☆☆☆", "1 Star - Poor ★☆☆☆☆" });
            cmbRating.SelectedIndex = 0;
            top += 36;

            var l3 = new Label { Text = "Customer Review Comments", Location = new Point(20, top), AutoSize = true, Font = UITheme.BoldBodyFont };
            top += 24;
            var txtComments = new TextBox { Location = new Point(20, top), Size = new Size(420, 80), Multiline = true, Font = UITheme.BodyFont, PlaceholderText = "Customer was very pleased with the express wash and tire dressing..." };
            top += 90;

            var btnSave = new Button
            {
                Text = "Save Feedback",
                Location = new Point(20, top),
                Size = new Size(420, 40),
                BackColor = UITheme.PrimaryBurgundy,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = UITheme.BoldBodyFont,
                Cursor = Cursors.Hand
            };
            btnSave.FlatAppearance.BorderSize = 0;

            btnSave.Click += async (s, e) =>
            {
                if (cmbCust.SelectedIndex < 0) return;

                int custId = custMap[cmbCust.SelectedIndex].Id;
                string fbType = cmbType.SelectedItem?.ToString() ?? "General / Overall Experience";
                int rating = 5 - cmbRating.SelectedIndex;

                btnSave.Enabled = false;
                var (ok, msg) = await _api.CreateTenantFeedbackAsync(custId, null, rating, txtComments.Text.Trim(), fbType);
                btnSave.Enabled = true;

                if (ok)
                {
                    MessageBox.Show(dlg, msg, "Success", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    dlg.Close();
                }
                else
                {
                    MessageBox.Show(dlg, $"Error saving feedback: {msg}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            };

            pnl.Controls.AddRange(new Control[] { l1, cmbCust, lType, cmbType, l2, cmbRating, l3, txtComments, btnSave });
            dlg.Controls.Add(pnl);
            UIComponents.ShowScaledDialog(dlg, this);
        }

        // ==========================================
        // 7. CUSTOMER RECORDS & 360 PROFILES
        // ==========================================
        private async Task ShowCustomersAsync()
        {
            int navVer = ++_navVersion;
            _contentPanel.Controls.Clear();

            var btnAdd = new Button
            {
                Text = "+ Register New Customer",
                Size = new Size(190, 34),
                BackColor = UITheme.PrimaryBurgundy,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = UITheme.BoldSmallFont,
                Cursor = Cursors.Hand
            };
            btnAdd.FlatAppearance.BorderSize = 0;
            btnAdd.Click += async (s, e) =>
            {
                await ShowAddCustomerDialogAsync();
                await ShowCustomersAsync();
            };

            var topPanel = CreateHeaderPanel("Customer Records & History", "Search, view 360 profiles, vehicle details, and registration", btnAdd);
            _contentPanel.Controls.Add(topPanel);

            var filterBar = new Panel { Dock = DockStyle.Top, Height = 50, BackColor = UITheme.CardBg, Padding = new Padding(20, 10, 20, 10) };
            var lblSearch = new Label { Text = "Search Customer / Plate:", Location = new Point(20, 15), AutoSize = true, Font = UITheme.BoldBodyFont };
            var txtSearch = new TextBox { Location = new Point(190, 12), Size = new Size(250, 26), Font = UITheme.BodyFont };
            var lblStage = new Label { Text = "Lifecycle:", Location = new Point(455, 15), AutoSize = true, Font = UITheme.BoldSmallFont };
            var cmbStage = new ComboBox
            {
                Location = new Point(522, 12),
                Size = new Size(175, 26),
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = UITheme.BodyFont
            };
            cmbStage.Items.AddRange(new object[] { "All Stages", "New Customer", "First-Time Customer", "Returning Customer", "Loyal Customer", "Inactive / At-Risk", "Win-Back / Retention" });
            cmbStage.SelectedIndex = 0;
            var btnExportCust = new Button
            {
                Text = "Export PDF",
                Location = new Point(710, 9),
                Size = new Size(110, 32),
                BackColor = UITheme.SuccessGreen,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = UITheme.BoldSmallFont,
                Cursor = Cursors.Hand
            };
            btnExportCust.FlatAppearance.BorderSize = 0;
            var btnBulkEmail = UIComponents.CreateRoundedButton("✉ Send Bulk Email", UITheme.PrimaryBurgundy, Color.White, 155, 32);
            btnBulkEmail.Visible = _api.IsPremiumPlan;
            btnBulkEmail.Click += async (s, e) => await OperationalWorkflowViews.ShowBulkEmailCustomersDialogAsync(this, _api);
            filterBar.Controls.AddRange(new Control[] { lblSearch, txtSearch, lblStage, cmbStage, btnExportCust, btnBulkEmail });
            AddBottomDivider(filterBar);
            UIComponents.ApplyDynamicFilterLayout(filterBar);
            _contentPanel.Controls.Add(filterBar);

            var pnlBody = new Panel { Dock = DockStyle.Fill, BackColor = UITheme.CardBg, Padding = new Padding(20) };
            var grid = CreateBaseGrid();
            grid.Columns.Add("Code", "Customer Code");
            grid.Columns.Add("Name", "Customer Name");
            grid.Columns.Add("Phone", "Contact Number");
            grid.Columns.Add("Email", "Email Address");
            grid.Columns.Add("Vehicle", "Plate & Vehicle Info");
            grid.Columns.Add("Visits", "Paid Visits");
            grid.Columns.Add("Loyalty", "Lifecycle Stage");

            grid.Columns.Add(UIComponents.CreateRowMenuColumn("ColCustomerActions", "Actions"));

            grid.CellContentClick += (s, e) =>
            {
                if (e.RowIndex < 0 || e.ColumnIndex != grid.Columns["ColCustomerActions"]!.Index) return;
                var custId = (int?)grid.Rows[e.RowIndex].Tag;
                if (!custId.HasValue) return;
                var row = grid.Rows[e.RowIndex];
                string name = row.Cells["Name"].Value?.ToString() ?? "";
                string phone = row.Cells["Phone"].Value?.ToString() ?? "";
                string email = row.Cells["Email"].Value?.ToString() ?? "";
                string veh = row.Cells["Vehicle"].Value?.ToString() ?? "";

                UIComponents.ShowRowActionMenu(
                    grid,
                    e.RowIndex,
                    e.ColumnIndex,
                    ("👁 View Profile", () => this.BeginInvoke(async () => await ShowCustomerProfileDialogAsync(custId.Value)), UITheme.PrimaryBurgundy),
                    ("✏ Edit Customer", () => this.BeginInvoke(async () => { await ShowEditCustomerDialogAsync(custId.Value, name, phone, email, veh); await ShowCustomersAsync(); }), UITheme.PrimaryBurgundy),
                    ("-", () => { }, null),
                    ("📦 Archive Customer", () => this.BeginInvoke(async () =>
                    {
                        var confirm = MessageBox.Show(this, "Are you sure you want to archive this customer?\nHistorical bookings and feedback will be safely preserved.", "Confirm Archive", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                        if (confirm == DialogResult.Yes)
                        {
                            var (ok, msg) = await _api.ArchiveCustomerAsync(custId.Value);
                            if (ok)
                            {
                                MessageBox.Show(this, "Customer archived successfully.", "Archived", MessageBoxButtons.OK, MessageBoxIcon.Information);
                                await ShowCustomersAsync();
                            }
                            else
                            {
                                MessageBox.Show(this, $"Failed to archive: {msg}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                            }
                        }
                    }), Color.FromArgb(146, 64, 14)));
            };

            pnlBody.Controls.Add(grid);
            _contentPanel.Controls.Add(pnlBody);
            ArrangeContentPanels(topPanel, filterBar, pnlBody);

            async Task LoadCustomersAsync(string? q)
            {
                var data = await _api.GetTenantCustomersAsync(q);
                if (navVer != _navVersion || grid.IsDisposed || grid.Columns.Count == 0) return;
                string selectedStage = cmbStage.SelectedItem?.ToString() ?? "All Stages";
                grid.Rows.Clear();
                if (data.HasValue && data.Value.ValueKind == JsonValueKind.Array)
                {
                    foreach (var c in data.Value.EnumerateArray())
                    {
                        var id = c.GetProperty("customerId").GetInt32();
                        var code = c.TryGetProperty("customerCode", out var cc) ? cc.GetString() ?? "" : "";
                        var name = (c.TryGetProperty("customerName", out var cn) ? cn.GetString() : null)
                                ?? (c.TryGetProperty("fullName", out var fn) ? fn.GetString() : null)
                                ?? $"Customer #{id}";
                        var phone = c.TryGetProperty("contactNumber", out var cp) ? cp.GetString() ?? "" 
                                  : c.TryGetProperty("phoneNumber", out var pn) ? pn.GetString() ?? "" : "";
                        var email = c.TryGetProperty("emailAddress", out var em) ? em.GetString() ?? "" 
                                  : c.TryGetProperty("email", out var eml) ? eml.GetString() ?? "" : "";
                        var addr = c.TryGetProperty("address", out var ad) ? ad.GetString() ?? "" : "";
                        var visits = c.TryGetProperty("visitCount", out var vc) ? vc.GetInt32() : 0;
                        var stage = c.TryGetProperty("lifecycleStage", out var lcs)
                            ? lcs.GetString() ?? "New Customer"
                            : (c.TryGetProperty("loyaltyTier", out var lt) ? lt.GetString() ?? "New Customer" : "New Customer");

                        if (selectedStage != "All Stages" && !stage.Equals(selectedStage, StringComparison.OrdinalIgnoreCase)) continue;

                        var rIdx = grid.Rows.Add(code, name, phone, email, addr, visits.ToString(), stage);
                        var cRow = grid.Rows[rIdx];
                        if (stage == "Loyal Customer" || stage == "VIP") { cRow.Cells["Loyalty"].Style.ForeColor = UITheme.PrimaryBurgundy; cRow.Cells["Loyalty"].Style.Font = UITheme.BoldBodyFont; }
                        else if (stage == "Returning Customer" || stage == "Regular") { cRow.Cells["Loyalty"].Style.ForeColor = UITheme.SuccessGreen; cRow.Cells["Loyalty"].Style.Font = UITheme.BoldBodyFont; }
                        else if (stage == "First-Time Customer") { cRow.Cells["Loyalty"].Style.ForeColor = UITheme.InfoBlue; cRow.Cells["Loyalty"].Style.Font = UITheme.BoldBodyFont; }
                        else if (stage == "Inactive / At-Risk") { cRow.Cells["Loyalty"].Style.ForeColor = UITheme.WarningAmber; cRow.Cells["Loyalty"].Style.Font = UITheme.BoldBodyFont; }
                        else if (stage == "Win-Back / Retention") { cRow.Cells["Loyalty"].Style.ForeColor = UITheme.DangerRed; cRow.Cells["Loyalty"].Style.Font = UITheme.BoldBodyFont; }
                        else { cRow.Cells["Loyalty"].Style.ForeColor = UITheme.TextMuted; }
                        grid.Rows[rIdx].Tag = id;
                    }
                }
            }

            txtSearch.TextChanged += async (s, e) => await LoadCustomersAsync(txtSearch.Text.Trim());
            cmbStage.SelectedIndexChanged += async (s, e) => await LoadCustomersAsync(txtSearch.Text.Trim());
            await LoadCustomersAsync(null);
        }

        private async Task ShowCustomerProfileDialogAsync(int customerId)
        {
            var data = await _api.GetCustomerDetailsAsync(customerId);
            if (!data.HasValue)
            {
                MessageBox.Show(this, "Could not load customer profile details.", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            var root = data.Value;
            var cust = root.GetProperty("customer");
            string cName = (cust.TryGetProperty("customerName", out var cn) ? cn.GetString() : null)
                        ?? (cust.TryGetProperty("fullName", out var fn) ? fn.GetString() : null)
                        ?? "Customer Profile";

            var profSize = UIComponents.GetProportionalDialogSize(this, 0.72, 0.76, minW: 880, minH: 640, maxW: 1380, maxH: 940);
            using var dlg = new Form
            {
                Text = $"Customer Profile - {cName}",
                AutoScaleMode = AutoScaleMode.None,
                Size = profSize,
                MinimumSize = new Size(780, 560),
                StartPosition = FormStartPosition.CenterParent,
                BackColor = UITheme.LightBg
            };

            var tab = new TabControl { Dock = DockStyle.Fill, Font = UITheme.BoldBodyFont, Padding = new Point(14, 6) };

            // Tab 1: Profile & Vehicle Details
            var tabProfile = new TabPage("Personal & Vehicle");
            tabProfile.BackColor = Color.White;
            var pnlInfo = new Panel { Dock = DockStyle.Fill, Padding = new Padding(25), AutoScroll = true };

            void AddRow(string label, string val, int y)
            {
                var l = new Label { Text = label, Location = new Point(20, y), AutoSize = true, Font = UITheme.BoldBodyFont, ForeColor = UITheme.PrimaryBurgundy };
                var v = new Label { Text = val, Location = new Point(200, y), AutoSize = true, Font = UITheme.BodyFont, ForeColor = UITheme.TextDark };
                pnlInfo.Controls.AddRange(new Control[] { l, v });
            }

            AddRow("Customer Code:", cust.TryGetProperty("customerCode", out var cc) ? cc.GetString() ?? "" : "", 20);
            AddRow("Full Name:", cName, 55);
            AddRow("Phone Number:", cust.TryGetProperty("contactNumber", out var ph) ? ph.GetString() ?? "—" : "—", 90);
            AddRow("Email Address:", cust.TryGetProperty("emailAddress", out var em) ? em.GetString() ?? "—" : "—", 125);
            AddRow("Vehicle Info / Plate:", cust.TryGetProperty("address", out var ad) ? ad.GetString() ?? "-" : "-", 160);
            int vCount = root.TryGetProperty("visitCount", out var vcp) ? vcp.GetInt32() : 0;
            string lStage = root.TryGetProperty("lifecycleStage", out var lcs)
                ? lcs.GetString() ?? "New Customer"
                : (root.TryGetProperty("loyaltyTier", out var ltp) ? ltp.GetString() ?? "New Customer" : "New Customer");
            AddRow("Qualifying Paid Visits:", $"{vCount} wash(es)", 195);
            AddRow("Lifecycle Stage:", lStage, 230);

            tabProfile.Controls.Add(pnlInfo);
            tab.TabPages.Add(tabProfile);

            // Tab 2: Booking History
            var tabBookings = new TabPage("Booking History");
            var gridB = CreateBaseGrid();
            gridB.Columns.Add("Code", "Booking Ref");
            gridB.Columns.Add("Service", "Service");
            gridB.Columns.Add("Amount", "Amount");
            gridB.Columns.Add("Status", "Status");
            gridB.Columns.Add("Payment", "Payment");
            gridB.Columns.Add("Date", "Date");
            if (root.TryGetProperty("bookings", out var bArr))
            {
                foreach (var b in bArr.EnumerateArray())
                {
                    string rawPay = b.TryGetProperty("paymentStatus", out var ps) ? ps.GetString() ?? "Unpaid" : "Unpaid";
                    string payLabel = rawPay.Equals("Paid", StringComparison.OrdinalIgnoreCase) ? "Paid" : "Unpaid";
                    string bDateFmt = b.TryGetProperty("bookingDate", out var bd) && bd.ValueKind == JsonValueKind.String && bd.TryGetDateTime(out var bdVal)
                        ? bdVal.ToLocalTime().ToString("MMM dd, yyyy hh:mm tt")
                        : (b.TryGetProperty("bookingDate", out var bdRaw) ? bdRaw.GetString() ?? "" : "");
                    gridB.Rows.Add(
                        b.GetProperty("bookingCode").GetString() ?? "",
                        b.GetProperty("serviceName").GetString() ?? "",
                        $"₱{b.GetProperty("totalAmount").GetDecimal():N2}",
                        b.GetProperty("bookingStatus").GetString() ?? "",
                        payLabel,
                        bDateFmt
                    );
                }
            }
            tabBookings.Controls.Add(gridB);
            tab.TabPages.Add(tabBookings);

            // Tab 3: Activities & Follow-ups (Platinum CRM only)
            if (_api.HasModule("ActivitiesFollowUps"))
            {
                var tabAct = new TabPage("Activities & Follow-ups");
                var gridA = CreateBaseGrid();
                gridA.Columns.Add("Type", "Activity");
                gridA.Columns.Add("Subject", "Subject");
                gridA.Columns.Add("Status", "Status");
                gridA.Columns.Add("Due", "Due Date");
                if (root.TryGetProperty("activities", out var aArr))
                {
                    foreach (var a in aArr.EnumerateArray())
                    {
                        gridA.Rows.Add(
                            a.GetProperty("activityType").GetString() ?? "",
                            a.GetProperty("subject").GetString() ?? "",
                            a.GetProperty("status").GetString() ?? "",
                            a.TryGetProperty("dueDate", out var dd) ? dd.GetString() ?? "—" : "—"
                        );
                    }
                }
                tabAct.Controls.Add(gridA);
                tab.TabPages.Add(tabAct);
            }

            // Tab 4: Customer Feedback
            var tabFb = new TabPage("Customer Feedback");
            var gridF = CreateBaseGrid();
            gridF.Columns.Add("Rating", "Rating");
            gridF.Columns.Add("Comments", "Feedback Comments");
            gridF.Columns.Add("Date", "Submission Date");
            if (root.TryGetProperty("feedbacks", out var fArr))
            {
                foreach (var f in fArr.EnumerateArray())
                {
                    var r = f.GetProperty("rating").GetInt32();
                    gridF.Rows.Add(
                        $"{new string('★', r)} ({r}/5)",
                        f.TryGetProperty("comments", out var fc) ? fc.GetString() ?? "" : "",
                        f.TryGetProperty("createdAt", out var fcd) ? fcd.GetString() ?? "" : ""
                    );
                }
            }
            tabFb.Controls.Add(gridF);
            tab.TabPages.Add(tabFb);

            // Tab 5: Customer Referrals (Platinum CRM only)
            if (_api.HasModule("CustomerReferrals"))
            {
                var tabRef = new TabPage("Referrals");
                var gridR = CreateBaseGrid();
                gridR.Columns.Add("Friend", "Referred Friend");
                gridR.Columns.Add("Phone", "Friend Phone");
                gridR.Columns.Add("Reward", "Referrer Reward");
                gridR.Columns.Add("Status", "Status");
                gridR.Columns.Add("Date", "Date");
                if (root.TryGetProperty("referrals", out var rArr) && rArr.ValueKind == JsonValueKind.Array)
                {
                    foreach (var r in rArr.EnumerateArray())
                    {
                        gridR.Rows.Add(
                            r.TryGetProperty("referredCustomerName", out var rn) ? rn.GetString() ?? "" : "",
                            r.TryGetProperty("referredCustomerPhone", out var rp) ? rp.GetString() ?? "" : "",
                            r.TryGetProperty("rewardDescription", out var rw) ? rw.GetString() ?? "" : "",
                            r.TryGetProperty("status", out var rs) ? rs.GetString() ?? "" : "",
                            r.TryGetProperty("createdAt", out var rc) && rc.TryGetDateTime(out var rdt) ? rdt.ToString("MMM dd, yyyy") : ""
                        );
                    }
                }
                tabRef.Controls.Add(gridR);
                tab.TabPages.Add(tabRef);
            }

            dlg.Controls.Add(tab);
            dlg.ShowDialog(this);
        }

        private async Task ShowAddCustomerDialogAsync()
        {
            using var dlg = new Form
            {
                Text = "Register New Customer",
                Size = new Size(480, 420),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = UITheme.LightBg
            };

            var pnl = new Panel { Dock = DockStyle.Fill, Padding = new Padding(25), BackColor = UITheme.CardBg };
            int top = 15;

            void AddField(string label, out TextBox txt, string def = "", string placeholder = "")
            {
                var l = new Label { Text = label, Location = new Point(20, top), AutoSize = true, Font = UITheme.BoldBodyFont };
                top += 24;
                txt = new TextBox { Location = new Point(20, top), Size = new Size(420, 26), Font = UITheme.BodyFont, Text = def, PlaceholderText = placeholder };
                top += 36;
                pnl.Controls.AddRange(new Control[] { l, txt });
            }

            AddField("Customer Name *", out var tName);
            AddField("Contact Number *", out var tPhone, "09");
            AddField("Vehicle Plate & Model (Optional)", out var tVeh, "", "Optional — e.g. ABC-1234 (Toyota Vios Silver)");
            AddField("Email Address (Optional)", out var tEmail);

            var btnSave = new Button
            {
                Text = "Save Customer",
                Location = new Point(20, top + 10),
                Size = new Size(420, 40),
                BackColor = UITheme.PrimaryBurgundy,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = UITheme.BoldBodyFont,
                Cursor = Cursors.Hand
            };
            btnSave.FlatAppearance.BorderSize = 0;
            btnSave.Click += async (s, e) =>
            {
                if (string.IsNullOrWhiteSpace(tName.Text) || string.IsNullOrWhiteSpace(tPhone.Text))
                {
                    MessageBox.Show(dlg, "Please provide customer name and phone.", "Validation Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                var dupCheck = await _api.CheckCustomerDuplicateAsync(tPhone.Text.Trim(), tEmail.Text.Trim());
                if (dupCheck.HasValue && dupCheck.Value.TryGetProperty("hasDuplicate", out var hd) && hd.GetBoolean())
                {
                    var confirm = MessageBox.Show(dlg,
                        $"Warning: A customer with this phone number or email address already exists in {_api.CurrentUserCompanyName ?? "company"} records.\n\nDo you still wish to proceed with registering this customer profile?",
                        "Potential Duplicate Detected",
                        MessageBoxButtons.YesNo,
                        MessageBoxIcon.Warning);

                    if (confirm != DialogResult.Yes) return;
                }

                btnSave.Enabled = false;
                var (ok, msg) = await _api.CreateTenantCustomerAsync(tName.Text.Trim(), tPhone.Text.Trim(), tEmail.Text.Trim(), string.IsNullOrWhiteSpace(tVeh.Text) ? null : tVeh.Text.Trim());
                btnSave.Enabled = true;

                if (ok)
                {
                    MessageBox.Show(dlg, "Customer registered successfully!", "Success", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    dlg.Close();
                }
                else
                {
                    MessageBox.Show(dlg, $"Error registering customer: {msg}", "Registration Failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            };

            pnl.Controls.Add(btnSave);
            dlg.Controls.Add(pnl);
            UIComponents.ShowScaledDialog(dlg, this);
        }

        private async Task ShowEditCustomerDialogAsync(int customerId, string curName, string curPhone, string curEmail, string curVeh)
        {
            using var dlg = new Form
            {
                Text = $"Edit Customer Profile (ID #{customerId})",
                Size = new Size(480, 420),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = UITheme.LightBg
            };

            var pnl = new Panel { Dock = DockStyle.Fill, Padding = new Padding(25), BackColor = UITheme.CardBg };
            int top = 15;

            void AddField(string label, out TextBox txt, string def = "", string placeholder = "")
            {
                var l = new Label { Text = label, Location = new Point(20, top), AutoSize = true, Font = UITheme.BoldBodyFont };
                top += 24;
                txt = new TextBox { Location = new Point(20, top), Size = new Size(420, 26), Font = UITheme.BodyFont, Text = def, PlaceholderText = placeholder };
                top += 36;
                pnl.Controls.AddRange(new Control[] { l, txt });
            }

            AddField("Customer Name *", out var tName, curName);
            AddField("Contact Number *", out var tPhone, curPhone);
            AddField("Vehicle Plate & Model (Optional)", out var tVeh, curVeh == "-" ? "" : curVeh, "Optional — e.g. ABC-1234 (Toyota Vios Silver)");
            AddField("Email Address (Optional)", out var tEmail, curEmail);

            var btnSave = new Button
            {
                Text = "Save Changes",
                Location = new Point(20, top + 10),
                Size = new Size(420, 40),
                BackColor = UITheme.PrimaryBurgundy,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = UITheme.BoldBodyFont,
                Cursor = Cursors.Hand
            };
            btnSave.FlatAppearance.BorderSize = 0;
            btnSave.Click += async (s, e) =>
            {
                if (string.IsNullOrWhiteSpace(tName.Text) || string.IsNullOrWhiteSpace(tPhone.Text))
                {
                    MessageBox.Show(dlg, "Please provide customer name and phone.", "Validation Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                btnSave.Enabled = false;
                var (ok, msg) = await _api.UpdateCustomerAsync(customerId, tName.Text.Trim(), tPhone.Text.Trim(), tEmail.Text.Trim(), string.IsNullOrWhiteSpace(tVeh.Text) ? null : tVeh.Text.Trim());
                btnSave.Enabled = true;

                if (ok)
                {
                    MessageBox.Show(dlg, "Customer profile updated successfully!", "Success", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    dlg.Close();
                }
                else
                {
                    MessageBox.Show(dlg, $"Error updating customer: {msg}", "Update Failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            };

            pnl.Controls.Add(btnSave);
            dlg.Controls.Add(pnl);
            UIComponents.ShowScaledDialog(dlg, this);
        }

        // ==========================================
        // 8. MANAGE SERVICES (ACTIVATE / DEACTIVATE / EDIT / DELETE)
        // ==========================================
        private async Task ShowServicesAsync()
        {
            int navVer = ++_navVersion;
            _contentPanel.Controls.Clear();

            var btnAdd = new Button
            {
                Text = "+ Add Service Package",
                Size = new Size(180, 34),
                BackColor = UITheme.PrimaryBurgundy,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = UITheme.BoldSmallFont,
                Cursor = Cursors.Hand
            };
            btnAdd.FlatAppearance.BorderSize = 0;
            btnAdd.Click += async (s, e) =>
            {
                await ShowAddServiceDialogAsync();
                await ShowServicesAsync();
            };

            var topPanel = CreateHeaderPanel("Service Packages Catalog", "Carwash service offerings, descriptions, pricing, and active status", btnAdd);
            _contentPanel.Controls.Add(topPanel);

            var pnlBody = new Panel { Dock = DockStyle.Fill, BackColor = UITheme.CardBg, Padding = new Padding(20) };
            var grid = CreateBaseGrid();
            grid.Columns.Add("Id", "ID");
            grid.Columns["Id"]!.Visible = false;
            grid.Columns.Add("Code", "Service Code");
            grid.Columns.Add("Name", "Package Name");
            grid.Columns.Add("Description", "Description & Inclusions");
            grid.Columns.Add("Duration", "Duration");
            grid.Columns.Add("Price", "Price (PHP)");
            grid.Columns.Add("Status", "Status");

            grid.Columns["Description"]!.FillWeight = 170;
            grid.Columns["Duration"]!.FillWeight = 70;
            grid.Columns["Price"]!.FillWeight = 75;

            grid.Columns.Add(UIComponents.CreateRowMenuColumn("ColServiceActions", "Actions"));

            var services = await _api.GetTenantServicesAsync(includeInactive: false);
            if (navVer != _navVersion || IsDisposed || _contentPanel.IsDisposed || !_contentPanel.Controls.Contains(topPanel)) return;
            if (services.HasValue && services.Value.ValueKind == JsonValueKind.Array)
            {
                foreach (var s in services.Value.EnumerateArray())
                {
                    var id = s.GetProperty("serviceId").GetInt32();
                    var code = s.GetProperty("serviceCode").GetString() ?? "";
                    var name = s.GetProperty("serviceName").GetString() ?? "";
                    var desc = s.TryGetProperty("description", out var ds) ? ds.GetString() ?? "" : "";
                    var price = s.GetProperty("price").GetDecimal();
                    int durMins = s.TryGetProperty("durationMinutes", out var dm) && dm.ValueKind == JsonValueKind.Number && dm.GetInt32() > 0 ? dm.GetInt32() : 30;
                    bool isActive = !s.TryGetProperty("isActive", out var ia) || ia.GetBoolean();
                    if (!isActive) continue;

                    var idx = grid.Rows.Add(id, code, name, desc, $"{durMins} mins", $"₱{price:N2}", "Active");
                    var row = grid.Rows[idx];
                    row.Tag = id;
                    row.Cells["Status"].Style.ForeColor = UITheme.SuccessGreen;
                    row.Cells["Status"].Style.Font = UITheme.BoldBodyFont;
                }
            }

            grid.CellContentClick += (s, e) =>
            {
                if (e.RowIndex < 0 || e.ColumnIndex != grid.Columns["ColServiceActions"]!.Index) return;
                var row = grid.Rows[e.RowIndex];
                int id = Convert.ToInt32(row.Cells["Id"].Value);
                string sName = row.Cells["Name"].Value?.ToString() ?? "";
                string sDesc = row.Cells["Description"].Value?.ToString() ?? "";
                string sPriceStr = row.Cells["Price"].Value?.ToString()?.Replace("₱", "").Replace(",", "").Trim() ?? "0";
                decimal.TryParse(sPriceStr, out var sPrice);
                string sDurStr = row.Cells["Duration"].Value?.ToString()?.Replace("mins", "").Trim() ?? "30";
                int.TryParse(sDurStr, out var sDur);
                if (sDur <= 0) sDur = 30;

                UIComponents.ShowRowActionMenu(
                    grid,
                    e.RowIndex,
                    e.ColumnIndex,
                    ("✏ Edit Service", () => this.BeginInvoke(async () => { await ShowEditServiceDialogAsync(id, sName, sDesc, sPrice, sDur); await ShowServicesAsync(); }), UITheme.PrimaryBurgundy),
                    ("📦 Archive Service", () => this.BeginInvoke(async () =>
                    {
                        var confirm = MessageBox.Show(this,
                            $"Archive service '{sName}'?\n\nHistorical bookings will remain preserved. Only Admin can restore it from My Account > Archive Center.",
                            "Confirm Archive",
                            MessageBoxButtons.YesNo,
                            MessageBoxIcon.Warning);
                        if (confirm != DialogResult.Yes) return;

                        var (ok, msg) = await _api.DeleteTenantServiceAsync(id);
                        if (!ok)
                        {
                            MessageBox.Show(this, $"Failed to archive service: {msg}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                        }
                        await ShowServicesAsync();
                    }), Color.FromArgb(146, 64, 14)));
            };

            pnlBody.Controls.Add(grid);
            _contentPanel.Controls.Add(pnlBody);
            ArrangeContentPanels(topPanel, null, pnlBody);
        }

        private async Task ShowEditServiceDialogAsync(int serviceId, string curName, string curDesc, decimal curPrice, int curDurationMins = 30)
        {
            using var dlg = new Form
            {
                Text = $"Edit Service Package #{serviceId}",
                Size = new Size(480, 400),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = UITheme.LightBg
            };

            var pnl = new Panel { Dock = DockStyle.Fill, Padding = new Padding(25), BackColor = UITheme.CardBg };
            int top = 15;

            var l1 = new Label { Text = "Package Name *", Location = new Point(20, top), AutoSize = true, Font = UITheme.BoldBodyFont };
            top += 24;
            var tName = new TextBox { Location = new Point(20, top), Size = new Size(420, 26), Font = UITheme.BodyFont, Text = curName };
            top += 36;

            var l2 = new Label { Text = "Price (PHP) *", Location = new Point(20, top), AutoSize = true, Font = UITheme.BoldBodyFont };
            var lDur = new Label { Text = "Duration (mins, 15m steps) *", Location = new Point(235, top), AutoSize = true, Font = UITheme.BoldBodyFont };
            top += 24;
            var numPrice = new NumericUpDown { Location = new Point(20, top), Size = new Size(195, 26), Font = UITheme.BodyFont, Maximum = 50000, DecimalPlaces = 2, Value = curPrice };
            int initDur = Math.Clamp(((curDurationMins + 14) / 15) * 15, 15, 360);
            var numDur = new NumericUpDown { Location = new Point(235, top), Size = new Size(205, 26), Font = UITheme.BodyFont, Minimum = 15, Maximum = 360, Increment = 15, Value = initDur };
            top += 36;

            var l3 = new Label { Text = "Description & Inclusions", Location = new Point(20, top), AutoSize = true, Font = UITheme.BoldBodyFont, UseMnemonic = false };
            top += 24;
            var tDesc = new TextBox { Location = new Point(20, top), Size = new Size(420, 50), Font = UITheme.BodyFont, Multiline = true, Text = curDesc };
            top += 65;

            var btnSave = new Button
            {
                Text = "Update Service Package",
                Location = new Point(20, top),
                Size = new Size(420, 40),
                BackColor = UITheme.PrimaryBurgundy,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = UITheme.BoldBodyFont,
                Cursor = Cursors.Hand
            };
            btnSave.FlatAppearance.BorderSize = 0;
            btnSave.Click += async (s, e) =>
            {
                if (string.IsNullOrWhiteSpace(tName.Text)) return;
                btnSave.Enabled = false;
                var (ok, msg) = await _api.UpdateTenantServiceAsync(serviceId, tName.Text.Trim(), tDesc.Text.Trim(), numPrice.Value, (int)numDur.Value);
                btnSave.Enabled = true;

                if (ok)
                {
                    MessageBox.Show(dlg, "Service package updated successfully!", "Success", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    dlg.Close();
                }
                else
                {
                    MessageBox.Show(dlg, $"Error: {msg}", "Failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            };

            pnl.Controls.AddRange(new Control[] { l1, tName, l2, lDur, numPrice, numDur, l3, tDesc, btnSave });
            dlg.Controls.Add(pnl);
            UIComponents.ShowScaledDialog(dlg, this);
        }

        private async Task ShowAddServiceDialogAsync()
        {
            using var dlg = new Form
            {
                Text = "Add Carwash Service Package",
                Size = new Size(480, 400),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = UITheme.LightBg
            };

            var pnl = new Panel { Dock = DockStyle.Fill, Padding = new Padding(25), BackColor = UITheme.CardBg };
            int top = 15;

            var l1 = new Label { Text = "Package Name *", Location = new Point(20, top), AutoSize = true, Font = UITheme.BoldBodyFont };
            top += 24;
            var tName = new TextBox { Location = new Point(20, top), Size = new Size(420, 26), Font = UITheme.BodyFont };
            top += 36;

            var l2 = new Label { Text = "Price (PHP) *", Location = new Point(20, top), AutoSize = true, Font = UITheme.BoldBodyFont };
            var lDur = new Label { Text = "Duration (mins, 15m steps) *", Location = new Point(235, top), AutoSize = true, Font = UITheme.BoldBodyFont };
            top += 24;
            var numPrice = new NumericUpDown { Location = new Point(20, top), Size = new Size(195, 26), Font = UITheme.BodyFont, Maximum = 50000, DecimalPlaces = 2, Value = 300 };
            var numDur = new NumericUpDown { Location = new Point(235, top), Size = new Size(205, 26), Font = UITheme.BodyFont, Minimum = 15, Maximum = 360, Increment = 15, Value = 30 };
            top += 36;

            var l3 = new Label { Text = "Description & Inclusions", Location = new Point(20, top), AutoSize = true, Font = UITheme.BoldBodyFont, UseMnemonic = false };
            top += 24;
            var tDesc = new TextBox { Location = new Point(20, top), Size = new Size(420, 50), Font = UITheme.BodyFont, Multiline = true };
            top += 65;

            var btnSave = new Button
            {
                Text = "Create Service Package",
                Location = new Point(20, top),
                Size = new Size(420, 40),
                BackColor = UITheme.PrimaryBurgundy,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = UITheme.BoldBodyFont,
                Cursor = Cursors.Hand
            };
            btnSave.FlatAppearance.BorderSize = 0;
            btnSave.Click += async (s, e) =>
            {
                if (string.IsNullOrWhiteSpace(tName.Text)) return;
                btnSave.Enabled = false;
                var (ok, msg) = await _api.CreateTenantServiceAsync(tName.Text.Trim(), tDesc.Text.Trim(), numPrice.Value, (int)numDur.Value);
                btnSave.Enabled = true;

                if (ok)
                {
                    MessageBox.Show(dlg, "Service package created successfully!", "Success", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    dlg.Close();
                }
                else
                {
                    MessageBox.Show(dlg, $"Error: {msg}", "Failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            };

            pnl.Controls.AddRange(new Control[] { l1, tName, l2, lDur, numPrice, numDur, l3, tDesc, btnSave });
            dlg.Controls.Add(pnl);
            UIComponents.ShowScaledDialog(dlg, this);
        }

        // ==========================================
        // 9. MY ACCOUNT SETTINGS
        // ==========================================
        private async Task ShowMyAccountAsync()
        {
            UIComponents.BuildMyAccountView(
                this,
                _contentPanel,
                _api,
                "My Account Settings",
                "Manager Profile, credential security, and shift management identity",
                "Operations Manager",
                _api.IsPremiumPlan
                    ? "Manage bookings, leads, promos, CRM operations & all ★ Premium CRM Perks."
                    : "Manage bookings, leads, promos, follow-ups, referrals, and customer feedback.");
            await Task.CompletedTask;
        }

        private async Task HandleLogoutAsync()
        {
            var confirm = MessageBox.Show(this, $"Are you sure you want to log out from {_api.CurrentUserCompanyName ?? "your"} Operations Manager console?", "Confirm Sign Out", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (confirm == DialogResult.Yes)
            {
                await _api.LogoutAsync();
                Close();
            }
        }
    }
}
