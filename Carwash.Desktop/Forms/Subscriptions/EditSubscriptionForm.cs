using System;
using System.Drawing;
using System.Windows.Forms;
using Carwash.Desktop.Models;
using Carwash.Desktop.Services;
using Carwash.Desktop.UI;

namespace Carwash.Desktop.Forms.Subscriptions
{
    public class EditSubscriptionForm : Form
    {
        private readonly ApiClient _api;
        private readonly TenantSubscriptionDto _subscription;

        private ComboBox _cmbBillingPeriod = null!;
        private NumericUpDown _numAmount = null!;
        private DateTimePicker _dtpStartDate = null!;
        private DateTimePicker _dtpEndDate = null!;
        private DateTimePicker _dtpNextBillingDate = null!;
        private ComboBox _cmbStatus = null!;
        private ComboBox _cmbPaymentStatus = null!;
        private TextBox _txtNotes = null!;
        private Button _btnSave = null!;
        private Button _btnCancel = null!;

        public EditSubscriptionForm(ApiClient api, TenantSubscriptionDto subscription)
        {
            _api = api;
            _subscription = subscription;
            InitializeComponent();
        }

        private void InitializeComponent()
        {
            Text = $"Edit Subscription – {_subscription.CompanyName} ({_subscription.PlanName})";
            Size = new Size(640, 620);
            MinimumSize = new Size(600, 480);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.Sizable;
            MaximizeBox = true;
            MinimizeBox = false;
            BackColor = UITheme.CardBg;

            var pnlTop = new Panel { Dock = DockStyle.Top, Height = 64, BackColor = UITheme.DarkBurgundy, Padding = new Padding(20, 12, 20, 12) };
            pnlTop.Controls.Add(new Panel { Dock = DockStyle.Bottom, Height = 2, BackColor = UITheme.GoldAccent });
            var lblTitle = new Label
            {
                Text = $"Edit Subscription #{_subscription.Id}",
                Font = UITheme.HeaderFont,
                ForeColor = UITheme.GoldAccent,
                AutoSize = true,
                Location = new Point(20, 14)
            };
            pnlTop.Controls.Add(lblTitle);

            var pnlBottom = new Panel { Dock = DockStyle.Bottom, Height = 58, BackColor = Color.White, Padding = new Padding(20, 10, 20, 10) };
            pnlBottom.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 1, BackColor = UITheme.SoftBorder });

            var pnlBody = new Panel { Dock = DockStyle.Fill, Padding = new Padding(24, 16, 24, 16), AutoScroll = true };

            int y = 14;

            // Tenant & Plan Info (read-only label)
            var lblTenantInfo = new Label
            {
                Text = $"Tenant: {_subscription.CompanyName} ({_subscription.CompanyCode})   |   Plan: {_subscription.PlanName}",
                Font = UITheme.BoldBodyFont,
                ForeColor = UITheme.PrimaryBurgundy,
                Location = new Point(20, y),
                AutoSize = true
            };
            pnlBody.Controls.Add(lblTenantInfo);
            y += 36;

            // Billing Period & Amount
            var lblBilling = new Label { Text = "Billing Period *", Font = UITheme.BoldSmallFont, Location = new Point(20, y), AutoSize = true };
            _cmbBillingPeriod = new ComboBox { Location = new Point(20, y + 20), Size = new Size(260, 26), DropDownStyle = ComboBoxStyle.DropDownList, Font = UITheme.BodyFont };
            _cmbBillingPeriod.Items.AddRange(new object[] { "Monthly", "Yearly" });
            _cmbBillingPeriod.SelectedItem = _subscription.BillingPeriod;

            var lblAmount = new Label { Text = "Subscription Amount (PHP ₱) *", Font = UITheme.BoldSmallFont, Location = new Point(300, y), AutoSize = true };
            _numAmount = new NumericUpDown { Location = new Point(300, y + 20), Size = new Size(260, 26), DecimalPlaces = 2, Maximum = 10000000, Font = UITheme.BodyFont, Value = _subscription.Amount };

            pnlBody.Controls.AddRange(new Control[] { lblBilling, _cmbBillingPeriod, lblAmount, _numAmount });
            y += 56;

            // Start Date & Expiration Date
            var lblStart = new Label { Text = "Start Date *", Font = UITheme.BoldSmallFont, Location = new Point(20, y), AutoSize = true };
            _dtpStartDate = new DateTimePicker { Location = new Point(20, y + 20), Size = new Size(260, 26), Format = DateTimePickerFormat.Short, Font = UITheme.BodyFont, Value = _subscription.StartDate ?? DateTime.UtcNow };

            var lblEnd = new Label { Text = "Expiration Date *", Font = UITheme.BoldSmallFont, Location = new Point(300, y), AutoSize = true };
            _dtpEndDate = new DateTimePicker { Location = new Point(300, y + 20), Size = new Size(260, 26), Format = DateTimePickerFormat.Short, Font = UITheme.BodyFont, Value = _subscription.EndDate ?? DateTime.UtcNow.AddMonths(1) };

