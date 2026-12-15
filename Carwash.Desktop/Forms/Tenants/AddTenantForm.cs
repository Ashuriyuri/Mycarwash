using System;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
using Carwash.Desktop.Models;
using Carwash.Desktop.Services;
using Carwash.Desktop.UI;

namespace Carwash.Desktop.Forms.Tenants
{
    public partial class AddTenantForm : Form
    {
        private readonly ApiClient _api;
        private readonly int? _tenantId; // null = register mode, otherwise edit

        private TextBox _txtCompany = null!;
        private TextBox _txtOwner = null!;
        private TextBox _txtPhone = null!;
        private TextBox _txtAdminEmail = null!;
        private TextBox _txtAddress = null!;
        private ComboBox _cmbPlan = null!;
        private DateTimePicker _dpStart = null!;
        private DateTimePicker _dpEnd = null!;
        private CheckBox _chkProvisionDb = null!;
        private Label _lblDbStatus = null!;
        private Button _btnSave = null!;
        private Button _btnCancel = null!;
        private Panel _pnlForm = null!;

        public AddTenantForm(ApiClient api, int? tenantId = null)
        {
            _api = api;
            _tenantId = tenantId;
            InitializeComponent();
            if (tenantId.HasValue)
            {
                _ = LoadTenantAsync(tenantId.Value);
            }
        }

        private void InitializeComponent()
        {
            Text = _tenantId.HasValue ? "Edit Tenant Company" : "Register Tenant – Controlled Provisioning";
            Size = new Size(660, 580);
            MinimumSize = new Size(560, 420);
            FormBorderStyle = FormBorderStyle.Sizable; // Resizable so user can adjust to their screen
            MaximizeBox = true;                         // Allow maximizing on smaller screens
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = UITheme.CardBg;

            // =====================================================================
            // 1. PINNED TOP HEADER BANNER (Always visible, never cut off)
            // =====================================================================
            var pnlTop = new Panel
            {
                Dock = DockStyle.Top,
                Height = 62,
                BackColor = UITheme.PrimaryBurgundy,
                Padding = new Padding(20, 10, 20, 10)
            };

            var goldBar = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 2,
                BackColor = UITheme.GoldAccent
            };
            pnlTop.Controls.Add(goldBar);

            var lblTitle = new Label
            {
                Text = _tenantId.HasValue ? "Edit Tenant Profile" : "Register New Tenant Company",
                Font = UITheme.HeaderFont,
                ForeColor = Color.White,
                Location = new Point(18, 10),
                AutoSize = true
            };
            var lblSub = new Label
            {
                Text = "Register carwash business, configure subscription plan, and controlled database setup",
                Font = UITheme.SmallFont,
                ForeColor = UITheme.GoldAccent,
                Location = new Point(20, 36),
                AutoSize = true
            };
            pnlTop.Controls.Add(lblTitle);
            pnlTop.Controls.Add(lblSub);

            // =====================================================================
            // 2. PINNED BOTTOM ACTION BAR (Always visible at the very bottom)
            // =====================================================================
            var pnlBottom = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 60,
                BackColor = Color.White,
                Padding = new Padding(20, 10, 20, 10)
            };

            var borderTopBottom = new Panel
            {
                Dock = DockStyle.Top,
                Height = 1,
                BackColor = Color.FromArgb(220, 224, 230)
            };
            pnlBottom.Controls.Add(borderTopBottom);

            _btnSave = new Button
            {
                Text = _tenantId.HasValue ? "Update Details" : "Register Tenant",
                Size = new Size(160, 36),
                Location = new Point(20, 12),
                BackColor = UITheme.PrimaryBurgundy,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = UITheme.BoldBodyFont,
                Cursor = Cursors.Hand,
                TabIndex = 10
            };
            _btnSave.FlatAppearance.BorderSize = 0;
            _btnSave.Click += async (s, e) => await SaveAsync();
            pnlBottom.Controls.Add(_btnSave);

