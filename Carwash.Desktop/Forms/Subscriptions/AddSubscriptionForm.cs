using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Carwash.Desktop.Models;
using Carwash.Desktop.Services;
using Carwash.Desktop.UI;

namespace Carwash.Desktop.Forms.Subscriptions
{
    public class AddSubscriptionForm : Form
    {
        private readonly ApiClient _api;
        private List<TenantDto> _tenants = new();
        private List<SubscriptionPlanDto> _plans = new();

        private ComboBox _cmbTenant = null!;
        private ComboBox _cmbPlan = null!;
        private ComboBox _cmbBillingPeriod = null!;
        private Label _lblSavingsHint = null!;
        private NumericUpDown _numAmount = null!;
        private DateTimePicker _dtpStartDate = null!;
        private DateTimePicker _dtpEndDate = null!;
        private ComboBox _cmbPaymentStatus = null!;
        private ComboBox _cmbPaymentMethod = null!;
        private TextBox _txtReference = null!;
        private TextBox _txtNotes = null!;
        private Button _btnSave = null!;
        private Button _btnCancel = null!;

        public AddSubscriptionForm(ApiClient api)
        {
            _api = api;
            InitializeComponent();
        }

        private void InitializeComponent()
        {
            Text = "Add Subscription Record";
            Size = new Size(640, 620);
            MinimumSize = new Size(600, 480);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.Sizable;
            MaximizeBox = true;
            MinimizeBox = false;
            BackColor = UITheme.CardBg;

            var pnlTop = new Panel { Dock = DockStyle.Top, Height = 64, BackColor = UITheme.PrimaryBurgundy, Padding = new Padding(20, 12, 20, 12) };
            pnlTop.Controls.Add(new Panel { Dock = DockStyle.Bottom, Height = 2, BackColor = UITheme.GoldAccent });
            var lblTitle = new Label
            {
                Text = "Register Tenant Subscription",
                Font = UITheme.HeaderFont,
                ForeColor = Color.White,
                AutoSize = true,
                Location = new Point(20, 14)
            };
            pnlTop.Controls.Add(lblTitle);

            var pnlBottom = new Panel { Dock = DockStyle.Bottom, Height = 58, BackColor = Color.White, Padding = new Padding(20, 10, 20, 10) };
            pnlBottom.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 1, BackColor = UITheme.SoftBorder });

            var pnlBody = new Panel { Dock = DockStyle.Fill, Padding = new Padding(24, 16, 24, 16), AutoScroll = true };

            int y = 14;

            // Tenant selection (associated through existing database relationship)
            var lblTenant = new Label { Text = "Select Registered Tenant *", Font = UITheme.BoldSmallFont, Location = new Point(20, y), AutoSize = true };
            _cmbTenant = new ComboBox { Location = new Point(20, y + 20), Size = new Size(540, 26), DropDownStyle = ComboBoxStyle.DropDownList, Font = UITheme.BodyFont };
            pnlBody.Controls.AddRange(new Control[] { lblTenant, _cmbTenant });
            y += 56;

            // Plan selection & Billing Period
            var lblPlan = new Label { Text = "Subscription Plan *", Font = UITheme.BoldSmallFont, Location = new Point(20, y), AutoSize = true };
            _cmbPlan = new ComboBox { Location = new Point(20, y + 20), Size = new Size(260, 26), DropDownStyle = ComboBoxStyle.DropDownList, Font = UITheme.BodyFont };
            _cmbPlan.SelectedIndexChanged += (s, e) => UpdateCalculatedAmountAndDates();

            var lblBilling = new Label { Text = "Billing Period *", Font = UITheme.BoldSmallFont, Location = new Point(300, y), AutoSize = true };
            _cmbBillingPeriod = new ComboBox { Location = new Point(300, y + 20), Size = new Size(260, 26), DropDownStyle = ComboBoxStyle.DropDownList, Font = UITheme.BodyFont };
            _cmbBillingPeriod.Items.AddRange(new object[] { "Monthly", "Yearly (Save 2 months)" });
            _cmbBillingPeriod.SelectedIndex = 0;
            _cmbBillingPeriod.SelectedIndexChanged += (s, e) => UpdateCalculatedAmountAndDates();

            _lblSavingsHint = new Label
            {
                Text = "",
                Font = UITheme.BadgeFont,
                ForeColor = UITheme.SuccessGreen,
                Location = new Point(300, y + 48),
                AutoSize = true
            };

