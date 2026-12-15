using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using Carwash.Desktop.Forms.Subscriptions;
using Carwash.Desktop.Models;
using Carwash.Desktop.Services;
using Carwash.Desktop.UI;

namespace Carwash.Desktop.Views
{
    [System.ComponentModel.DesignerCategory("Code")]
    public class SubscriptionsView : UserControl
    {
        private readonly ApiClient _api;

        // Navigation Tabs (4 Active Sections)
        private TabControl _tabMain = null!;
        private TabPage _tabPlans = null!;
        private TabPage _tabTenantSubs = null!;
        private TabPage _tabPayments = null!;
        private TabPage _tabHistory = null!;

        // 2. Plans Controls (3-Card Pricing Showcase with Monthly / Yearly Toggle)
        private Panel _plansStage = null!;
        private TableLayoutPanel _plansCardGrid = null!;
        private Button _btnToggleMonthly = null!;
        private Button _btnToggleYearly = null!;
        private bool _isYearlyBilling = false;
        private List<SubscriptionPlanDto> _plansList = new();

        // 3. Tenant Subscriptions Controls
        private TextBox _txtSearchSubs = null!;
        private ComboBox _cmbPlanFilter = null!;
        private ComboBox _cmbSubStatusFilter = null!;
        private ComboBox _cmbExpirationFilter = null!;
        private DataGridView _gridSubs = null!;
        private List<TenantSubscriptionDto> _subsList = new();

        // 4. Payment Records Controls
        private TextBox _txtSearchPayments = null!;
        private ComboBox _cmbPaymentStatusFilter = null!;
        private DataGridView _gridPayments = null!;
        private List<SubscriptionPaymentDto> _paymentsList = new();

        // 5. Subscription History Controls
        private TextBox _txtSearchHistory = null!;
        private DataGridView _gridHistory = null!;
        private List<SubscriptionAuditHistoryDto> _historyList = new();

        public SubscriptionsView(ApiClient api)
        {
            _api = api;
            InitializeLayout();
        }

        private void InitializeLayout()
        {
            Dock = DockStyle.Fill;
            BackColor = UITheme.SurfaceBg;
            UIComponents.EnableDoubleBuffering(this);

            // =====================================================================
            // Top Title Bar
            // =====================================================================
            var pnlTop = UIComponents.CreatePageHeader(
                "Subscription Management",
                "Manage subscription plans, tenant subscriptions, payment ledger, expiration dates, and audit history",
                "💳");

            // =====================================================================
            // Main TabControl: 4 Active Sections
            // =====================================================================
            _tabMain = new TabControl
            {
                Dock = DockStyle.Fill,
                Font = UITheme.BoldSmallFont,
                Padding = new Point(16, 8)
            };

            _tabPlans = new TabPage("Subscription Plans");
            _tabTenantSubs = new TabPage("Tenant Subscriptions");
            _tabPayments = new TabPage("Payment Records");
            _tabHistory = new TabPage("Subscription History");

            _tabMain.TabPages.Clear();
            _tabMain.TabPages.Add(_tabPlans);
            _tabMain.TabPages.Add(_tabTenantSubs);
            _tabMain.TabPages.Add(_tabPayments);
            _tabMain.TabPages.Add(_tabHistory);

            _tabMain.SelectedIndexChanged += async (s, e) => await OnTabChangedAsync();

            BuildPlansTab();
            BuildTenantSubsTab();
            BuildPaymentsTab();
            BuildHistoryTab();

            // Use TableLayoutPanel to guarantee 100% zero overlap between top header and tab control
            var tlpMain = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                RowCount = 2,
                ColumnCount = 1,
                BackColor = UITheme.SurfaceBg,
                Margin = new Padding(0),
                Padding = new Padding(0)
            };
            tlpMain.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            tlpMain.RowStyles.Add(new RowStyle(SizeType.Absolute, 76f));
            tlpMain.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            pnlTop.Margin = new Padding(0);
            pnlTop.Dock = DockStyle.Fill;
            tlpMain.Controls.Add(pnlTop, 0, 0);

            var pnlTabsHost = new Panel { Dock = DockStyle.Fill, BackColor = UITheme.SurfaceBg, Padding = new Padding(18, 12, 18, 18) };
            _tabMain.Margin = new Padding(0);
            _tabMain.Dock = DockStyle.Fill;
            pnlTabsHost.Controls.Add(_tabMain);
            tlpMain.Controls.Add(pnlTabsHost, 0, 1);

            Controls.Add(tlpMain);

            Load += async (s, e) => await LoadAllAsync();
        }

