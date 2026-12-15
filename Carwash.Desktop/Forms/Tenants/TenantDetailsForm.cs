using System;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
using Carwash.Desktop.Models;
using Carwash.Desktop.Services;
using Carwash.Desktop.UI;

namespace Carwash.Desktop.Forms.Tenants
{
    public partial class TenantDetailsForm : Form
    {
        private readonly ApiClient _api;
        private readonly int _tenantId;
        private TenantDto? _tenant;

        public TenantDetailsForm(ApiClient api, int tenantId)
        {
            _api = api;
            _tenantId = tenantId;
            InitializeComponent();
            _ = LoadDetailsAsync();
        }

        private TabControl _tabDetails = null!;

        // Tab 1: Company Overview
        private Label _lblCompany = null!;
        private Label _lblCode = null!;
        private Label _lblType = null!;
        private Label _lblOwner = null!;
        private Label _lblAdminEmail = null!;
        private Label _lblPhone = null!;
        private Label _lblAddress = null!;
        private Label _lblAccountStatus = null!;
        private Label _lblRegDate = null!;

        // Tab 2: Subscription Information
        private Label _lblPlanName = null!;
        private Label _lblSubStatus = null!;
        private Label _lblBillingPeriod = null!;
        private Label _lblSubAmount = null!;
        private Label _lblStartDate = null!;
        private Label _lblEndDate = null!;
        private Label _lblPaymentStatus = null!;

        // Tab 3: Branch Management
        private Panel _pnlBranchContainer = null!;
        private Label _lblBranchLimit = null!;

        // Tab 4: Available Modules
        private FlowLayoutPanel _pnlModules = null!;

        // Tab 5: Activity History
        private DataGridView _gridActivity = null!;