            _btnCancel = new Button
            {
                Text = "Cancel",
                Size = new Size(100, 36),
                Location = new Point(190, 12),
                DialogResult = DialogResult.Cancel,
                BackColor = UITheme.TextMuted,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = UITheme.BoldBodyFont,
                Cursor = Cursors.Hand,
                TabIndex = 11
            };
            _btnCancel.FlatAppearance.BorderSize = 0;
            _btnCancel.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };
            pnlBottom.Controls.Add(_btnCancel);

            // =====================================================================
            // 3. SCROLLABLE CENTER FORM CONTAINER (Scrolls up and down seamlessly)
            // =====================================================================
            _pnlForm = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(24, 14, 24, 14),
                AutoScroll = true,
                BackColor = UITheme.CardBg
            };

            int y = 14;

            Label MakeLabel(string txt, int xPos, int yPos, bool required = false) => new Label
            {
                Text = txt + (required ? " *" : ""),
                Location = new Point(xPos, yPos),
                AutoSize = true,
                Font = UITheme.BoldBodyFont,
                ForeColor = required ? UITheme.PrimaryBurgundy : UITheme.TextDark
            };

            // ROW 1: Company Name (Left) & Owner Name (Right)
            var lblCompany = MakeLabel("Company Name (Business Name)", 20, y, true);
            _txtCompany = new TextBox
            {
                Location = new Point(20, y + 24),
                Size = new Size(270, 28),
                Font = UITheme.BodyFont,
                PlaceholderText = "e.g. Apex Auto Wash",
                TabIndex = 0
            };

            var lblOwner = MakeLabel("Owner Name (Proprietor)", 310, y, true);
            _txtOwner = new TextBox
            {
                Location = new Point(310, y + 24),
                Size = new Size(280, 28),
                Font = UITheme.BodyFont,
                PlaceholderText = "e.g. Juan Dela Cruz",
                TabIndex = 1
            };
            _pnlForm.Controls.AddRange(new Control[] { lblCompany, _txtCompany, lblOwner, _txtOwner });
            y += 62;

            // ROW 2: Contact Number (Left) & Admin Email (Right)
            var lblPhone = MakeLabel("Contact Number", 20, y);
            _txtPhone = new TextBox
            {
                Location = new Point(20, y + 24),
                Size = new Size(270, 28),
                Font = UITheme.BodyFont,
                PlaceholderText = "+63 917 000 0000",
                TabIndex = 2
            };

            var lblEmail = MakeLabel("Tenant Admin Email", 310, y, true);
            _txtAdminEmail = new TextBox
            {
                Location = new Point(310, y + 24),
                Size = new Size(280, 28),
                Font = UITheme.BodyFont,
                PlaceholderText = "admin@tenantcompany.com",
                TabIndex = 3
            };
            _pnlForm.Controls.AddRange(new Control[] { lblPhone, _txtPhone, lblEmail, _txtAdminEmail });
            y += 62;

            // ROW 3: Business Address (Full Width)
            var lblAddress = MakeLabel("Business Address", 20, y);
            _txtAddress = new TextBox
            {
                Location = new Point(20, y + 24),
                Size = new Size(570, 28),
                Font = UITheme.BodyFont,
                PlaceholderText = "Building / Street Address, City, Province",
                TabIndex = 4
            };
            _pnlForm.Controls.AddRange(new Control[] { lblAddress, _txtAddress });
            y += 62;

            // ROW 4: Subscription Plan (Full Width)
            var lblPlan = MakeLabel("Subscription Plan", 20, y, true);
            _cmbPlan = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Location = new Point(20, y + 24),
                Size = new Size(570, 28),
                Font = UITheme.BodyFont,
                TabIndex = 5
            };
            _cmbPlan.Items.AddRange(new object[]
            {
                "Basic Plan (₱1,500/mo – 1 Branch)",
                "Platinum Plan (₱3,000/mo – 1 Branch, Full Suite)",
                "Gold Multi-Branch Plan (₱5,000/mo – Up to 3 Branches)"
            });
            _cmbPlan.SelectedIndex = 0;
            _cmbPlan.SelectedIndexChanged += (s, e) => OnPlanChanged();
            _pnlForm.Controls.AddRange(new Control[] { lblPlan, _cmbPlan });
            y += 62;

            // ROW 5: Start Date (Left) & Expiration Date (Right)
            var lblStart = MakeLabel("Subscription Start Date", 20, y, true);
            _dpStart = new DateTimePicker
            {
                Location = new Point(20, y + 24),
                Size = new Size(270, 28),
                Format = DateTimePickerFormat.Short,
                Font = UITheme.BodyFont,
                Value = DateTime.Today,
                TabIndex = 6
            };
            _dpStart.ValueChanged += (s, e) => OnPlanChanged();

            var lblEnd = MakeLabel("Subscription Expiration Date", 310, y, true);
            _dpEnd = new DateTimePicker
            {
                Location = new Point(310, y + 24),
                Size = new Size(280, 28),
                Format = DateTimePickerFormat.Short,
                Font = UITheme.BodyFont,
                Value = DateTime.Today.AddMonths(1),
                TabIndex = 7
            };
            _pnlForm.Controls.AddRange(new Control[] { lblStart, _dpStart, lblEnd, _dpEnd });
            y += 62;

            // ROW 6: Database Provisioning Option
            if (!_tenantId.HasValue)
            {
                _chkProvisionDb = new CheckBox
                {
                    Text = "Provision dedicated cloud database (Controlled Operation)",
                    Location = new Point(20, y),
                    AutoSize = true,
                    Checked = true,
                    Font = UITheme.BoldBodyFont,
                    ForeColor = UITheme.PrimaryBurgundy,
                    TabIndex = 8
                };

                _lblDbStatus = new Label
                {
                    Text = "Status: Provisioning will execute automatically upon registration confirmation.",
                    Location = new Point(44, y + 24),
                    Size = new Size(540, 20),
                    Font = UITheme.SmallFont,
                    ForeColor = UITheme.TextMuted
                };
                _pnlForm.Controls.AddRange(new Control[] { _chkProvisionDb, _lblDbStatus });
                y += 56;
            }

            // Set explicit min scroll size so vertical scrollbar ALWAYS works if window is resized or zoomed
            _pnlForm.AutoScrollMinSize = new Size(0, y + 20);

            // Add panels to form in correct docking order:
            // 1) Bottom docked first (takes bottom edge)
            // 2) Top docked second (takes top edge)
            // 3) Center Fill docked third (occupies entire middle area)
            Controls.Add(_pnlForm);
            Controls.Add(pnlBottom);
            Controls.Add(pnlTop);

            Shown += (s, e) =>
            {
                _pnlForm.AutoScrollPosition = new Point(0, 0);
                _txtCompany.Focus();
                _txtCompany.Select();
            };
        }

        private void OnPlanChanged()
        {
            _dpEnd.Value = _dpStart.Value.AddMonths(1);
        }

        private async Task LoadTenantAsync(int id)
        {
            var tenant = await _api.GetTenantByIdAsync(id);
            if (tenant == null) return;
            _txtCompany.Text = tenant.CompanyName ?? string.Empty;
            _txtOwner.Text = tenant.OwnerName ?? string.Empty;
            _txtPhone.Text = tenant.ContactNumber ?? string.Empty;
            _txtAdminEmail.Text = tenant.AdminEmail ?? tenant.BusinessEmail ?? string.Empty;
            _txtAdminEmail.ReadOnly = true; // Registered admin email cannot be changed casually
            _txtAddress.Text = tenant.BusinessAddress ?? string.Empty;

            var plan = tenant.CurrentPlanName ?? tenant.SubscriptionPlan ?? "Basic";
            if (plan.Contains("Gold", StringComparison.OrdinalIgnoreCase))
                _cmbPlan.SelectedIndex = 2;
            else if (plan.Contains("Platinum", StringComparison.OrdinalIgnoreCase))
                _cmbPlan.SelectedIndex = 1;
            else
                _cmbPlan.SelectedIndex = 0;

            _dpStart.Value = tenant.SubscriptionStartDate ?? DateTime.Today;
            _dpEnd.Value = tenant.SubscriptionEndDate ?? DateTime.Today.AddMonths(1);
        }

        private async Task SaveAsync()
        {
            var companyName = _txtCompany.Text.Trim();
            var ownerName = _txtOwner.Text.Trim();
            var adminEmail = _txtAdminEmail.Text.Trim();
            var phone = _txtPhone.Text.Trim();
            var address = _txtAddress.Text.Trim();

            // Required fields validation with immediate focus and scroll reset
            if (string.IsNullOrWhiteSpace(companyName))
            {
                _pnlForm.AutoScrollPosition = new Point(0, 0);
                MessageBox.Show(this, "Company Name is required. Please enter the business or trade name in the top left box.", "Validation Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                _txtCompany.Focus();
                _txtCompany.Select();
                return;
            }

            if (string.IsNullOrWhiteSpace(ownerName))
            {
                _pnlForm.AutoScrollPosition = new Point(0, 0);
                MessageBox.Show(this, "Business Owner Name is required.", "Validation Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                _txtOwner.Focus();
                _txtOwner.Select();
                return;
            }

            if (string.IsNullOrWhiteSpace(adminEmail) || !adminEmail.Contains("@"))
            {
                MessageBox.Show(this, "A valid Tenant Admin Email is required.", "Validation Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                _txtAdminEmail.Focus();
                _txtAdminEmail.Select();
                return;
            }

            if (_dpEnd.Value <= _dpStart.Value)
            {
                MessageBox.Show(this, "Subscription Expiration Date must be after the Start Date.", "Validation Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string planCode = _cmbPlan.SelectedIndex switch
            {
                1 => "PLATINUM",
                2 => "GOLD",
                _ => "BASIC"
            };

            _btnSave.Enabled = false;
            _btnSave.Text = "Processing...";

            if (_tenantId.HasValue)
            {
                // Edit tenant company details (Preserves payment history!)
                var updatePayload = new
                {
                    CompanyName = companyName,
                    OwnerName = ownerName,
                    ContactNumber = phone,
                    BusinessEmail = adminEmail,
                    BusinessAddress = address
                };

                var (success, message) = await _api.UpdateTenantAsync(_tenantId.Value, updatePayload);
                _btnSave.Enabled = true;
                _btnSave.Text = "Update Details";

                if (success)
                {
                    MessageBox.Show(this, "Tenant profile updated successfully.\n\nAll existing payment records and historical logs were preserved.", "Tenant Updated", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    DialogResult = DialogResult.OK;
                    Close();
                }
                else
                {
                    MessageBox.Show(this, $"Failed to update tenant: {message}", "Update Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
            else
            {
                // Controlled Tenant Creation and Database Provisioning
                bool provisionDb = _chkProvisionDb?.Checked ?? true;

                var createPayload = new
                {
                    CompanyName = companyName,
                    OwnerName = ownerName,
                    ContactNumber = phone,
                    AdminEmail = adminEmail,
                    BusinessAddress = address,
                    SubscriptionPlanCode = planCode,
                    BillingPeriod = "Monthly",
                    SubscriptionStartDate = _dpStart.Value.ToUniversalTime(),
                    SubscriptionExpirationDate = _dpEnd.Value.ToUniversalTime(),
                    ProvisionDatabase = provisionDb
                };

                if (_lblDbStatus != null && provisionDb)
                {
                    _lblDbStatus.Text = "Status: Provisioning database and registering tenant credentials...";
                    _lblDbStatus.ForeColor = UITheme.WarningAmber;
                }

                var (success, message) = await _api.CreateTenantAsync(createPayload);
                _btnSave.Enabled = true;
                _btnSave.Text = "Register Tenant";

                if (success)
                {
                    string dbMsg = provisionDb ? "Tenant registered and cloud database provisioned successfully!" : "Tenant registered successfully. (Database provisioning deferred).";
                    MessageBox.Show(this, $"{dbMsg}\n\nTenant Reference and Admin account generated.", "Registration Successful", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    DialogResult = DialogResult.OK;
                    Close();
                }
                else
                {
                    if (_lblDbStatus != null)
                    {
                        _lblDbStatus.Text = "Status: Registration or database provisioning failed.";
                        _lblDbStatus.ForeColor = UITheme.DangerRed;
                    }
                    MessageBox.Show(this, $"Failed to register tenant: {message}", "Registration Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }
    }
}