            pnlBody.Controls.AddRange(new Control[] { lblStart, _dtpStartDate, lblEnd, _dtpEndDate });
            y += 56;

            // Next Billing Date & Subscription Status
            var lblNextBill = new Label { Text = "Next Billing Date *", Font = UITheme.BoldSmallFont, Location = new Point(20, y), AutoSize = true };
            _dtpNextBillingDate = new DateTimePicker { Location = new Point(20, y + 20), Size = new Size(260, 26), Format = DateTimePickerFormat.Short, Font = UITheme.BodyFont, Value = _subscription.NextBillingDate ?? _subscription.EndDate ?? DateTime.UtcNow.AddMonths(1) };

            var lblStatus = new Label { Text = "Subscription Status *", Font = UITheme.BoldSmallFont, Location = new Point(300, y), AutoSize = true };
            _cmbStatus = new ComboBox { Location = new Point(300, y + 20), Size = new Size(260, 26), DropDownStyle = ComboBoxStyle.DropDownList, Font = UITheme.BodyFont };
            _cmbStatus.Items.AddRange(new object[] { "Active", "Expired", "Deactivated", "Cancelled" });
            _cmbStatus.SelectedItem = _subscription.Status;

            pnlBody.Controls.AddRange(new Control[] { lblNextBill, _dtpNextBillingDate, lblStatus, _cmbStatus });
            y += 56;

            // Payment Status
            var lblPayStatus = new Label { Text = "Payment Status *", Font = UITheme.BoldSmallFont, Location = new Point(20, y), AutoSize = true };
            _cmbPaymentStatus = new ComboBox { Location = new Point(20, y + 20), Size = new Size(260, 26), DropDownStyle = ComboBoxStyle.DropDownList, Font = UITheme.BodyFont };
            _cmbPaymentStatus.Items.AddRange(new object[] { "Paid", "Pending", "Due", "Overdue" });
            _cmbPaymentStatus.SelectedItem = _subscription.PaymentStatus;
            pnlBody.Controls.AddRange(new Control[] { lblPayStatus, _cmbPaymentStatus });
            y += 56;

            // Notes
            var lblNotes = new Label { Text = "Administrative Remarks / Notes", Font = UITheme.BoldSmallFont, Location = new Point(20, y), AutoSize = true };
            _txtNotes = new TextBox { Location = new Point(20, y + 20), Size = new Size(540, 48), Multiline = true, Font = UITheme.BodyFont };
            pnlBody.Controls.AddRange(new Control[] { lblNotes, _txtNotes });
            y += 76;

            // Historical Preservation Notice
            var lblPreserveNotice = new Label
            {
                Text = "✓ Notice: All historical payments and audit records are strictly preserved.",
                Font = UITheme.SmallFont,
                ForeColor = UITheme.SuccessGreen,
                Location = new Point(20, y),
                AutoSize = true
            };
            pnlBody.Controls.Add(lblPreserveNotice);
            y += 30;

            // Pinned Bottom Buttons
            _btnSave = UIComponents.CreateRoundedButton("Save Changes", UITheme.PrimaryBurgundy, Color.White, 150, 36);
            _btnSave.Location = new Point(24, 11);
            _btnSave.Click += async (s, e) => await SaveChangesAsync();

            _btnCancel = UIComponents.CreateRoundedButton("Cancel", UITheme.TextMuted, Color.White, 100, 36);
            _btnCancel.Location = new Point(184, 11);
            _btnCancel.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };

            pnlBottom.Controls.AddRange(new Control[] { _btnSave, _btnCancel });
            pnlBody.AutoScrollMinSize = new Size(580, y + 20);

            Controls.Add(pnlBody);
            Controls.Add(pnlBottom);
            Controls.Add(pnlTop);
            Controls.SetChildIndex(pnlBody, 0);
            Controls.SetChildIndex(pnlBottom, 1);
            Controls.SetChildIndex(pnlTop, 2);
        }

        private async System.Threading.Tasks.Task SaveChangesAsync()
        {
            var dto = new
            {
                billingPeriod = _cmbBillingPeriod.SelectedItem?.ToString() ?? "Monthly",
                amount = _numAmount.Value,
                startDate = _dtpStartDate.Value.ToUniversalTime(),
                endDate = _dtpEndDate.Value.ToUniversalTime(),
                nextBillingDate = _dtpNextBillingDate.Value.ToUniversalTime(),
                status = _cmbStatus.SelectedItem?.ToString() ?? "Active",
                paymentStatus = _cmbPaymentStatus.SelectedItem?.ToString() ?? "Paid",
                notes = _txtNotes.Text.Trim()
            };

            _btnSave.Enabled = false;
            try
            {
                var (success, msg) = await _api.UpdateTenantSubscriptionAsync(_subscription.Id, dto);
                if (!success)
                {
                    MessageBox.Show(this, $"Failed to update subscription: {msg}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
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