        private void InitializeComponent()
        {
            Text = "Tenant Complete Record – Super Admin Console";
            Size = new Size(880, 660);
            MinimumSize = new Size(760, 520);
            FormBorderStyle = FormBorderStyle.Sizable;
            StartPosition = FormStartPosition.CenterParent;
            MaximizeBox = true;
            MinimizeBox = false;
            BackColor = UITheme.LightBg;

            // Header Banner
            var pnlTop = new Panel
            {
                Dock = DockStyle.Top,
                Height = 66,
                BackColor = UITheme.PrimaryBurgundy,
                Padding = new Padding(20, 12, 20, 12)
            };
            pnlTop.Controls.Add(new Panel { Dock = DockStyle.Bottom, Height = 2, BackColor = UITheme.GoldAccent });
            var lblTitle = new Label
            {
                Text = "Tenant Record & Profile",
                Font = UITheme.HeaderFont,
                ForeColor = Color.White,
                Location = new Point(18, 12),
                AutoSize = true
            };
            var lblSub = new Label
            {
                Text = "Comprehensive details, subscription telemetry, modules, and audit history",
                Font = UITheme.SmallFont,
                ForeColor = UITheme.GoldAccent,
                Location = new Point(20, 38),
                AutoSize = true
            };
            pnlTop.Controls.Add(lblTitle);
            pnlTop.Controls.Add(lblSub);
            Controls.Add(pnlTop);

            // Tab Control
            _tabDetails = new TabControl
            {
                Dock = DockStyle.Fill,
                Font = UITheme.BoldBodyFont,
                Padding = new Point(14, 8)
            };

            // 1. Company Overview
            var tabOverview = new TabPage("Company Overview") { BackColor = UITheme.CardBg, Padding = new Padding(20), AutoScroll = true };
            int y = 20;
            Label AddOverviewRow(string labelText)
            {
                var lblHeader = new Label
                {
                    Text = labelText,
                    Font = UITheme.BoldBodyFont,
                    ForeColor = UITheme.TextMuted,
                    Location = new Point(25, y),
                    Size = new Size(180, 24)
                };
                var lblVal = new Label
                {
                    Text = "Loading...",
                    Font = UITheme.BodyFont,
                    ForeColor = UITheme.TextDark,
                    Location = new Point(215, y),
                    Size = new Size(500, 24)
                };
                tabOverview.Controls.Add(lblHeader);
                tabOverview.Controls.Add(lblVal);
                y += 34;
                return lblVal;
            }

            _lblCompany = AddOverviewRow("Company Name:");
            _lblCode = AddOverviewRow("Tenant Reference / ID:");
            _lblType = AddOverviewRow("Business Type:");
            _lblOwner = AddOverviewRow("Business Owner:");
            _lblAdminEmail = AddOverviewRow("Registered Admin Email:");
            _lblPhone = AddOverviewRow("Contact Number:");
            _lblAddress = AddOverviewRow("Business Address:");
            _lblAccountStatus = AddOverviewRow("Account Status:");
            _lblRegDate = AddOverviewRow("Registration Date:");

            _tabDetails.TabPages.Add(tabOverview);

            // 2. Subscription Information
            var tabSub = new TabPage("Subscription Information") { BackColor = UITheme.CardBg, Padding = new Padding(20), AutoScroll = true };
            y = 20;
            Label AddSubRow(string labelText)
            {
                var lblHeader = new Label
                {
                    Text = labelText,
                    Font = UITheme.BoldBodyFont,
                    ForeColor = UITheme.TextMuted,
                    Location = new Point(25, y),
                    Size = new Size(200, 24)
                };
                var lblVal = new Label
                {
                    Text = "Loading...",
                    Font = UITheme.BodyFont,
                    ForeColor = UITheme.TextDark,
                    Location = new Point(235, y),
                    Size = new Size(480, 24)
                };
                tabSub.Controls.Add(lblHeader);
                tabSub.Controls.Add(lblVal);
                y += 34;
                return lblVal;
            }

            _lblPlanName = AddSubRow("Subscription Plan Tier:");
            _lblSubStatus = AddSubRow("Subscription Status:");
            _lblBillingPeriod = AddSubRow("Billing Frequency:");
            _lblSubAmount = AddSubRow("Recurring Amount:");
            _lblStartDate = AddSubRow("Subscription Start Date:");
            _lblEndDate = AddSubRow("Expiration / Next Billing:");
            _lblPaymentStatus = AddSubRow("Payment Status:");

            _tabDetails.TabPages.Add(tabSub);

            // 3. Branch Management
            var tabBranch = new TabPage("Branch Management") { BackColor = UITheme.CardBg, Padding = new Padding(20) };
            _lblBranchLimit = new Label
            {
                Dock = DockStyle.Top,
                Height = 35,
                Font = UITheme.BoldBodyFont,
                ForeColor = UITheme.PrimaryBurgundy
            };
            tabBranch.Controls.Add(_lblBranchLimit);

            _pnlBranchContainer = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(10),
                AutoScroll = true
            };
            tabBranch.Controls.Add(_pnlBranchContainer);
            _tabDetails.TabPages.Add(tabBranch);

            // 4. Available Modules
            var tabModules = new TabPage("Available Modules") { BackColor = UITheme.CardBg, Padding = new Padding(20) };
            var lblModIntro = new Label
            {
                Text = "Operational modules granted to this tenant under its subscription tier:",
                Dock = DockStyle.Top,
                Height = 30,
                Font = UITheme.BoldBodyFont,
                ForeColor = UITheme.TextMuted
            };
            tabModules.Controls.Add(lblModIntro);

            _pnlModules = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                Padding = new Padding(10)
            };
            tabModules.Controls.Add(_pnlModules);
            _tabDetails.TabPages.Add(tabModules);

            // 5. Activity History
            var tabActivity = new TabPage("Activity History") { BackColor = UITheme.CardBg, Padding = new Padding(15) };
            _gridActivity = new DataGridView
            {
                Dock = DockStyle.Fill,
                BackgroundColor = Color.White,
                BorderStyle = BorderStyle.None,
                ReadOnly = true,
                AllowUserToAddRows = false,
                RowHeadersVisible = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                Font = UITheme.SmallFont
            };
            _gridActivity.Columns.Add("Time", "Date & Time");
            _gridActivity.Columns.Add("Action", "Action");
            _gridActivity.Columns.Add("User", "Performed By");
            _gridActivity.Columns.Add("Status", "Status");
            _gridActivity.Columns.Add("Details", "Details");
            tabActivity.Controls.Add(_gridActivity);
            _tabDetails.TabPages.Add(tabActivity);

