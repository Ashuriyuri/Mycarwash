using System;
using System.Drawing;
using System.Windows.Forms;
using Carwash.Desktop.Models;
using Carwash.Desktop.Services;
using Carwash.Desktop.UI;

namespace Carwash.Desktop.Forms.Subscriptions
{
    public class SubscriptionDetailsForm : Form
    {
        private readonly ApiClient _api;
        private readonly int _subscriptionId;
        private TenantSubscriptionDto? _sub;

        private Label _lblTenant = null!;
        private Label _lblPlan = null!;
        private Label _lblAmount = null!;
        private Label _lblDates = null!;
        private Label _lblStatus = null!;
        private Label _lblBranches = null!;
        private Label _lblModules = null!;
        private DataGridView _gridPayments = null!;
        private Button _btnRecordPayment = null!;
        private Button _btnClose = null!;

        public SubscriptionDetailsForm(ApiClient api, int subscriptionId)
        {
            _api = api;
            _subscriptionId = subscriptionId;
            InitializeComponent();
        }

        private void InitializeComponent()
        {
            Text = "Subscription Details & Payment History";
            Size = new Size(880, 680);
            MinimumSize = new Size(760, 540);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.Sizable;
            MaximizeBox = true;
            MinimizeBox = false;
            BackColor = UITheme.SurfaceBg;

            var pnlTop = new Panel { Dock = DockStyle.Top, Height = 64, BackColor = UITheme.PrimaryBurgundy, Padding = new Padding(20, 12, 20, 12) };
            pnlTop.Controls.Add(new Panel { Dock = DockStyle.Bottom, Height = 2, BackColor = UITheme.GoldAccent });
            var lblTitle = new Label
            {
                Text = "Tenant Subscription Telemetry & Ledger",
                Font = UITheme.HeaderFont,
                ForeColor = Color.White,
                AutoSize = true,
                Location = new Point(20, 14)
            };
            pnlTop.Controls.Add(lblTitle);

            var pnlBottom = new Panel { Dock = DockStyle.Bottom, Height = 58, BackColor = Color.White, Padding = new Padding(20, 10, 20, 10) };
            pnlBottom.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 1, BackColor = UITheme.SoftBorder });

            _btnClose = UIComponents.CreateRoundedButton("Close", UITheme.TextMuted, Color.White, 110, 36);
            _btnClose.Dock = DockStyle.Right;
            _btnClose.Click += (s, e) => Close();
            pnlBottom.Controls.Add(_btnClose);

            var pnlBody = new Panel { Dock = DockStyle.Fill, Padding = new Padding(22, 14, 22, 14), AutoScroll = true, BackColor = UITheme.SurfaceBg };

            // Overview Card
            var pnlCard = new Panel
            {
                Dock = DockStyle.Top,
                Height = 178,
                BackColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle,
                Padding = new Padding(16)
            };

            _lblTenant = new Label { Location = new Point(16, 12), Size = new Size(370, 24), Font = UITheme.BoldBodyFont, ForeColor = UITheme.PrimaryBurgundy, Text = "Tenant: Loading..." };
            _lblPlan = new Label { Location = new Point(400, 12), Size = new Size(390, 24), Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right, Font = UITheme.BoldBodyFont, ForeColor = UITheme.DarkBurgundy, Text = "Plan: Loading..." };

            _lblAmount = new Label { Location = new Point(16, 42), Size = new Size(370, 24), Font = UITheme.BodyFont, Text = "Billing: Loading..." };
            _lblDates = new Label { Location = new Point(400, 42), Size = new Size(390, 24), Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right, Font = UITheme.BodyFont, Text = "Dates: Loading..." };

            _lblStatus = new Label { Location = new Point(16, 72), Size = new Size(370, 24), Font = UITheme.BodyFont, Text = "Status: Loading..." };
            _lblBranches = new Label { Location = new Point(400, 72), Size = new Size(390, 24), Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right, Font = UITheme.BodyFont, Text = "Branch Limits: Loading..." };

            _lblModules = new Label { Location = new Point(16, 102), Size = new Size(770, 62), Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right, Font = UITheme.SmallFont, ForeColor = UITheme.TextDark, Text = "Modules: Loading..." };

            pnlCard.Controls.AddRange(new Control[] { _lblTenant, _lblPlan, _lblAmount, _lblDates, _lblStatus, _lblBranches, _lblModules });

