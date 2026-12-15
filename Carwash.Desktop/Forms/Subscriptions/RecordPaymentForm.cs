using System;
using System.Drawing;
using System.Windows.Forms;
using Carwash.Desktop.Models;
using Carwash.Desktop.Services;
using Carwash.Desktop.UI;

namespace Carwash.Desktop.Forms.Subscriptions
{
    public class RecordPaymentForm : Form
    {
        private readonly ApiClient _api;
        private readonly TenantSubscriptionDto _subscription;

        private NumericUpDown _numAmount = null!;
        private DateTimePicker _dtpPaymentDate = null!;
        private DateTimePicker _dtpDueDate = null!;
        private ComboBox _cmbPaymentStatus = null!;
        private ComboBox _cmbPaymentMethod = null!;
        private TextBox _txtReference = null!;
        private TextBox _txtNotes = null!;
        private Button _btnSave = null!;
        private Button _btnCancel = null!;

        public RecordPaymentForm(ApiClient api, TenantSubscriptionDto subscription)
        {
            _api = api;
            _subscription = subscription;
            InitializeComponent();
        }

        private void InitializeComponent()
        {
            Text = $"Record Subscription Payment – {_subscription.CompanyName}";
            Size = new Size(600, 540);
            MinimumSize = new Size(560, 440);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.Sizable;
            MaximizeBox = true;
            MinimizeBox = false;
            BackColor = UITheme.CardBg;

            var pnlTop = new Panel { Dock = DockStyle.Top, Height = 64, BackColor = UITheme.PrimaryBurgundy, Padding = new Padding(20, 12, 20, 12) };
            pnlTop.Controls.Add(new Panel { Dock = DockStyle.Bottom, Height = 2, BackColor = UITheme.GoldAccent });
            var lblTitle = new Label
            {
                Text = "Record Subscription Payment",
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

            var lblHeader = new Label
            {
                Text = $"Tenant: {_subscription.CompanyName} ({_subscription.CompanyCode})\nPlan: {_subscription.PlanName}   |   Recurring Rate: ₱{_subscription.Amount:N2}",
                Font = UITheme.BoldBodyFont,
                ForeColor = UITheme.PrimaryBurgundy,
                Location = new Point(20, y),
                Size = new Size(500, 36)
            };
            pnlBody.Controls.Add(lblHeader);
            y += 46;

            // Amount & Payment Date
            var lblAmount = new Label { Text = "Amount Paid (PHP ₱) *", Font = UITheme.BoldSmallFont, Location = new Point(20, y), AutoSize = true };
            _numAmount = new NumericUpDown { Location = new Point(20, y + 20), Size = new Size(240, 26), DecimalPlaces = 2, Maximum = 10000000, Font = UITheme.BodyFont, Value = _subscription.Amount };

            var lblPayDate = new Label { Text = "Payment Date *", Font = UITheme.BoldSmallFont, Location = new Point(280, y), AutoSize = true };
            _dtpPaymentDate = new DateTimePicker { Location = new Point(280, y + 20), Size = new Size(240, 26), Format = DateTimePickerFormat.Short, Font = UITheme.BodyFont, Value = DateTime.Now };

            pnlBody.Controls.AddRange(new Control[] { lblAmount, _numAmount, lblPayDate, _dtpPaymentDate });
            y += 56;

            // Due Date & Payment Status
            var lblDueDate = new Label { Text = "Billing Due Date *", Font = UITheme.BoldSmallFont, Location = new Point(20, y), AutoSize = true };
            _dtpDueDate = new DateTimePicker { Location = new Point(20, y + 20), Size = new Size(240, 26), Format = DateTimePickerFormat.Short, Font = UITheme.BodyFont, Value = _subscription.EndDate ?? DateTime.Now.AddDays(7) };

            var lblStatus = new Label { Text = "Payment Status *", Font = UITheme.BoldSmallFont, Location = new Point(280, y), AutoSize = true };
            _cmbPaymentStatus = new ComboBox { Location = new Point(280, y + 20), Size = new Size(240, 26), DropDownStyle = ComboBoxStyle.DropDownList, Font = UITheme.BodyFont };
            _cmbPaymentStatus.Items.AddRange(new object[] { "Paid", "Pending", "Due", "Overdue" });
            _cmbPaymentStatus.SelectedIndex = 0;

            pnlBody.Controls.AddRange(new Control[] { lblDueDate, _dtpDueDate, lblStatus, _cmbPaymentStatus });
            y += 56;

            // Method & Reference
            var lblMethod = new Label { Text = "Payment Method *", Font = UITheme.BoldSmallFont, Location = new Point(20, y), AutoSize = true };
            _cmbPaymentMethod = new ComboBox { Location = new Point(20, y + 20), Size = new Size(240, 26), DropDownStyle = ComboBoxStyle.DropDownList, Font = UITheme.BodyFont };
            _cmbPaymentMethod.Items.AddRange(new object[] { "Cash", "GCash", "Bank Transfer", "Stripe", "Check" });
            _cmbPaymentMethod.SelectedIndex = 0;

            var lblRef = new Label { Text = "Reference / Transaction #", Font = UITheme.BoldSmallFont, Location = new Point(280, y), AutoSize = true };
            _txtReference = new TextBox { Location = new Point(280, y + 20), Size = new Size(240, 26), Font = UITheme.BodyFont };

            pnlBody.Controls.AddRange(new Control[] { lblMethod, _cmbPaymentMethod, lblRef, _txtReference });
            y += 56;

            // Notes
            var lblNotes = new Label { Text = "Payment Notes", Font = UITheme.BoldSmallFont, Location = new Point(20, y), AutoSize = true };
            _txtNotes = new TextBox { Location = new Point(20, y + 20), Size = new Size(500, 42), Multiline = true, Font = UITheme.BodyFont };
            pnlBody.Controls.AddRange(new Control[] { lblNotes, _txtNotes });
            y += 70;

            // Pinned Bottom Buttons
            _btnSave = UIComponents.CreateRoundedButton("Record Payment", UITheme.PrimaryBurgundy, Color.White, 160, 36);
            _btnSave.Location = new Point(24, 11);
            _btnSave.Click += async (s, e) => await SavePaymentAsync();

            _btnCancel = UIComponents.CreateRoundedButton("Cancel", UITheme.TextMuted, Color.White, 100, 36);
            _btnCancel.Location = new Point(194, 11);
            _btnCancel.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };

            pnlBottom.Controls.AddRange(new Control[] { _btnSave, _btnCancel });
            pnlBody.AutoScrollMinSize = new Size(540, y + 20);

            Controls.Add(pnlBody);
            Controls.Add(pnlBottom);
            Controls.Add(pnlTop);
            Controls.SetChildIndex(pnlBody, 0);
            Controls.SetChildIndex(pnlBottom, 1);
            Controls.SetChildIndex(pnlTop, 2);
        }

        private async System.Threading.Tasks.Task SavePaymentAsync()
        {
            var dto = new
            {
                tenantSubscriptionId = _subscription.Id,
                amount = _numAmount.Value,
                paymentDate = _dtpPaymentDate.Value.ToUniversalTime(),
                dueDate = _dtpDueDate.Value.ToUniversalTime(),
                paymentStatus = _cmbPaymentStatus.SelectedItem?.ToString() ?? "Paid",
                paymentMethod = _cmbPaymentMethod.SelectedItem?.ToString() ?? "Cash",
                paymentReference = _txtReference.Text.Trim(),
                notes = _txtNotes.Text.Trim()
            };

            _btnSave.Enabled = false;
            try
            {
                var (success, msg) = await _api.RecordSubscriptionPaymentAsync(_subscription.Id, dto);
                if (!success)
                {
                    MessageBox.Show(this, $"Failed to record payment: {msg}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }

                MessageBox.Show(this, "Payment successfully recorded and added to historical ledger.", "Success", MessageBoxButtons.OK, MessageBoxIcon.Information);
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