            pnlBody.Controls.AddRange(new Control[] { lblPlan, _cmbPlan, lblBilling, _cmbBillingPeriod, _lblSavingsHint });
            y += 66;

            // Amount & Start Date
            var lblAmount = new Label { Text = "Subscription Amount (PHP ₱) *", Font = UITheme.BoldSmallFont, Location = new Point(20, y), AutoSize = true };
            _numAmount = new NumericUpDown { Location = new Point(20, y + 20), Size = new Size(260, 26), DecimalPlaces = 2, Maximum = 10000000, Font = UITheme.BodyFont };

            var lblStart = new Label { Text = "Start Date *", Font = UITheme.BoldSmallFont, Location = new Point(300, y), AutoSize = true };
            _dtpStartDate = new DateTimePicker { Location = new Point(300, y + 20), Size = new Size(260, 26), Format = DateTimePickerFormat.Short, Font = UITheme.BodyFont };
            _dtpStartDate.ValueChanged += (s, e) => UpdateCalculatedAmountAndDates();

            pnlBody.Controls.AddRange(new Control[] { lblAmount, _numAmount, lblStart, _dtpStartDate });
            y += 56;

            // Expiration Date & Payment Status
            var lblEnd = new Label { Text = "Expiration Date *", Font = UITheme.BoldSmallFont, Location = new Point(20, y), AutoSize = true };
            _dtpEndDate = new DateTimePicker { Location = new Point(20, y + 20), Size = new Size(260, 26), Format = DateTimePickerFormat.Short, Font = UITheme.BodyFont };

            var lblPayStatus = new Label { Text = "Initial Payment Status *", Font = UITheme.BoldSmallFont, Location = new Point(300, y), AutoSize = true };
            _cmbPaymentStatus = new ComboBox { Location = new Point(300, y + 20), Size = new Size(260, 26), DropDownStyle = ComboBoxStyle.DropDownList, Font = UITheme.BodyFont };
            _cmbPaymentStatus.Items.AddRange(new object[] { "Paid", "Pending" });
            _cmbPaymentStatus.SelectedIndex = 0;

            pnlBody.Controls.AddRange(new Control[] { lblEnd, _dtpEndDate, lblPayStatus, _cmbPaymentStatus });
            y += 56;

            // Payment Method & Reference
            var lblMethod = new Label { Text = "Payment Method", Font = UITheme.BoldSmallFont, Location = new Point(20, y), AutoSize = true };
            _cmbPaymentMethod = new ComboBox { Location = new Point(20, y + 20), Size = new Size(260, 26), DropDownStyle = ComboBoxStyle.DropDownList, Font = UITheme.BodyFont };
            _cmbPaymentMethod.Items.AddRange(new object[] { "Cash", "GCash", "Bank Transfer", "Stripe", "Check" });
            _cmbPaymentMethod.SelectedIndex = 0;

            var lblRef = new Label { Text = "Payment Reference / Receipt #", Font = UITheme.BoldSmallFont, Location = new Point(300, y), AutoSize = true };
            _txtReference = new TextBox { Location = new Point(300, y + 20), Size = new Size(260, 26), Font = UITheme.BodyFont };

            pnlBody.Controls.AddRange(new Control[] { lblMethod, _cmbPaymentMethod, lblRef, _txtReference });
            y += 56;

            // Notes
            var lblNotes = new Label { Text = "Notes / Entitlement Remarks", Font = UITheme.BoldSmallFont, Location = new Point(20, y), AutoSize = true };
            _txtNotes = new TextBox { Location = new Point(20, y + 20), Size = new Size(540, 48), Multiline = true, Font = UITheme.BodyFont };
            pnlBody.Controls.AddRange(new Control[] { lblNotes, _txtNotes });
            y += 80;

            // Pinned Bottom Buttons
            _btnSave = UIComponents.CreateRoundedButton("Register Subscription", UITheme.PrimaryBurgundy, Color.White, 180, 36);
            _btnSave.Location = new Point(24, 11);
            _btnSave.Click += async (s, e) => await SaveSubscriptionAsync();