            // Payment History Header & Actions
            var pnlLedgerHdr = new Panel { Dock = DockStyle.Top, Height = 48, BackColor = UITheme.SurfaceBg, Padding = new Padding(0, 10, 0, 4) };
            var lblLedger = new Label
            {
                Text = "Historical Payment Records (Preserved Audit Ledger)",
                Font = UITheme.SubHeaderFont,
                ForeColor = UITheme.TextDark,
                Location = new Point(0, 14),
                AutoSize = true
            };
            _btnRecordPayment = UIComponents.CreateRoundedButton("+ Record Payment", UITheme.PrimaryBurgundy, Color.White, 160, 32);
            _btnRecordPayment.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _btnRecordPayment.Location = new Point(660, 10);
            _btnRecordPayment.Click += (s, e) => OpenRecordPaymentDialog();
            pnlLedgerHdr.Controls.AddRange(new Control[] { lblLedger, _btnRecordPayment });

            // Payments Grid
            var pnlGridHost = new Panel { Dock = DockStyle.Fill, BackColor = UITheme.CardBg, Padding = new Padding(8) };
            _gridPayments = UIComponents.CreateModernGrid("No payment records found.");
            _gridPayments.Columns.Add("ID", "Payment #");
            _gridPayments.Columns["ID"]!.FillWeight = 55;
            _gridPayments.Columns.Add("Amount", "Amount (PHP)");
            _gridPayments.Columns["Amount"]!.FillWeight = 90;
            _gridPayments.Columns.Add("DueDate", "Due Date");
            _gridPayments.Columns["DueDate"]!.FillWeight = 90;
            _gridPayments.Columns.Add("PayDate", "Payment Date");
            _gridPayments.Columns["PayDate"]!.FillWeight = 90;
            _gridPayments.Columns.Add("Status", "PaymentStatus");
            _gridPayments.Columns["Status"]!.HeaderText = "Payment Status";
            _gridPayments.Columns["Status"]!.FillWeight = 85;
            _gridPayments.Columns.Add("Method", "Method");
            _gridPayments.Columns["Method"]!.FillWeight = 80;
            _gridPayments.Columns.Add("Reference", "Reference / Receipt");
            _gridPayments.Columns["Reference"]!.FillWeight = 110;

            pnlGridHost.Controls.Add(_gridPayments);

            pnlBody.Controls.Add(pnlGridHost);
            pnlBody.Controls.Add(pnlLedgerHdr);
            pnlBody.Controls.Add(pnlCard);
            pnlBody.Controls.SetChildIndex(pnlGridHost, 0);
            pnlBody.Controls.SetChildIndex(pnlLedgerHdr, 1);
            pnlBody.Controls.SetChildIndex(pnlCard, 2);

            Controls.Add(pnlBody);
            Controls.Add(pnlBottom);
            Controls.Add(pnlTop);
            Controls.SetChildIndex(pnlBody, 0);
            Controls.SetChildIndex(pnlBottom, 1);
            Controls.SetChildIndex(pnlTop, 2);

            Load += async (s, e) => await LoadDetailsAsync();
        }

        private async System.Threading.Tasks.Task LoadDetailsAsync()
        {
            _sub = await _api.GetTenantSubscriptionByIdAsync(_subscriptionId);
            if (_sub == null)
            {
                MessageBox.Show(this, "Failed to load subscription details.", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                Close();
                return;
            }

            _lblTenant.Text = $"Tenant: {_sub.CompanyName} ({_sub.CompanyCode})";
            _lblPlan.Text = $"Plan: {_sub.PlanName} ({_sub.PlanCode})";
            _lblAmount.Text = $"Recurring: ₱{_sub.Amount:N2} / {_sub.BillingPeriod}";
            _lblDates.Text = $"Period: {_sub.StartDate?.ToString("yyyy-MM-dd")}  →  Expires: {_sub.EndDate?.ToString("yyyy-MM-dd")} ({_sub.DaysRemaining} days remaining)";
            _lblStatus.Text = $"Subscription Status: {_sub.Status}   |   Payment: {_sub.PaymentStatus}";
            _lblBranches.Text = $"Branch Quota: {_sub.BranchCount} / {_sub.MaxBranches} branch(es)";
            _lblModules.Text = $"Included Modules: {string.Join(" • ", _sub.IncludedModules)}";

            _gridPayments.Rows.Clear();
            foreach (var p in _sub.Payments)
            {
                _gridPayments.Rows.Add(
                    $"PAY-{p.Id:D4}",
                    $"₱{p.Amount:N2}",
                    p.DueDate.ToString("yyyy-MM-dd"),
                    p.PaymentDate?.ToString("yyyy-MM-dd") ?? "Pending",
                    p.PaymentStatus,
                    p.PaymentMethod ?? "Cash",
                    p.PaymentReference ?? "—"
                );
            }
        }

        private void OpenRecordPaymentDialog()
        {
            if (_sub == null) return;
            using var dlg = new RecordPaymentForm(_api, _sub);
            if (dlg.ShowDialog(this) == DialogResult.OK)
            {
                _ = LoadDetailsAsync();
            }
        }
    }
}