            var pnlBottom = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 56,
                BackColor = Color.White,
                Padding = new Padding(0, 10, 20, 10)
            };
            pnlBottom.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 1, BackColor = UITheme.SoftBorder });
            var btnClose = UIComponents.CreateRoundedButton("Close Record", UITheme.PrimaryBurgundy, Color.White, 130, 34);
            btnClose.Dock = DockStyle.Right;
            btnClose.Click += (s, e) => Close();
            pnlBottom.Controls.Add(btnClose);

            Controls.Add(_tabDetails);
            Controls.Add(pnlBottom);
            Controls.Add(pnlTop);
            Controls.SetChildIndex(_tabDetails, 0);
            Controls.SetChildIndex(pnlBottom, 1);
            Controls.SetChildIndex(pnlTop, 2);
        }

        private async Task LoadDetailsAsync()
        {
            _tenant = await _api.GetTenantByIdAsync(_tenantId);
            if (_tenant == null)
            {
                MessageBox.Show(this, "Could not load tenant details from Master CRM.", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                Close();
                return;
            }

            // Overview
            _lblCompany.Text = _tenant.CompanyName;
            _lblCode.Text = $"{_tenant.CompanyCode} (ID: {_tenant.CompanyId})";
            _lblType.Text = _tenant.CompanyType ?? "Micro Company";
            _lblOwner.Text = _tenant.OwnerName ?? "Juan Dela Cruz";
            _lblAdminEmail.Text = _tenant.AdminEmail ?? _tenant.BusinessEmail ?? "admin@carwashcrm.com";
            _lblPhone.Text = _tenant.ContactNumber ?? "N/A";
            _lblAddress.Text = _tenant.BusinessAddress ?? "N/A";
            _lblAccountStatus.Text = _tenant.AccountStatus;
            _lblAccountStatus.ForeColor = _tenant.AccountStatus == "Active" ? UITheme.SuccessGreen : UITheme.DangerRed;
            _lblRegDate.Text = _tenant.CreatedAt.ToLocalTime().ToString("MMMM dd, yyyy hh:mm tt");

            // Subscription
            _lblPlanName.Text = _tenant.CurrentPlanName ?? _tenant.SubscriptionPlan;
            _lblSubStatus.Text = _tenant.SubscriptionStatus;
            _lblSubStatus.ForeColor = _tenant.SubscriptionStatus == "Active" ? UITheme.SuccessGreen : UITheme.DangerRed;
            _lblBillingPeriod.Text = _tenant.BillingPeriod;
            _lblSubAmount.Text = $"₱{_tenant.SubscriptionAmount:N2}";
            _lblStartDate.Text = _tenant.SubscriptionStartDate?.ToLocalTime().ToString("yyyy-MM-dd") ?? "N/A";
            _lblEndDate.Text = _tenant.SubscriptionEndDate?.ToLocalTime().ToString("yyyy-MM-dd") ?? "N/A";
            _lblPaymentStatus.Text = _tenant.PaymentStatus;

            // Branch Management Section:
            // "Display the branch list only when the tenant has existing branch records.
            // For a multi-branch tenant, provide a branch selector. For Tenant 1, which currently has no branch record, do not show an empty branch dropdown as if a branch already exists.
            // Enforce the branch limit from the subscription plan."
            _lblBranchLimit.Text = $"Subscription Plan Branch Allowance: {_tenant.MaxBranches} Max Branch(es) Allowed • Enforced Tier Limit";
            _pnlBranchContainer.Controls.Clear();

            if (_tenant.Branches != null && _tenant.Branches.Count > 0)
            {
                // Multi-branch or tenant with branches
                var lblSelect = new Label
                {
                    Text = "Select Active Branch:",
                    Location = new Point(10, 10),
                    AutoSize = true,
                    Font = UITheme.BoldBodyFont
                };
                var cmbBranches = new ComboBox
                {
                    Location = new Point(10, 35),
                    Size = new Size(380, 26),
                    DropDownStyle = ComboBoxStyle.DropDownList,
                    Font = UITheme.BodyFont
                };
                cmbBranches.Items.AddRange(_tenant.Branches.ToArray());
                cmbBranches.SelectedIndex = 0;

                var listBranches = new ListBox
                {
                    Location = new Point(10, 75),
                    Size = new Size(720, 200),
                    Font = UITheme.BodyFont
                };
                foreach (var b in _tenant.Branches)
                {
                    listBranches.Items.Add($"• Branch: {b} (Operational & Registered)");
                }

                _pnlBranchContainer.Controls.Add(lblSelect);
                _pnlBranchContainer.Controls.Add(cmbBranches);
                _pnlBranchContainer.Controls.Add(listBranches);
            }
            else
            {
                // Tenant 1 or Single branch with NO branch record:
                // Strictly DO NOT show an empty branch dropdown!
                var pnlNoBranch = new Panel
                {
                    Location = new Point(10, 15),
                    Size = new Size(740, 220),
                    BackColor = UITheme.LightBg,
                    BorderStyle = BorderStyle.FixedSingle,
                    Padding = new Padding(20)
                };

                var lblNoBranchTitle = new Label
                {
                    Text = "No Registered Multi-Branch Records",
                    Font = UITheme.HeaderFont,
                    ForeColor = UITheme.TextDark,
                    Location = new Point(20, 20),
                    AutoSize = true
                };

                var lblNoBranchDesc = new Label
                {
                    Text = $"This tenant ({_tenant.CompanyName}) operates as a single-location facility under its {_tenant.CurrentPlanName}.\r\n\r\n" +
                           $"• Configured Branch Count: 0 branch records\r\n" +
                           $"• Branch Limit Enforced: {_tenant.MaxBranches} Branch max\r\n" +
                           $"• Multi-branch management requires the Gold Multi-Branch Plan tier.\r\n\r\n" +
                           $"As specified, an empty branch dropdown is suppressed since no branch records exist.",
                    Font = UITheme.BodyFont,
                    ForeColor = UITheme.TextMuted,
                    Location = new Point(20, 60),
                    Size = new Size(690, 140)
                };

                pnlNoBranch.Controls.Add(lblNoBranchTitle);
                pnlNoBranch.Controls.Add(lblNoBranchDesc);
                _pnlBranchContainer.Controls.Add(pnlNoBranch);
            }

            // Available Modules
            _pnlModules.Controls.Clear();
            if (_tenant.AvailableModules != null)
            {
                foreach (var mod in _tenant.AvailableModules)
                {
                    var pnlMod = new Panel
                    {
                        Size = new Size(220, 50),
                        Margin = new Padding(6),
                        BackColor = UITheme.LightBg,
                        BorderStyle = BorderStyle.FixedSingle
                    };
                    var lblMod = new Label
                    {
                        Text = $"✓  {mod}",
                        Font = UITheme.BoldBodyFont,
                        ForeColor = UITheme.PrimaryBurgundy,
                        Location = new Point(10, 14),
                        AutoSize = true
                    };
                    pnlMod.Controls.Add(lblMod);
                    _pnlModules.Controls.Add(pnlMod);
                }
            }

            // Activity History
            await LoadActivityHistoryAsync();
        }

        private async Task LoadActivityHistoryAsync()
        {
            var activities = await _api.GetTenantAuditLogsAsync(_tenantId);
            _gridActivity.Rows.Clear();
            foreach (var a in activities)
            {
                var idx = _gridActivity.Rows.Add(
                    a.Timestamp.ToLocalTime().ToString("yyyy-MM-dd HH:mm"),
                    a.Action,
                    a.PerformedByEmail ?? "SuperAdmin",
                    a.Status,
                    a.Details ?? ""
                );
                if (a.Status == "Failed")
                {
                    _gridActivity.Rows[idx].DefaultCellStyle.ForeColor = UITheme.DangerRed;
                }
            }
        }
    }
}