        protected override async void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if (Visible)
            {
                await LoadAllAsync();
            }
        }

        public async Task LoadAllAsync()
        {
            await LoadPlansAsync();
            await LoadTenantSubsAsync();
            await LoadPaymentsAsync();
            await LoadHistoryAsync();
        }

        private async Task OnTabChangedAsync()
        {
            switch (_tabMain.SelectedIndex)
            {
                case 0: await LoadPlansAsync(); break;
                case 1: await LoadTenantSubsAsync(); break;
                case 2: await LoadPaymentsAsync(); break;
                case 3: await LoadHistoryAsync(); break;
            }
        }

        // =====================================================================
        // SECTION 2: SUBSCRIPTION PLANS (3-Card Showcase + Monthly / Yearly)
        // =====================================================================
        private void BuildPlansTab()
        {
            Color stageBg = Color.FromArgb(18, 10, 13);
            _tabPlans.BackColor = stageBg;

            // Slim Admin Utility Bar
            var pnlToolbar = new Panel
            {
                Dock = DockStyle.Top,
                Height = 54,
                BackColor = Color.FromArgb(28, 15, 19),
                Padding = new Padding(20, 9, 20, 9)
            };
            pnlToolbar.Controls.Add(new Panel { Dock = DockStyle.Bottom, Height = 1, BackColor = Color.FromArgb(62, 34, 42) });

            var lblBarNote = new Label
            {
                Text = "Manage Carwash CRM Subscription Tiers & Annual Savings",
                Font = UITheme.BoldSmallFont,
                ForeColor = Color.FromArgb(225, 205, 210),
                AutoSize = true,
                UseMnemonic = false
            };

            var btnNewPlan = UIComponents.CreateRoundedButton("+ New Plan", UITheme.PrimaryBurgundy, Color.White, 128, 34);
            btnNewPlan.Click += (s, e) => OpenPlanDialog(null);

            var btnRefresh = UIComponents.CreateRoundedButton("↻ Refresh", Color.FromArgb(55, 32, 39), Color.White, 112, 34);
            btnRefresh.Click += async (s, e) => await LoadPlansAsync();

            bool layoutingUtility = false;
            void LayoutUtilityBar()
            {
                if (layoutingUtility || pnlToolbar.IsDisposed) return;
                layoutingUtility = true;
                try
                {
                    float scale = pnlToolbar.DeviceDpi / 96f;
                    int padX = (int)Math.Ceiling(20 * scale);
                    int gap = (int)Math.Ceiling(10 * scale);
                    int btnH = Math.Max(btnNewPlan.Height, btnRefresh.Height);
                    int targetH = Math.Max((int)Math.Ceiling(56 * scale), btnH + (int)Math.Ceiling(20 * scale));
                    if (pnlToolbar.Height != targetH) pnlToolbar.Height = targetH;

                    int innerH = pnlToolbar.ClientSize.Height - 1;
                    int right = pnlToolbar.ClientSize.Width - padX;
                    int btnY = Math.Max(6, (innerH - btnH) / 2);

                    btnRefresh.Location = new Point(Math.Max(340, right - btnRefresh.Width), btnY);
                    btnNewPlan.Location = new Point(Math.Max(210, btnRefresh.Left - btnNewPlan.Width - gap), btnY);
                    lblBarNote.Location = new Point(padX, Math.Max(6, (innerH - lblBarNote.Height) / 2));
                }
                finally
                {
                    layoutingUtility = false;
                }
            }
            pnlToolbar.HandleCreated += (_, _) => LayoutUtilityBar();
            pnlToolbar.Resize += (_, _) => LayoutUtilityBar();
            pnlToolbar.DpiChangedAfterParent += (_, _) => LayoutUtilityBar();
            btnNewPlan.SizeChanged += (_, _) => LayoutUtilityBar();
            btnRefresh.SizeChanged += (_, _) => LayoutUtilityBar();
            pnlToolbar.Controls.AddRange(new Control[] { lblBarNote, btnNewPlan, btnRefresh });
            LayoutUtilityBar();

            // Main Dark Obsidian-Burgundy Pricing Stage
            _plansStage = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = stageBg,
                AutoScroll = true,
                Padding = new Padding(28, 22, 28, 28)
            };
            UIComponents.EnableDoubleBuffering(_plansStage);

            // Hero Title & Subtitle
            var lblHero = new Label
            {
                Text = "PICK THE PLAN THAT FITS YOUR CAR WASH",
                Font = new Font("Segoe UI", 20f, FontStyle.Bold),
                ForeColor = Color.White,
                AutoSize = false,
                Height = 40,
                TextAlign = ContentAlignment.MiddleCenter
            };

            var lblHeroSub = new Label
            {
                Text = "Switch plans or branch limits anytime. Save 2 months (16.7% off) when billed yearly.",
                Font = UITheme.BodyFont,
                ForeColor = Color.FromArgb(182, 162, 168),
                AutoSize = false,
                Height = 24,
                TextAlign = ContentAlignment.MiddleCenter
            };

            // Centered Monthly / Yearly Segmented Pill Toggle
            var pnlToggleWrap = new Panel
            {
                Size = new Size(344, 46),
                BackColor = Color.FromArgb(30, 17, 21)
            };
            pnlToggleWrap.Paint += (_, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                var r = new Rectangle(0, 0, pnlToggleWrap.Width - 1, pnlToggleWrap.Height - 1);
                using var path = UIComponents.GetRoundedRect(r, 22);
                using var br = new SolidBrush(Color.FromArgb(30, 17, 21));
                e.Graphics.FillPath(br, path);
                using var pen = new Pen(Color.FromArgb(72, 42, 50), 1.2f);
                e.Graphics.DrawPath(pen, path);
            };

            _btnToggleMonthly = new Button
            {
                Text = "Monthly",
                Location = new Point(5, 5),
                Size = new Size(126, 36),
                FlatStyle = FlatStyle.Flat,
                Font = UITheme.BoldSmallFont,
                Cursor = Cursors.Hand,
                UseMnemonic = false
            };
            _btnToggleMonthly.FlatAppearance.BorderSize = 0;

            _btnToggleYearly = new Button
            {
                Text = "Yearly  •  Save 2 months",
                Location = new Point(135, 5),
                Size = new Size(204, 36),
                FlatStyle = FlatStyle.Flat,
                Font = UITheme.BoldSmallFont,
                Cursor = Cursors.Hand,
                UseMnemonic = false
            };
            _btnToggleYearly.FlatAppearance.BorderSize = 0;

            void PaintPillButton(Button btn, PaintEventArgs e, bool active, bool showGreenSavings)
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                e.Graphics.Clear(Color.FromArgb(30, 17, 21));
                var r = new Rectangle(0, 0, btn.Width - 1, btn.Height - 1);
                if (active)
                {
                    using var path = UIComponents.GetRoundedRect(r, 17);
                    using var br = new SolidBrush(Color.FromArgb(205, 22, 42));
                    e.Graphics.FillPath(br, path);
                }

                if (showGreenSavings)
                {
                    string mainTxt = "Yearly ";
                    string saveTxt = "Save 2 months";
                    var szMain = TextRenderer.MeasureText(e.Graphics, mainTxt, btn.Font);
                    var szSave = TextRenderer.MeasureText(e.Graphics, saveTxt, UITheme.BadgeFont);
                    int totalW = szMain.Width + szSave.Width - 6;
                    int startX = Math.Max(8, (btn.Width - totalW) / 2);
                    TextRenderer.DrawText(e.Graphics, mainTxt, btn.Font, new Rectangle(startX, 0, szMain.Width, btn.Height),
                        Color.White, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                    TextRenderer.DrawText(e.Graphics, saveTxt, UITheme.BadgeFont, new Rectangle(startX + szMain.Width - 6, 0, szSave.Width + 6, btn.Height),
                        active ? Color.FromArgb(187, 247, 208) : Color.FromArgb(74, 222, 128),
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                }
                else
                {
                    TextRenderer.DrawText(e.Graphics, btn.Text, btn.Font, r,
                        active ? Color.White : Color.FromArgb(215, 198, 202),
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                }
            }

            _btnToggleMonthly.Paint += (_, e) => PaintPillButton(_btnToggleMonthly, e, !_isYearlyBilling, false);
            _btnToggleYearly.Paint += (_, e) => PaintPillButton(_btnToggleYearly, e, _isYearlyBilling, true);

            _btnToggleMonthly.Click += (_, _) =>
            {
                if (!_isYearlyBilling) return;
                _isYearlyBilling = false;
                _btnToggleMonthly.Invalidate();
                _btnToggleYearly.Invalidate();
                RenderPlanCards();
            };
            _btnToggleYearly.Click += (_, _) =>
            {
                if (_isYearlyBilling) return;
                _isYearlyBilling = true;
                _btnToggleMonthly.Invalidate();
                _btnToggleYearly.Invalidate();
                RenderPlanCards();
            };

            pnlToggleWrap.Controls.AddRange(new Control[] { _btnToggleMonthly, _btnToggleYearly });

            // 3-Column Card Grid
            _plansCardGrid = new TableLayoutPanel
            {
                ColumnCount = 3,
                RowCount = 1,
                BackColor = Color.Transparent,
                Margin = Padding.Empty,
                Padding = Padding.Empty
            };
            _plansCardGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33f));
            _plansCardGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33f));
            _plansCardGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.34f));
            _plansCardGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            var lblFooterNote = new Label
            {
                Text = "Prices in Philippine Peso (₱). Yearly billing saves 2 months (16.7% off) and is charged once per year.",
                Font = UITheme.SmallFont,
                ForeColor = Color.FromArgb(156, 138, 144),
                AutoSize = false,
                Height = 24,
                TextAlign = ContentAlignment.MiddleCenter
            };

            void LayoutPlansStage()
            {
                if (_plansStage.IsDisposed) return;
                float scale = _plansStage.DeviceDpi / 96f;
                int padX = (int)Math.Ceiling(28 * scale);
                int availW = Math.Max(820, _plansStage.ClientSize.Width - padX * 2);
                int stageW = Math.Min((int)Math.Ceiling(1280 * scale), availW);
                int startX = Math.Max(padX, (_plansStage.ClientSize.Width - stageW) / 2);

                int heroH = Math.Max((int)Math.Ceiling(42 * scale), TextRenderer.MeasureText(lblHero.Text, lblHero.Font).Height + (int)Math.Ceiling(10 * scale));
                int subH = Math.Max((int)Math.Ceiling(26 * scale), TextRenderer.MeasureText(lblHeroSub.Text, lblHeroSub.Font).Height + (int)Math.Ceiling(8 * scale));
                int footH = Math.Max((int)Math.Ceiling(26 * scale), TextRenderer.MeasureText(lblFooterNote.Text, lblFooterNote.Font).Height + (int)Math.Ceiling(8 * scale));

                lblHero.Location = new Point(startX, (int)Math.Ceiling(12 * scale));
                lblHero.Size = new Size(stageW, heroH);

                lblHeroSub.Location = new Point(startX, lblHero.Bottom + (int)Math.Ceiling(2 * scale));
                lblHeroSub.Size = new Size(stageW, subH);

                int toggleH = Math.Max(46, (int)Math.Ceiling(44 * scale));
                int mW = Math.Max(118, TextRenderer.MeasureText("Monthly", _btnToggleMonthly.Font).Width + (int)Math.Ceiling(42 * scale));
                int yW = Math.Max(195, TextRenderer.MeasureText("Yearly Save 2 months", _btnToggleYearly.Font).Width + (int)Math.Ceiling(44 * scale));
                int padT = Math.Max(5, (int)Math.Ceiling(4 * scale));
                pnlToggleWrap.Size = new Size(mW + yW + padT * 3, toggleH);
                _btnToggleMonthly.Location = new Point(padT, padT);
                _btnToggleMonthly.Size = new Size(mW, toggleH - padT * 2);
                _btnToggleYearly.Location = new Point(_btnToggleMonthly.Right + padT, padT);
                _btnToggleYearly.Size = new Size(yW, toggleH - padT * 2);
                pnlToggleWrap.Location = new Point(startX + (stageW - pnlToggleWrap.Width) / 2, lblHeroSub.Bottom + (int)Math.Ceiling(12 * scale));

                int cardTop = pnlToggleWrap.Bottom + (int)Math.Ceiling(20 * scale);
                int minCardH = (int)Math.Ceiling(610 * scale);
                int cardH = Math.Max(minCardH, _plansStage.ClientSize.Height - cardTop - footH - (int)Math.Ceiling(28 * scale));
                _plansCardGrid.Location = new Point(startX, cardTop);
                _plansCardGrid.Size = new Size(stageW, cardH);

                lblFooterNote.Location = new Point(startX, _plansCardGrid.Bottom + (int)Math.Ceiling(10 * scale));
                lblFooterNote.Size = new Size(stageW, footH);
            }

            _plansStage.Controls.AddRange(new Control[] { lblHero, lblHeroSub, pnlToggleWrap, _plansCardGrid, lblFooterNote });
            _plansStage.Resize += (_, _) => LayoutPlansStage();
            _plansStage.Layout += (_, _) => LayoutPlansStage();
            LayoutPlansStage();

            _tabPlans.Controls.Add(_plansStage);
            _tabPlans.Controls.Add(pnlToolbar);
            _plansStage.BringToFront();
        }

        private async Task LoadPlansAsync()
        {
            _plansList = await _api.GetSubscriptionPlansAsync();
            RenderPlanCards();
        }

        private void RenderPlanCards()
        {
            if (_plansCardGrid == null || _plansCardGrid.IsDisposed) return;
            _plansCardGrid.SuspendLayout();
            _plansCardGrid.Controls.Clear();

            var ordered = _plansList
                .OrderBy(p => p.Code.Equals("BASIC", StringComparison.OrdinalIgnoreCase) ? 0
                            : p.Code.Equals("PLATINUM", StringComparison.OrdinalIgnoreCase) ? 1
                            : p.Code.Equals("GOLD", StringComparison.OrdinalIgnoreCase) ? 2 : 3)
                .ThenBy(p => p.PriceMonthly)
                .ToList();

            int colCount = Math.Max(1, Math.Min(3, ordered.Count));
            _plansCardGrid.ColumnCount = colCount;
            _plansCardGrid.ColumnStyles.Clear();
            for (int c = 0; c < colCount; c++)
                _plansCardGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / colCount));

            for (int i = 0; i < ordered.Count && i < 3; i++)
            {
                var card = BuildSubscriptionPlanCard(ordered[i]);
                _plansCardGrid.Controls.Add(card, i, 0);
            }

            _plansCardGrid.ResumeLayout(true);
        }

        private Panel BuildSubscriptionPlanCard(SubscriptionPlanDto plan)
        {
            bool isGold = plan.Code.Contains("GOLD", StringComparison.OrdinalIgnoreCase) || plan.Name.Contains("Gold", StringComparison.OrdinalIgnoreCase);
            bool isPlatinum = plan.Code.Contains("PLATINUM", StringComparison.OrdinalIgnoreCase) || plan.Name.Contains("Platinum", StringComparison.OrdinalIgnoreCase);

            Color cardBg = Color.FromArgb(26, 15, 19);
            Color borderCol = isGold
                ? Color.FromArgb(212, 175, 55)
                : (isPlatinum ? Color.FromArgb(185, 32, 52) : Color.FromArgb(64, 38, 46));
            Color hdrStart = isGold
                ? Color.FromArgb(148, 112, 24)
                : (isPlatinum ? Color.FromArgb(175, 18, 36) : Color.FromArgb(48, 22, 29));
            Color hdrEnd = isGold
                ? Color.FromArgb(56, 42, 12)
                : (isPlatinum ? Color.FromArgb(88, 14, 24) : Color.FromArgb(28, 15, 19));

            var card = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = cardBg,
                Margin = new Padding(10, 4, 10, 4),
                Padding = new Padding(2)
            };
            UIComponents.EnableDoubleBuffering(card);
            card.Paint += (_, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                var r = new Rectangle(0, 0, card.Width - 1, card.Height - 1);
                using var path = UIComponents.GetRoundedRect(r, 12);
                using var br = new SolidBrush(cardBg);
                e.Graphics.FillPath(br, path);
                using var pen = new Pen(borderCol, isGold || isPlatinum ? 2f : 1.2f);
                e.Graphics.DrawPath(pen, path);
            };

            // Top Gradient Header Banner
            var pnlBanner = new Panel
            {
                Dock = DockStyle.Top,
                Height = 98,
                Padding = new Padding(18, 14, 18, 12)
            };
            pnlBanner.Paint += (_, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                var r = new Rectangle(0, 0, pnlBanner.Width, pnlBanner.Height);
                using var grad = new LinearGradientBrush(r, hdrStart, hdrEnd, LinearGradientMode.Vertical);
                e.Graphics.FillRectangle(grad, r);
            };

            var lblCode = new Label
            {
                Text = plan.Code.ToUpperInvariant(),
                Font = UITheme.BadgeFont,
                ForeColor = isGold ? Color.FromArgb(254, 243, 199) : Color.FromArgb(235, 200, 208),
                BackColor = Color.Transparent,
                AutoSize = true,
                UseMnemonic = false
            };

            var lblPlanName = new Label
            {
                Text = plan.Name.ToUpperInvariant(),
                Font = new Font("Segoe UI", 13.5f, FontStyle.Bold),
                ForeColor = Color.White,
                BackColor = Color.Transparent,
                AutoSize = false,
                AutoEllipsis = false,
                UseMnemonic = false
            };

            string? badgeText = isGold ? "★ ENTERPRISE" : (isPlatinum ? "Most Popular" : (plan.IsActive ? "Starter" : "Inactive"));
            var lblPill = new Label
            {
                Text = badgeText,
                Font = UITheme.BadgeFont,
                BackColor = isGold ? UITheme.GoldAccent : (isPlatinum ? Color.White : Color.FromArgb(62, 34, 42)),
                ForeColor = isGold ? Color.FromArgb(35, 22, 4) : (isPlatinum ? UITheme.PrimaryBurgundy : Color.White),
                AutoSize = true,
                Padding = new Padding(9, 4, 9, 4),
                UseMnemonic = false
            };
            bool layoutingBanner = false;
            void LayoutBanner()
            {
                if (layoutingBanner || pnlBanner.IsDisposed) return;
                layoutingBanner = true;
                try
                {
                    float scale = pnlBanner.DeviceDpi / 96f;
                    int padX = (int)Math.Ceiling(18 * scale);
                    int padTop = (int)Math.Ceiling(14 * scale);
                    lblCode.Location = new Point(padX, padTop);
                    lblPill.Location = new Point(Math.Max(lblCode.Right + 8, pnlBanner.ClientSize.Width - lblPill.Width - padX), padTop - 2);

                    int nameW = Math.Max(180, pnlBanner.ClientSize.Width - padX * 2);
                    int nameTop = Math.Max(lblCode.Bottom, lblPill.Bottom) + (int)Math.Ceiling(6 * scale);
                    var measured = TextRenderer.MeasureText(lblPlanName.Text, lblPlanName.Font, new Size(nameW, int.MaxValue), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
                    int nameH = Math.Max((int)Math.Ceiling(30 * scale), measured.Height + (int)Math.Ceiling(6 * scale));
                    lblPlanName.Location = new Point(padX, nameTop);
                    lblPlanName.Size = new Size(nameW, nameH);

                    int targetH = Math.Max((int)Math.Ceiling(94 * scale), lblPlanName.Bottom + (int)Math.Ceiling(14 * scale));
                    if (pnlBanner.Height != targetH) pnlBanner.Height = targetH;
                }
                finally
                {
                    layoutingBanner = false;
                }
            }
            pnlBanner.HandleCreated += (_, _) => LayoutBanner();
            pnlBanner.Resize += (_, _) => LayoutBanner();
            pnlBanner.DpiChangedAfterParent += (_, _) => LayoutBanner();
            pnlBanner.Controls.AddRange(new Control[] { lblCode, lblPlanName, lblPill });
            LayoutBanner();

            // Body Content
            var pnlBody = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = cardBg,
                Padding = new Padding(20, 14, 20, 12),
                AutoScroll = true
            };

            decimal annualFull = plan.PriceMonthly * 12m;
            decimal yearlyPrice = plan.PriceYearly > 0 ? plan.PriceYearly : plan.PriceMonthly * 10m;
            decimal savings = Math.Max(0m, annualFull - yearlyPrice);
            decimal displayPrice = _isYearlyBilling ? yearlyPrice : plan.PriceMonthly;
            string periodSuffix = _isYearlyBilling ? "/ year" : "/ month";

            var lblPrice = new Label
            {
                Text = $"₱{displayPrice:N0}",
                Font = new Font("Segoe UI", 23f, FontStyle.Bold),
                ForeColor = Color.White,
                AutoSize = true,
                UseMnemonic = false
            };

            var lblPeriod = new Label
            {
                Text = periodSuffix,
                Font = UITheme.BodyFont,
                ForeColor = Color.FromArgb(182, 164, 170),
                AutoSize = true,
                UseMnemonic = false
            };

            var lblSavings = new Label
            {
                Text = _isYearlyBilling && savings > 0
                    ? $"Save ₱{savings:N0}/yr (2 months free • ₱{(yearlyPrice / 12m):N0}/mo)"
                    : $"Or ₱{yearlyPrice:N0}/year (Save ₱{savings:N0})",
                Font = UITheme.BoldSmallFont,
                ForeColor = _isYearlyBilling ? Color.FromArgb(74, 222, 128) : Color.FromArgb(176, 156, 162),
                AutoSize = false,
                AutoEllipsis = true,
                UseMnemonic = false
            };

            var div1 = new Panel { Height = 1, BackColor = Color.FromArgb(58, 34, 42) };
            var lblBrKey = new Label { Text = "Branches", Font = UITheme.SmallFont, ForeColor = Color.FromArgb(176, 156, 162), AutoSize = true, UseMnemonic = false };
            var lblBrVal = new Label { Text = $"{plan.MaxBranches} branch{(plan.MaxBranches > 1 ? "es" : "")}", Font = UITheme.BoldSmallFont, ForeColor = Color.White, AutoSize = true, UseMnemonic = false };

            var div2 = new Panel { Height = 1, BackColor = Color.FromArgb(58, 34, 42) };
            var lblBillKey = new Label { Text = "Billing", Font = UITheme.SmallFont, ForeColor = Color.FromArgb(176, 156, 162), AutoSize = true, UseMnemonic = false };
            var lblBillVal = new Label { Text = _isYearlyBilling ? "Yearly (Save 2 months)" : "Monthly or yearly", Font = UITheme.BoldSmallFont, ForeColor = Color.White, AutoSize = true, UseMnemonic = false };

            var div3 = new Panel { Height = 1, BackColor = Color.FromArgb(58, 34, 42) };

            pnlBody.Controls.AddRange(new Control[] { lblPrice, lblPeriod, lblSavings, div1, lblBrKey, lblBrVal, div2, lblBillKey, lblBillVal, div3 });

            var features = plan.IncludedModules != null && plan.IncludedModules.Count > 0
                ? plan.IncludedModules
                : new List<string> { "Dashboard", "Bookings & Wash Queue", "Service Packages", "Customer Records" };

            var featureLabels = new List<Label>();
            foreach (var mod in features)
            {
                var fl = new Label
                {
                    Text = $"✓   {mod}",
                    Font = UITheme.SmallFont,
                    ForeColor = Color.FromArgb(232, 220, 224),
                    AutoSize = false,
                    AutoEllipsis = true,
                    UseMnemonic = false
                };
                pnlBody.Controls.Add(fl);
                featureLabels.Add(fl);
            }

            bool layoutingBody = false;
            void LayoutCardBody()
            {
                if (layoutingBody || pnlBody.IsDisposed) return;
                layoutingBody = true;
                try
                {
                    float scale = pnlBody.DeviceDpi / 96f;
                    int padX = (int)Math.Ceiling(20 * scale);
                    int innerW = Math.Max(180, pnlBody.ClientSize.Width - padX * 2);
                    int y = (int)Math.Ceiling(14 * scale);

                    lblPrice.Location = new Point(padX, y);
                    lblPeriod.Location = new Point(lblPrice.Right + (int)Math.Ceiling(6 * scale), lblPrice.Bottom - lblPeriod.Height - (int)Math.Ceiling(6 * scale));

                    y = lblPrice.Bottom + (int)Math.Ceiling(4 * scale);
                    int savH = Math.Max((int)Math.Ceiling(22 * scale), TextRenderer.MeasureText(lblSavings.Text, lblSavings.Font).Height + (int)Math.Ceiling(4 * scale));
                    lblSavings.Location = new Point(padX, y);
                    lblSavings.Size = new Size(innerW, savH);

                    y = lblSavings.Bottom + (int)Math.Ceiling(12 * scale);
                    div1.Location = new Point(padX, y);
                    div1.Width = innerW;

                    y = div1.Bottom + (int)Math.Ceiling(10 * scale);
                    lblBrKey.Location = new Point(padX, y);
                    lblBrVal.Location = new Point(padX + Math.Max(lblBrKey.Width + 8, innerW - lblBrVal.Width), y);

                    y = Math.Max(lblBrKey.Bottom, lblBrVal.Bottom) + (int)Math.Ceiling(10 * scale);
                    div2.Location = new Point(padX, y);
                    div2.Width = innerW;

                    y = div2.Bottom + (int)Math.Ceiling(10 * scale);
                    lblBillKey.Location = new Point(padX, y);
                    lblBillVal.Location = new Point(padX + Math.Max(lblBillKey.Width + 8, innerW - lblBillVal.Width), y);

                    y = Math.Max(lblBillKey.Bottom, lblBillVal.Bottom) + (int)Math.Ceiling(10 * scale);
                    div3.Location = new Point(padX, y);
                    div3.Width = innerW;

                    y = div3.Bottom + (int)Math.Ceiling(12 * scale);
                    int rowStep = (int)Math.Ceiling(4 * scale);
                    foreach (var fl in featureLabels)
                    {
                        int flH = Math.Max((int)Math.Ceiling(22 * scale), TextRenderer.MeasureText(fl.Text, fl.Font).Height + (int)Math.Ceiling(6 * scale));
                        fl.Location = new Point(padX, y);
                        fl.Size = new Size(innerW, flH);
                        y += flH + rowStep;
                    }
                }
                finally
                {
                    layoutingBody = false;
                }
            }
            pnlBody.HandleCreated += (_, _) => LayoutCardBody();
            pnlBody.Resize += (_, _) => LayoutCardBody();
            pnlBody.DpiChangedAfterParent += (_, _) => LayoutCardBody();
            LayoutCardBody();

            // Footer Action Bar (Edit Plan CTA + ••• Menu)
            var pnlFooter = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 62,
                BackColor = cardBg,
                Padding = new Padding(18, 10, 18, 12)
            };

            Color ctaBg = isGold
                ? Color.FromArgb(205, 22, 42)
                : (isPlatinum ? Color.FromArgb(205, 22, 42) : Color.FromArgb(62, 32, 40));
            var btnEdit = UIComponents.CreateRoundedButton(
                $"Edit {plan.Code} Plan",
                ctaBg,
                Color.White,
                160,
                38,
                outline: false);
            btnEdit.Click += (_, _) => OpenPlanDialog(plan);

            var btnMore = UIComponents.CreateRoundedButton("•••", Color.FromArgb(46, 24, 30), Color.White, 48, 38);
            btnMore.Click += (_, _) =>
            {
                var menu = new ContextMenuStrip { Font = UITheme.BodyFont, ShowImageMargin = false };
                var miEdit = new ToolStripMenuItem("✏ Edit Plan & Pricing");
                miEdit.Click += (_, _) => OpenPlanDialog(plan);
                var miToggle = new ToolStripMenuItem(plan.IsActive ? "⏸ Deactivate Plan" : "▶ Activate Plan")
                {
                    ForeColor = plan.IsActive ? UITheme.DangerRed : UITheme.SuccessGreen
                };
                miToggle.Click += async (_, _) => await TogglePlanStatusAsync(plan);
                var miAssign = new ToolStripMenuItem("➕ Assign Plan to Tenant");
                miAssign.Click += (_, _) =>
                {
                    using var dlg = new AddSubscriptionForm(_api);
                    if (dlg.ShowDialog(this) == DialogResult.OK) _ = LoadAllAsync();
                };
                menu.Items.AddRange(new ToolStripItem[] { miEdit, miAssign, new ToolStripSeparator(), miToggle });
                menu.Show(btnMore, new Point(0, btnMore.Height));
            };

            bool layoutingFooter = false;
            void LayoutFooter()
            {
                if (layoutingFooter || pnlFooter.IsDisposed) return;
                layoutingFooter = true;
                try
                {
                    float scale = pnlFooter.DeviceDpi / 96f;
                    int padX = (int)Math.Ceiling(18 * scale);
                    int gap = (int)Math.Ceiling(8 * scale);
                    int btnH = Math.Max(btnEdit.Height, btnMore.Height);
                    int targetH = Math.Max((int)Math.Ceiling(64 * scale), btnH + (int)Math.Ceiling(24 * scale));
                    if (pnlFooter.Height != targetH) pnlFooter.Height = targetH;

                    int yBtn = Math.Max(8, (pnlFooter.ClientSize.Height - btnH) / 2);
                    int w = pnlFooter.ClientSize.Width;
                    btnMore.Location = new Point(Math.Max(140, w - padX - btnMore.Width), yBtn);
                    btnEdit.Location = new Point(padX, yBtn);
                    btnEdit.Width = Math.Max(120, btnMore.Left - padX - gap);
                }
                finally
                {
                    layoutingFooter = false;
                }
            }
            pnlFooter.HandleCreated += (_, _) => LayoutFooter();
            pnlFooter.Resize += (_, _) => LayoutFooter();
            pnlFooter.DpiChangedAfterParent += (_, _) => LayoutFooter();
            btnEdit.SizeChanged += (_, _) => LayoutFooter();
            btnMore.SizeChanged += (_, _) => LayoutFooter();
            pnlFooter.Controls.AddRange(new Control[] { btnEdit, btnMore });
            LayoutFooter();

            card.Controls.Add(pnlBody);
            card.Controls.Add(pnlFooter);
            card.Controls.Add(pnlBanner);
            pnlBody.BringToFront();

            return card;
        }

        private void OpenPlanDialog(SubscriptionPlanDto? existing)
        {
            using var dlg = new PlanConfigForm(_api, existing);
            if (dlg.ShowDialog(this) == DialogResult.OK)
            {
                _ = LoadPlansAsync();
            }
        }

        private async Task TogglePlanStatusAsync(SubscriptionPlanDto plan)
        {
            var targetState = !plan.IsActive;
            var actionText = targetState ? "activate" : "deactivate";

            var confirm = MessageBox.Show(this, $"Are you sure you want to {actionText} plan '{plan.Name}'?", "Confirm Plan Status Change", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (confirm != DialogResult.Yes) return;

            var (success, msg) = await _api.ToggleSubscriptionPlanStatusAsync(plan.Id, targetState);
            if (!success)
            {
                MessageBox.Show(this, $"Failed to toggle plan status: {msg}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            await LoadPlansAsync();
        }

        // =====================================================================
        // SECTION 3: TENANT SUBSCRIPTIONS
        // =====================================================================
        private void BuildTenantSubsTab()
        {
            _tabTenantSubs.BackColor = UITheme.LightBg;

            // Filter Toolbar
            var pnlToolbar = new Panel
            {
                Dock = DockStyle.Top,
                Height = 60,
                BackColor = Color.White,
                Padding = new Padding(20, 12, 20, 12),
                AutoScroll = true
            };
            pnlToolbar.Controls.Add(new Panel { Dock = DockStyle.Bottom, Height = 1, BackColor = UITheme.SoftBorder });

            var lblSearch = new Label { Text = "Search:", Location = new Point(14, 17), AutoSize = true, Font = UITheme.BoldSmallFont };
            _txtSearchSubs = new TextBox { Location = new Point(64, 14), Size = new Size(125, 26), Font = UITheme.BodyFont, PlaceholderText = "Tenant or ID..." };
            _txtSearchSubs.TextChanged += (s, e) => ApplySubsFilter();

            var lblPlan = new Label { Text = "Plan:", Location = new Point(196, 17), AutoSize = true, Font = UITheme.BoldSmallFont };
            _cmbPlanFilter = new ComboBox { Location = new Point(232, 14), Size = new Size(118, 26), DropDownStyle = ComboBoxStyle.DropDownList, Font = UITheme.BodyFont };
            _cmbPlanFilter.Items.AddRange(new object[] { "All Plans", "Basic Plan", "Platinum Plan", "Gold Multi-Branch Plan" });
            _cmbPlanFilter.SelectedIndex = 0;
            _cmbPlanFilter.SelectedIndexChanged += (s, e) => ApplySubsFilter();

            var lblStatus = new Label { Text = "Status:", Location = new Point(352, 17), AutoSize = true, Font = UITheme.BoldSmallFont };
            _cmbSubStatusFilter = new ComboBox { Location = new Point(400, 14), Size = new Size(102, 26), DropDownStyle = ComboBoxStyle.DropDownList, Font = UITheme.BodyFont };
            _cmbSubStatusFilter.Items.AddRange(new object[] { "All Statuses", "Active", "Expired", "Deactivated", "Cancelled" });
            _cmbSubStatusFilter.SelectedIndex = 0;
            _cmbSubStatusFilter.SelectedIndexChanged += (s, e) => ApplySubsFilter();

            var lblExp = new Label { Text = "Exp:", Location = new Point(510, 17), AutoSize = true, Font = UITheme.BoldSmallFont };
            _cmbExpirationFilter = new ComboBox { Location = new Point(542, 14), Size = new Size(98, 26), DropDownStyle = ComboBoxStyle.DropDownList, Font = UITheme.BodyFont };
            _cmbExpirationFilter.Items.AddRange(new object[] { "All", "Active Only", "Expiring (≤7d)", "Expired" });
            _cmbExpirationFilter.SelectedIndex = 0;
            _cmbExpirationFilter.SelectedIndexChanged += (s, e) => ApplySubsFilter();

            var btnAddSub = UIComponents.CreateRoundedButton("+ Add Subscription", UITheme.PrimaryBurgundy, Color.White, 134, 34);
            btnAddSub.Location = new Point(648, 13);
            btnAddSub.Click += (s, e) => OpenAddSubscriptionDialog();

            var btnRefresh = UIComponents.CreateRoundedButton("↻ Refresh", UITheme.TextMuted, Color.White, 82, 34);
            btnRefresh.Location = new Point(788, 13);
            btnRefresh.Click += async (s, e) => await LoadTenantSubsAsync();

            pnlToolbar.Controls.AddRange(new Control[]
            {
                lblSearch, _txtSearchSubs,
                lblPlan, _cmbPlanFilter,
                lblStatus, _cmbSubStatusFilter,
                lblExp, _cmbExpirationFilter,
                btnAddSub, btnRefresh
            });
            UIComponents.ApplyDynamicFilterLayout(pnlToolbar, 18, 10);

            // Subscriptions Grid
            var pnlGrid = new Panel { Dock = DockStyle.Fill, Padding = new Padding(20, 14, 20, 20) };
            _gridSubs = UIComponents.CreateModernGrid("No tenant subscriptions matched the current filter.");

            _gridSubs.Columns.Add("Tenant", "Tenant Company");
            _gridSubs.Columns["Tenant"]!.FillWeight = 130;

            _gridSubs.Columns.Add("Plan", "Plan");
            _gridSubs.Columns["Plan"]!.FillWeight = 110;

            _gridSubs.Columns.Add("Billing", "Billing");
            _gridSubs.Columns["Billing"]!.FillWeight = 70;

            _gridSubs.Columns.Add("Amount", "Amount (PHP)");
            _gridSubs.Columns["Amount"]!.FillWeight = 85;

            _gridSubs.Columns.Add("StartDate", "Start Date");
            _gridSubs.Columns["StartDate"]!.FillWeight = 85;

            _gridSubs.Columns.Add("EndDate", "Expiration Date");
            _gridSubs.Columns["EndDate"]!.FillWeight = 90;

            _gridSubs.Columns.Add("DaysLeft", "Days Remaining");
            _gridSubs.Columns["DaysLeft"]!.FillWeight = 85;

            _gridSubs.Columns.Add("Status", "Subscription Status");
            _gridSubs.Columns["Status"]!.FillWeight = 90;

            _gridSubs.Columns.Add("PaymentStatus", "Payment Status");
            _gridSubs.Columns["PaymentStatus"]!.FillWeight = 85;

            _gridSubs.Columns.Add(UIComponents.CreateRowMenuColumn("ColSubActions", "Actions"));

            _gridSubs.CellContentClick += async (s, e) => await OnSubsGridCellClickAsync(e.RowIndex, e.ColumnIndex);
            _gridSubs.CellFormatting += (s, e) => OnSubsGridCellFormatting(e);
            _gridSubs.CellDoubleClick += (s, e) =>
            {
                if (e.RowIndex >= 0) OpenSubscriptionDetails(_gridSubs.Rows[e.RowIndex].Tag as TenantSubscriptionDto);
            };

            pnlGrid.Controls.Add(_gridSubs);
            pnlToolbar.Dock = DockStyle.Top;
            pnlGrid.Dock = DockStyle.Fill;
            _tabTenantSubs.Controls.Add(pnlGrid);
            _tabTenantSubs.Controls.Add(pnlToolbar);
            pnlGrid.BringToFront();
        }

        private async Task LoadTenantSubsAsync()
        {
            _subsList = await _api.GetTenantSubscriptionsAsync();
            ApplySubsFilter();
        }

        private void ApplySubsFilter()
        {
            var search = _txtSearchSubs.Text.Trim().ToLower();
            var planFilter = _cmbPlanFilter.SelectedItem?.ToString();
            var statusFilter = _cmbSubStatusFilter.SelectedItem?.ToString();
            var expFilter = _cmbExpirationFilter.SelectedItem?.ToString();

            var filtered = _subsList.AsEnumerable();

            if (!string.IsNullOrWhiteSpace(search))
            {
                filtered = filtered.Where(s =>
                    (s.CompanyName != null && s.CompanyName.ToLower().Contains(search)) ||
                    (s.CompanyCode != null && s.CompanyCode.ToLower().Contains(search)) ||
                    s.CompanyId.ToString().Contains(search));
            }

            if (!string.IsNullOrWhiteSpace(planFilter) && planFilter != "All Plans")
            {
                filtered = filtered.Where(s => s.PlanName != null &&
                    (s.PlanName.Contains(planFilter, StringComparison.OrdinalIgnoreCase) ||
                     (planFilter.Contains("Platinum", StringComparison.OrdinalIgnoreCase) && s.PlanName.Contains("Premium", StringComparison.OrdinalIgnoreCase)) ||
                     (planFilter.Contains("Premium", StringComparison.OrdinalIgnoreCase) && s.PlanName.Contains("Platinum", StringComparison.OrdinalIgnoreCase))));
            }

            if (!string.IsNullOrWhiteSpace(statusFilter) && statusFilter != "All Statuses")
            {
                filtered = filtered.Where(s => string.Equals(s.Status, statusFilter, StringComparison.OrdinalIgnoreCase));
            }

            if (expFilter == "Active Only")
            {
                filtered = filtered.Where(s => s.Status.Equals("Active", StringComparison.OrdinalIgnoreCase) && !s.IsExpired);
            }
            else if (expFilter == "Expiring (≤7d)")
            {
                filtered = filtered.Where(s => s.IsExpiringSoon);
            }
            else if (expFilter == "Expired")
            {
                filtered = filtered.Where(s => s.IsExpired || s.Status.Equals("Expired", StringComparison.OrdinalIgnoreCase));
            }

            _gridSubs.Rows.Clear();
            foreach (var s in filtered)
            {
                int rIdx = _gridSubs.Rows.Add(
                    $"{s.CompanyName} ({s.CompanyCode})",
                    s.PlanName ?? "—",
                    s.BillingPeriod,
                    $"₱{s.Amount:N2}",
                    s.StartDate?.ToLocalTime().ToString("yyyy-MM-dd") ?? "—",
                    s.EndDate?.ToLocalTime().ToString("yyyy-MM-dd") ?? "—",
                    s.IsExpired ? "Expired" : $"{s.DaysRemaining} days",
                    s.Status,
                    s.PaymentStatus
                );

                var row = _gridSubs.Rows[rIdx];
                row.Tag = s;
            }
        }

        private void OnSubsGridCellFormatting(DataGridViewCellFormattingEventArgs e)
        {
            if (e.RowIndex < 0 || e.RowIndex >= _gridSubs.Rows.Count) return;
            var colName = _gridSubs.Columns[e.ColumnIndex].Name;

            if (colName == "Status" && e.Value != null)
            {
                var val = e.Value.ToString() ?? string.Empty;
                e.CellStyle.Font = UITheme.BoldBodyFont;
                e.CellStyle.ForeColor = val switch
                {
                    "Active" => UITheme.SuccessGreen,
                    "Expired" => UITheme.DangerRed,
                    "Deactivated" => UITheme.WarningAmber,
                    _ => UITheme.TextMuted
                };
            }

            if (colName == "DaysLeft" && e.Value != null)
            {
                var val = e.Value.ToString() ?? string.Empty;
                if (val == "Expired")
                {
                    e.CellStyle.ForeColor = UITheme.DangerRed;
                    e.CellStyle.Font = UITheme.BoldBodyFont;
                }
                else if (val.Contains("days"))
                {
                    int.TryParse(val.Split(' ')[0], out int days);
                    if (days <= 7)
                    {
                        e.CellStyle.ForeColor = UITheme.WarningAmber;
                        e.CellStyle.Font = UITheme.BoldBodyFont;
                    }
                }
            }

            if (colName == "ColToggle" && e.Value != null)
            {
                var val = e.Value.ToString();
                e.CellStyle.Font = UITheme.BoldSmallFont;
                if (val == "Deactivate") e.CellStyle.ForeColor = UITheme.DangerRed;
                else if (val == "Reactivate") e.CellStyle.ForeColor = UITheme.SuccessGreen;
            }
        }

        private Task OnSubsGridCellClickAsync(int rowIndex, int columnIndex)
        {
            if (rowIndex < 0 || rowIndex >= _gridSubs.Rows.Count) return Task.CompletedTask;
            var row = _gridSubs.Rows[rowIndex];
            if (row.Tag is not TenantSubscriptionDto sub) return Task.CompletedTask;

            if (_gridSubs.Columns[columnIndex].Name != "ColSubActions") return Task.CompletedTask;

            bool isActive = sub.Status.Equals("Active", StringComparison.OrdinalIgnoreCase);
            UIComponents.ShowRowActionMenu(
                _gridSubs,
                rowIndex,
                columnIndex,
                ("👁 View Details", () => OpenSubscriptionDetails(sub), UITheme.PrimaryBurgundy),
                ("✏ Edit Subscription", () => OpenEditSubscriptionDialog(sub), UITheme.PrimaryBurgundy),
                ("💳 Record Payment", () => OpenRecordPaymentDialog(sub), UITheme.SuccessGreen),
                ("-", () => { }, null),
                (isActive ? "⏸ Deactivate Subscription" : "▶ Reactivate Subscription", () => this.BeginInvoke(async () => await ToggleSubscriptionStatusAsync(sub)), isActive ? UITheme.DangerRed : UITheme.SuccessGreen));
            return Task.CompletedTask;
        }

        private void OpenSubscriptionDetails(TenantSubscriptionDto? sub)
        {
            if (sub == null) return;
            using var dlg = new SubscriptionDetailsForm(_api, sub.Id);
            dlg.ShowDialog(this);
        }

        private void OpenAddSubscriptionDialog()
        {
            using var dlg = new AddSubscriptionForm(_api);
            if (dlg.ShowDialog(this) == DialogResult.OK)
            {
                _ = LoadTenantSubsAsync();
            }
        }

        private void OpenEditSubscriptionDialog(TenantSubscriptionDto sub)
        {
            using var dlg = new EditSubscriptionForm(_api, sub);
            if (dlg.ShowDialog(this) == DialogResult.OK)
            {
                _ = LoadTenantSubsAsync();
            }
        }

        private void OpenRecordPaymentDialog(TenantSubscriptionDto sub)
        {
            using var dlg = new RecordPaymentForm(_api, sub);
            if (dlg.ShowDialog(this) == DialogResult.OK)
            {
                _ = LoadTenantSubsAsync();
                _ = LoadPaymentsAsync();
            }
        }

        private async Task ToggleSubscriptionStatusAsync(TenantSubscriptionDto sub)
        {
            if (sub.Status.Equals("Active", StringComparison.OrdinalIgnoreCase))
            {
                var confirm = MessageBox.Show(this,
                    $"Are you sure you want to DEACTIVATE the subscription for '{sub.CompanyName}'?\n\nTenant and historical payment records will be safely preserved.",
                    "Confirm Deactivation",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Warning);

                if (confirm != DialogResult.Yes) return;

                var (success, msg) = await _api.DeactivateSubscriptionAsync(sub.Id);
                if (!success)
                {
                    MessageBox.Show(this, $"Failed to deactivate subscription: {msg}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }

                MessageBox.Show(this, "Subscription successfully deactivated. All data and payment histories are preserved.", "Deactivated", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            else
            {
                var confirm = MessageBox.Show(this,
                    $"Reactivate subscription for '{sub.CompanyName}'?\n\nIf eligible, status will return to Active and subscription dates will be extended.",
                    "Confirm Reactivation",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question);

                if (confirm != DialogResult.Yes) return;

                var (success, msg) = await _api.ReactivateSubscriptionAsync(sub.Id);
                if (!success)
                {
                    MessageBox.Show(this, $"Reactivation rejected: {msg}", "Ineligible", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                MessageBox.Show(this, "Subscription successfully reactivated.", "Reactivated", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }

            await LoadTenantSubsAsync();
        }

        // =====================================================================
        // SECTION 4: PAYMENT RECORDS
        // =====================================================================
        private void BuildPaymentsTab()
        {
            _tabPayments.BackColor = UITheme.LightBg;

            var pnlToolbar = new Panel
            {
                Dock = DockStyle.Top,
                Height = 60,
                BackColor = Color.White,
                Padding = new Padding(20, 12, 20, 12),
                AutoScroll = true
            };
            pnlToolbar.Controls.Add(new Panel { Dock = DockStyle.Bottom, Height = 1, BackColor = UITheme.SoftBorder });

            var lblSearch = new Label { Text = "Search:", Location = new Point(20, 17), AutoSize = true, Font = UITheme.BoldSmallFont };
            _txtSearchPayments = new TextBox { Location = new Point(75, 14), Size = new Size(220, 26), Font = UITheme.BodyFont, PlaceholderText = "Tenant name, reference #..." };
            _txtSearchPayments.TextChanged += (s, e) => ApplyPaymentsFilter();

            var lblStatus = new Label { Text = "Payment Status:", Location = new Point(315, 17), AutoSize = true, Font = UITheme.BoldSmallFont };
            _cmbPaymentStatusFilter = new ComboBox { Location = new Point(420, 14), Size = new Size(150, 26), DropDownStyle = ComboBoxStyle.DropDownList, Font = UITheme.BodyFont };
            _cmbPaymentStatusFilter.Items.AddRange(new object[] { "All Statuses", "Paid", "Pending", "Due", "Overdue" });
            _cmbPaymentStatusFilter.SelectedIndex = 0;
            _cmbPaymentStatusFilter.SelectedIndexChanged += (s, e) => ApplyPaymentsFilter();

            var btnRecordPay = UIComponents.CreateRoundedButton("+ Record Payment", UITheme.PrimaryBurgundy, Color.White, 150, 36);
            btnRecordPay.Location = new Point(590, 12);
            btnRecordPay.Click += (s, e) =>
            {
                if (_subsList.Count > 0)
                {
                    OpenRecordPaymentDialog(_subsList[0]);
                }
                else
                {
                    MessageBox.Show(this, "No active subscriptions found to record payment for.", "Notice", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            };

            var btnRefresh = UIComponents.CreateRoundedButton("↻ Refresh", UITheme.TextMuted, Color.White, 90, 36);
            btnRefresh.Location = new Point(750, 12);
            btnRefresh.Click += async (s, e) => await LoadPaymentsAsync();

            pnlToolbar.Controls.AddRange(new Control[] { lblSearch, _txtSearchPayments, lblStatus, _cmbPaymentStatusFilter, btnRecordPay, btnRefresh });
            UIComponents.ApplyDynamicFilterLayout(pnlToolbar, 20, 10);

            var pnlGrid = new Panel { Dock = DockStyle.Fill, Padding = new Padding(20, 14, 20, 20) };
            _gridPayments = UIComponents.CreateModernGrid("No payment records matched the current filter.");

            _gridPayments.Columns.Add("ID", "Payment #");
            _gridPayments.Columns["ID"]!.FillWeight = 50;

            _gridPayments.Columns.Add("Tenant", "Tenant Company");
            _gridPayments.Columns["Tenant"]!.FillWeight = 120;

            _gridPayments.Columns.Add("Plan", "Subscription Plan");
            _gridPayments.Columns["Plan"]!.FillWeight = 90;

            _gridPayments.Columns.Add("Amount", "Amount (PHP)");
            _gridPayments.Columns["Amount"]!.FillWeight = 80;

            _gridPayments.Columns.Add("DueDate", "Due Date");
            _gridPayments.Columns["DueDate"]!.FillWeight = 75;

            _gridPayments.Columns.Add("PayDate", "Payment Date");
            _gridPayments.Columns["PayDate"]!.FillWeight = 75;

            _gridPayments.Columns.Add("Status", "Payment Status");
            _gridPayments.Columns["Status"]!.FillWeight = 75;

            _gridPayments.Columns.Add("Method", "Method");
            _gridPayments.Columns["Method"]!.FillWeight = 75;

            _gridPayments.Columns.Add("Ref", "Reference / Transaction #");
            _gridPayments.Columns["Ref"]!.FillWeight = 110;

            _gridPayments.CellFormatting += (s, e) =>
            {
                if (e.RowIndex < 0 || e.RowIndex >= _gridPayments.Rows.Count) return;
                if (_gridPayments.Columns[e.ColumnIndex].Name == "Status" && e.Value != null)
                {
                    var val = e.Value.ToString();
                    e.CellStyle.Font = UITheme.BoldBodyFont;
                    e.CellStyle.ForeColor = val switch
                    {
                        "Paid" => UITheme.SuccessGreen,
                        "Pending" => UITheme.WarningAmber,
                        "Due" => UITheme.WarningAmber,
                        "Overdue" => UITheme.DangerRed,
                        _ => UITheme.TextDark
                    };
                }
            };

            pnlGrid.Controls.Add(_gridPayments);
            pnlToolbar.Dock = DockStyle.Top;
            pnlGrid.Dock = DockStyle.Fill;
            _tabPayments.Controls.Add(pnlGrid);
            _tabPayments.Controls.Add(pnlToolbar);
            pnlGrid.BringToFront();
        }

        private async Task LoadPaymentsAsync()
        {
            _paymentsList = await _api.GetSubscriptionPaymentsAsync();
            ApplyPaymentsFilter();
        }

        private void ApplyPaymentsFilter()
        {
            var search = _txtSearchPayments.Text.Trim().ToLower();
            var status = _cmbPaymentStatusFilter.SelectedItem?.ToString();

            var filtered = _paymentsList.AsEnumerable();

            if (!string.IsNullOrWhiteSpace(search))
            {
                filtered = filtered.Where(p =>
                    (p.CompanyName != null && p.CompanyName.ToLower().Contains(search)) ||
                    (p.PaymentReference != null && p.PaymentReference.ToLower().Contains(search)) ||
                    p.Id.ToString().Contains(search));
            }

            if (!string.IsNullOrWhiteSpace(status) && status != "All Statuses")
            {
                filtered = filtered.Where(p => string.Equals(p.PaymentStatus, status, StringComparison.OrdinalIgnoreCase));
            }

            _gridPayments.Rows.Clear();
            foreach (var p in filtered)
            {
                _gridPayments.Rows.Add(
                    $"PAY-{p.Id:D4}",
                    p.CompanyName,
                    p.SubscriptionPlan,
                    $"₱{p.Amount:N2}",
                    p.DueDate.ToString("yyyy-MM-dd"),
                    p.PaymentDate?.ToString("yyyy-MM-dd") ?? "Pending",
                    p.PaymentStatus,
                    p.PaymentMethod ?? "Cash",
                    p.PaymentReference ?? "—"
                );
            }
        }

        // =====================================================================
        // SECTION 5: SUBSCRIPTION HISTORY
        // =====================================================================
        private void BuildHistoryTab()
        {
            _tabHistory.BackColor = UITheme.LightBg;

            var pnlToolbar = new Panel
            {
                Dock = DockStyle.Top,
                Height = 60,
                BackColor = Color.White,
                Padding = new Padding(20, 12, 20, 12),
                AutoScroll = true
            };
            pnlToolbar.Controls.Add(new Panel { Dock = DockStyle.Bottom, Height = 1, BackColor = UITheme.SoftBorder });

            var lblSearch = new Label { Text = "Search History:", Location = new Point(20, 17), AutoSize = true, Font = UITheme.BoldSmallFont };
            _txtSearchHistory = new TextBox { Location = new Point(130, 14), Size = new Size(240, 26), Font = UITheme.BodyFont, PlaceholderText = "Action, target, details..." };
            _txtSearchHistory.TextChanged += (s, e) => ApplyHistoryFilter();

            var btnRefresh = UIComponents.CreateRoundedButton("↻ Refresh", UITheme.TextMuted, Color.White, 90, 36);
            btnRefresh.Location = new Point(380, 12);
            btnRefresh.Click += async (s, e) => await LoadHistoryAsync();

            pnlToolbar.Controls.AddRange(new Control[] { lblSearch, _txtSearchHistory, btnRefresh });
            UIComponents.ApplyDynamicFilterLayout(pnlToolbar, 20, 10);

            var pnlGrid = new Panel { Dock = DockStyle.Fill, Padding = new Padding(20, 14, 20, 20) };
            _gridHistory = UIComponents.CreateModernGrid("No subscription audit history found.");

            _gridHistory.Columns.Add("Timestamp", "Timestamp");
            _gridHistory.Columns["Timestamp"]!.FillWeight = 85;

            _gridHistory.Columns.Add("User", "Operator");
            _gridHistory.Columns["User"]!.FillWeight = 80;

            _gridHistory.Columns.Add("Action", "Action");
            _gridHistory.Columns["Action"]!.FillWeight = 95;

            _gridHistory.Columns.Add("Target", "Target Record");
            _gridHistory.Columns["Target"]!.FillWeight = 80;

            _gridHistory.Columns.Add("Result", "Result");
            _gridHistory.Columns["Result"]!.FillWeight = 60;

            _gridHistory.Columns.Add("Details", "Details");
            _gridHistory.Columns["Details"]!.FillWeight = 160;

            pnlGrid.Controls.Add(_gridHistory);
            pnlToolbar.Dock = DockStyle.Top;
            pnlGrid.Dock = DockStyle.Fill;
            _tabHistory.Controls.Add(pnlGrid);
            _tabHistory.Controls.Add(pnlToolbar);
            pnlGrid.BringToFront();
        }

        private async Task LoadHistoryAsync()
        {
            _historyList = await _api.GetSubscriptionHistoryAsync();
            ApplyHistoryFilter();
        }

        private void ApplyHistoryFilter()
        {
            var search = _txtSearchHistory.Text.Trim().ToLower();
            var filtered = _historyList.AsEnumerable();

            if (!string.IsNullOrWhiteSpace(search))
            {
                filtered = filtered.Where(h =>
                    (h.Action != null && h.Action.ToLower().Contains(search)) ||
                    (h.Target != null && h.Target.ToLower().Contains(search)) ||
                    (h.Details != null && h.Details.ToLower().Contains(search)) ||
                    (h.UserEmail != null && h.UserEmail.ToLower().Contains(search)));
            }

            _gridHistory.Rows.Clear();
            foreach (var h in filtered)
            {
                _gridHistory.Rows.Add(
                    h.Timestamp.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss"),
                    h.UserEmail,
                    h.Action,
                    h.Target,
                    h.Result,
                    h.Details
                );
            }
        }
    }
}