            _btnCancel = UIComponents.CreateRoundedButton("Cancel", UITheme.TextMuted, Color.White, 100, 36);
            _btnCancel.Location = new Point(214, 11);
            _btnCancel.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };

            pnlBottom.Controls.AddRange(new Control[] { _btnSave, _btnCancel });
            pnlBody.AutoScrollMinSize = new Size(580, y + 20);

            Controls.Add(pnlBody);
            Controls.Add(pnlBottom);
            Controls.Add(pnlTop);
            Controls.SetChildIndex(pnlBody, 0);
            Controls.SetChildIndex(pnlBottom, 1);
            Controls.SetChildIndex(pnlTop, 2);

            Load += async (s, e) => await LoadDataAsync();
        }

        private async System.Threading.Tasks.Task LoadDataAsync()
        {
            _tenants = await _api.GetTenantListAsync();
            _cmbTenant.Items.Clear();
            foreach (var t in _tenants)
            {
                _cmbTenant.Items.Add($"{t.CompanyName} ({t.CompanyCode})");
            }
            if (_cmbTenant.Items.Count > 0) _cmbTenant.SelectedIndex = 0;

            _plans = await _api.GetSubscriptionPlansAsync();
            _cmbPlan.Items.Clear();
            foreach (var p in _plans)
            {
                _cmbPlan.Items.Add($"{p.Name} (₱{p.PriceMonthly:N0}/mo)");
            }
            if (_cmbPlan.Items.Count > 0) _cmbPlan.SelectedIndex = 0;

            UpdateCalculatedAmountAndDates();
        }

        private void UpdateCalculatedAmountAndDates()
        {
            if (_cmbPlan.SelectedIndex < 0 || _cmbPlan.SelectedIndex >= _plans.Count) return;
            var plan = _plans[_cmbPlan.SelectedIndex];
            var isYearly = (_cmbBillingPeriod.SelectedItem?.ToString() ?? "").StartsWith("Yearly", StringComparison.OrdinalIgnoreCase);

            decimal yearlyPrice = plan.PriceYearly > 0 ? plan.PriceYearly : plan.PriceMonthly * 10m;
            decimal savings = Math.Max(0m, (plan.PriceMonthly * 12m) - yearlyPrice);

            decimal targetAmt = isYearly ? yearlyPrice : plan.PriceMonthly;
            _numAmount.Value = Math.Clamp(targetAmt, _numAmount.Minimum, _numAmount.Maximum);
            _dtpEndDate.Value = isYearly ? _dtpStartDate.Value.AddYears(1) : _dtpStartDate.Value.AddMonths(1);
            _lblSavingsHint.Text = isYearly && savings > 0
                ? $"✓ Yearly discount applied: Save ₱{savings:N2} (2 months free)"
                : $"Switch to Yearly to save ₱{savings:N2} (2 months free)";
            _lblSavingsHint.ForeColor = isYearly ? UITheme.SuccessGreen : UITheme.TextMuted;
        }

        private async System.Threading.Tasks.Task SaveSubscriptionAsync()
        {
            if (_cmbTenant.SelectedIndex < 0 || _cmbTenant.SelectedIndex >= _tenants.Count)
            {
                MessageBox.Show(this, "Please select a registered tenant.", "Validation Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (_cmbPlan.SelectedIndex < 0 || _cmbPlan.SelectedIndex >= _plans.Count)
            {
                MessageBox.Show(this, "Please select a subscription plan.", "Validation Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            var tenant = _tenants[_cmbTenant.SelectedIndex];
            var plan = _plans[_cmbPlan.SelectedIndex];

            var dto = new
            {
                companyId = tenant.CompanyId,
                subscriptionPlanId = plan.Id,
                billingPeriod = (_cmbBillingPeriod.SelectedItem?.ToString() ?? "Monthly").StartsWith("Yearly", StringComparison.OrdinalIgnoreCase) ? "Yearly" : "Monthly",
                amount = _numAmount.Value,
                startDate = _dtpStartDate.Value.ToUniversalTime(),
                endDate = _dtpEndDate.Value.ToUniversalTime(),
                paymentStatus = _cmbPaymentStatus.SelectedItem?.ToString() ?? "Paid",
                paymentMethod = _cmbPaymentMethod.SelectedItem?.ToString() ?? "Cash",
                paymentReference = _txtReference.Text.Trim(),
                notes = _txtNotes.Text.Trim()
            };

            _btnSave.Enabled = false;
            try
            {
                var (success, msg) = await _api.CreateTenantSubscriptionAsync(dto);
                if (!success)
                {
                    MessageBox.Show(this, $"Failed to create subscription: {msg}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }

                DialogResult = DialogResult.OK;
                Close();
            }
            finally
            {
                _btnSave.Enabled = true;
            }
        }
    }
}
