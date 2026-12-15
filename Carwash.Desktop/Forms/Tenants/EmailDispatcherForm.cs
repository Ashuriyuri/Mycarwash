using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
using Carwash.Desktop.Models;
using Carwash.Desktop.Services;
using Carwash.Desktop.UI;

namespace Carwash.Desktop.Forms.Tenants
{
    public partial class EmailDispatcherForm : Form
    {
        private readonly ApiClient _api;
        private readonly int? _initialTenantId;
        private readonly string? _replySubject;
        private readonly string? _replyQuoteBody;
        private readonly string? _overrideRecipient;
        private bool _suppressTemplateApply;
        private List<TenantDto> _tenants = new();

        private ComboBox _cmbTenants = null!;
        private TextBox _txtRecipient = null!;
        private ComboBox _cmbTemplate = null!;
        private TextBox _txtSubject = null!;
        private TextBox _txtBody = null!;
        private TextBox _txtPreview = null!;
        private Label _lblSender = null!;
        private Button _btnSend = null!;
        private DataGridView _gridHistory = null!;
        private TabControl _tabMain = null!;

        public EmailDispatcherForm(
            ApiClient api,
            int? initialTenantId = null,
            string? replySubject = null,
            string? replyQuoteBody = null,
            string? overrideRecipient = null)
        {
            _api = api;
            _initialTenantId = initialTenantId;
            _replySubject = replySubject;
            _replyQuoteBody = replyQuoteBody;
            _overrideRecipient = overrideRecipient;
            InitializeComponent();
            _ = LoadDataAsync();
        }

        private void InitializeComponent()
        {
            Text = string.IsNullOrWhiteSpace(_replySubject)
                ? "Tenant Email Composer & Broadcast Dispatcher"
                : $"Reply to Tenant – {_replySubject}";
            Size = new Size(920, 700);
            MinimumSize = new Size(760, 560);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.Sizable;
            MaximizeBox = true;
            MinimizeBox = false;
            BackColor = UITheme.SurfaceBg;

            // 1. Pinned Top Header
            var pnlTop = new Panel
            {
                Dock = DockStyle.Top,
                Height = 64,
                BackColor = UITheme.PrimaryBurgundy,
                Padding = new Padding(20, 10, 20, 10)
            };
            pnlTop.Controls.Add(new Panel { Dock = DockStyle.Bottom, Height = 2, BackColor = UITheme.GoldAccent });
            var lblHdrTitle = new Label
            {
                Text = string.IsNullOrWhiteSpace(_replySubject)
                    ? "Compose & Dispatch Platform Email"
                    : "Reply to Tenant Administrator",
                Font = UITheme.HeaderFont,
                ForeColor = Color.White,
                Location = new Point(20, 10),
                AutoSize = true,
                UseMnemonic = false
            };
            var lblHdrSub = new Label
            {
                Text = "Send direct replies, billing notices, or platform-wide announcements to Tenant Admins",
                Font = UITheme.SmallFont,
                ForeColor = UITheme.GoldAccent,
                Location = new Point(21, 37),
                AutoSize = true,
                UseMnemonic = false
            };
            pnlTop.Controls.AddRange(new Control[] { lblHdrTitle, lblHdrSub });

            // 2. Pinned Bottom Action Bar
            var pnlBottom = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 58,
                BackColor = Color.White,
                Padding = new Padding(20, 10, 20, 10)
            };
            pnlBottom.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 1, BackColor = UITheme.SoftBorder });

            _btnSend = UIComponents.CreateRoundedButton("✉ Send Email", UITheme.PrimaryBurgundy, Color.White, 155, 36);
            _btnSend.Location = new Point(20, 11);
            _btnSend.Click += async (s, e) => await SendEmailAsync();

            var btnClose = UIComponents.CreateRoundedButton("Close", UITheme.TextMuted, Color.White, 105, 36);
            btnClose.Location = new Point(185, 11);
            btnClose.Click += (s, e) => Close();

            pnlBottom.Controls.AddRange(new Control[] { _btnSend, btnClose });

            // 3. Center TabControl
            _tabMain = new TabControl
            {
                Dock = DockStyle.Fill,
                Font = UITheme.BoldSmallFont,
                Padding = new Point(14, 8)
            };

            var tabCompose = new TabPage("Compose & Dispatch Email")
            {
                BackColor = UITheme.CardBg,
                AutoScroll = true,
                Padding = new Padding(20)
            };

            var pnlComposeScroll = new Panel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                BackColor = UITheme.CardBg,
                Padding = new Padding(22, 14, 22, 18)
            };

            int y = 12;
            Label MakeLabel(string text, int x = 20) => new Label
            {
                Text = text,
                Location = new Point(x, y),
                AutoSize = true,
                Font = UITheme.BoldSmallFont,
                ForeColor = UITheme.TextDark,
                UseMnemonic = false
            };

            _lblSender = new Label
            {
                Text = "Sender: billing@carwashcrm.com (Super Admin Mailbox)",
                Location = new Point(20, y),
                Size = new Size(820, 22),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                Font = UITheme.BoldSmallFont,
                ForeColor = UITheme.PrimaryBurgundy,
                UseMnemonic = false
            };
            pnlComposeScroll.Controls.Add(_lblSender);
            y += 30;

            pnlComposeScroll.Controls.Add(MakeLabel("Target Tenant / Audience:", 20));
            _cmbTenants = new ComboBox
            {
                Location = new Point(20, y + 20),
                Size = new Size(390, 26),
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = UITheme.BodyFont
            };
            _cmbTenants.SelectedIndexChanged += (s, e) => OnTenantSelectionChanged();
            pnlComposeScroll.Controls.Add(_cmbTenants);

            var lblRecip = new Label
            {
                Text = "Recipient Email (Registered Admin):",
                Location = new Point(430, y),
                AutoSize = true,
                Font = UITheme.BoldSmallFont,
                ForeColor = UITheme.TextDark,
                UseMnemonic = false
            };
            pnlComposeScroll.Controls.Add(lblRecip);
            _txtRecipient = new TextBox
            {
                Location = new Point(430, y + 20),
                Size = new Size(410, 26),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                Font = UITheme.BodyFont
            };
            _txtRecipient.TextChanged += (s, e) => UpdatePreview();
            pnlComposeScroll.Controls.Add(_txtRecipient);
            y += 58;

            pnlComposeScroll.Controls.Add(MakeLabel("Email Template:", 20));
            _cmbTemplate = new ComboBox
            {
                Location = new Point(20, y + 20),
                Size = new Size(820, 26),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = UITheme.BodyFont
            };
            _cmbTemplate.Items.AddRange(new object[]
            {
                "Custom / Direct Message",
                "Subscription Expiration in 3 Days",
                "Payment Due Reminder",
                "Subscription Deactivation Notice",
                "Platform Update / Maintenance Notice"
            });
            _cmbTemplate.SelectedIndex = 0;
            _cmbTemplate.SelectedIndexChanged += (s, e) =>
            {
                if (!_suppressTemplateApply) ApplyTemplate();
            };
            pnlComposeScroll.Controls.Add(_cmbTemplate);
            y += 58;

            pnlComposeScroll.Controls.Add(MakeLabel("Subject *:", 20));
            _txtSubject = new TextBox
            {
                Location = new Point(20, y + 20),
                Size = new Size(820, 26),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                Font = UITheme.BodyFont
            };
            _txtSubject.TextChanged += (s, e) => UpdatePreview();
            pnlComposeScroll.Controls.Add(_txtSubject);
            y += 58;

            var tlpEditors = new TableLayoutPanel
            {
                Location = new Point(20, y),
                Size = new Size(820, 240),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom,
                ColumnCount = 2,
                RowCount = 2,
                BackColor = Color.Transparent
            };
            tlpEditors.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58f));
            tlpEditors.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42f));
            tlpEditors.RowStyles.Add(new RowStyle(SizeType.Absolute, 24f));
            tlpEditors.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            var lblBody = new Label { Text = "Message Body *:", Font = UITheme.BoldSmallFont, ForeColor = UITheme.TextDark, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
            var lblPrev = new Label { Text = "Live Dispatch Preview:", Font = UITheme.BoldSmallFont, ForeColor = UITheme.TextMuted, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };

            _txtBody = new TextBox
            {
                Dock = DockStyle.Fill,
                Multiline = true,
                ScrollBars = ScrollBars.Vertical,
                Font = UITheme.BodyFont,
                Margin = new Padding(0, 2, 10, 0)
            };
            _txtBody.TextChanged += (s, e) => UpdatePreview();

            _txtPreview = new TextBox
            {
                Dock = DockStyle.Fill,
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                BackColor = UITheme.LightBg,
                Font = UITheme.SmallFont,
                Margin = new Padding(6, 2, 0, 0)
            };

            tlpEditors.Controls.Add(lblBody, 0, 0);
            tlpEditors.Controls.Add(lblPrev, 1, 0);
            tlpEditors.Controls.Add(_txtBody, 0, 1);
            tlpEditors.Controls.Add(_txtPreview, 1, 1);
            pnlComposeScroll.Controls.Add(tlpEditors);

            pnlComposeScroll.AutoScrollMinSize = new Size(0, y + 255);
            tabCompose.Controls.Add(pnlComposeScroll);
            _tabMain.TabPages.Add(tabCompose);

            // TAB 2: EMAIL HISTORY
            var tabHistory = new TabPage("Recent Dispatch History")
            {
                BackColor = UITheme.CardBg,
                Padding = new Padding(15)
            };

            _gridHistory = UIComponents.CreateModernGrid("No email history records found.");
            _gridHistory.Columns.Add("Direction", "Direction");
            _gridHistory.Columns.Add("Date", "Date & Time");
            _gridHistory.Columns.Add("Tenant", "Tenant");
            _gridHistory.Columns.Add("Recipient", "Recipient / From");
            _gridHistory.Columns.Add("Subject", "Subject");
            _gridHistory.Columns.Add("Type", "Type");
            _gridHistory.Columns.Add("Status", "Status");
            tabHistory.Controls.Add(_gridHistory);

            _tabMain.TabPages.Add(tabHistory);

            Controls.Add(_tabMain);
            Controls.Add(pnlBottom);
            Controls.Add(pnlTop);
            Controls.SetChildIndex(_tabMain, 0);
            Controls.SetChildIndex(pnlBottom, 1);
            Controls.SetChildIndex(pnlTop, 2);
        }

        private async Task LoadDataAsync()
        {
            _tenants = await _api.GetTenantListAsync();
            _cmbTenants.Items.Clear();
            _cmbTenants.Items.Add("🌐 All Active Tenants (Platform Broadcast)");

            int selectedIndex = _initialTenantId.HasValue ? 0 : 0;
            for (int i = 0; i < _tenants.Count; i++)
            {
                var t = _tenants[i];
                _cmbTenants.Items.Add($"{t.CompanyName} ({t.CompanyCode})");
                if (_initialTenantId.HasValue && t.CompanyId == _initialTenantId.Value)
                {
                    selectedIndex = i + 1;
                }
            }

            if (_cmbTenants.Items.Count > 0)
            {
                _suppressTemplateApply = !string.IsNullOrWhiteSpace(_replySubject);
                _cmbTenants.SelectedIndex = selectedIndex;
                _suppressTemplateApply = false;
            }

            if (!string.IsNullOrWhiteSpace(_replySubject))
            {
                _txtSubject.Text = _replySubject.StartsWith("Re:", StringComparison.OrdinalIgnoreCase)
                    ? _replySubject
                    : $"Re: {_replySubject}";
                if (!string.IsNullOrWhiteSpace(_overrideRecipient))
                {
                    _txtRecipient.Text = _overrideRecipient;
                }
                string quote = string.IsNullOrWhiteSpace(_replyQuoteBody)
                    ? ""
                    : $"\r\n\r\n--- Original Tenant Message ---\r\n{_replyQuoteBody}";
                _txtBody.Text = $"Hello,{quote}";
                _txtBody.Focus();
                _txtBody.SelectionStart = 0;
                _txtBody.SelectionLength = 0;
                UpdatePreview();
            }

            await LoadHistoryAsync();
        }

        private async Task LoadHistoryAsync()
        {
            var logs = await _api.GetEmailLogsAsync();
            _gridHistory.Rows.Clear();
            foreach (var l in logs)
            {
                string correspondent = l.Direction == "Incoming"
                    ? (string.IsNullOrWhiteSpace(l.SenderEmail) ? "Tenant Admin" : l.SenderEmail)
                    : l.RecipientEmail;
                _gridHistory.Rows.Add(
                    l.Direction,
                    l.SentAt.ToLocalTime().ToString("yyyy-MM-dd HH:mm"),
                    string.IsNullOrWhiteSpace(l.CompanyName) ? "Platform" : l.CompanyName,
                    correspondent,
                    l.Subject,
                    l.NotificationType,
                    l.Status
                );
            }
        }

        private void OnTenantSelectionChanged()
        {
            if (_cmbTenants.SelectedIndex < 0) return;
            if (_cmbTenants.SelectedIndex == 0)
            {
                _txtRecipient.Text = "All Active Tenant Business Emails";
                _txtRecipient.ReadOnly = true;
            }
            else
            {
                var t = _tenants[_cmbTenants.SelectedIndex - 1];
                _txtRecipient.ReadOnly = false;
                _txtRecipient.Text = !string.IsNullOrWhiteSpace(_overrideRecipient) && _initialTenantId == t.CompanyId
                    ? _overrideRecipient
                    : (t.AdminEmail ?? t.BusinessEmail ?? "admin@carwashcrm.com");
            }

            if (!_suppressTemplateApply && string.IsNullOrWhiteSpace(_replySubject))
            {
                ApplyTemplate();
            }
            UpdatePreview();
        }

        private void ApplyTemplate()
        {
            if (_cmbTenants.SelectedIndex < 0) return;

            bool isBroadcast = _cmbTenants.SelectedIndex == 0;
            TenantDto? t = isBroadcast ? null : _tenants[_cmbTenants.SelectedIndex - 1];
            string targetLabel = isBroadcast ? "Valued Carwash Partner" : t!.CompanyName;
            string planLabel = isBroadcast ? "Carwash CRM" : t!.SubscriptionPlan;

            switch (_cmbTemplate.SelectedIndex)
            {
                case 1:
                    _txtSubject.Text = isBroadcast
                        ? "Notice: Upcoming Carwash CRM Subscription Renewal"
                        : $"Notice: Your Carwash CRM Subscription for '{t!.CompanyName}' Expires in 3 Days";
                    _txtBody.Text = $@"Dear {targetLabel} Administrator,

This is an official courtesy reminder regarding your {planLabel} subscription for Carwash Services CRM.
{(isBroadcast ? "" : $"\r\n• Company: {t!.CompanyName} ({t.CompanyCode})\r\n• Subscription Status: {t.SubscriptionStatus}\r\n• Expiration Date: {(t.SubscriptionEndDate?.ToString("yyyy-MM-dd") ?? "Upcoming")}")}

To prevent any service interruption, please settle your subscription renewal promptly.

Thank you,
Carwash CRM Super Admin Team";
                    break;

                case 2:
                    _txtSubject.Text = $"Payment Reminder: Subscription Settlement ({targetLabel})";
                    _txtBody.Text = $@"Dear {targetLabel} Administrator,

A payment invoice for your {planLabel} subscription is due for settlement.
{(isBroadcast ? "" : $"\r\nAmount Due: ₱{t!.SubscriptionAmount:N2}\r\nDue Date: {(t.SubscriptionEndDate?.ToString("yyyy-MM-dd") ?? "Upon Receipt")}")}

Please review your billing status or reply directly via your Super Admin Mailbox.

Warm regards,
Carwash CRM Platform Billing";
                    break;

                case 3:
                    _txtSubject.Text = $"Important: Subscription Deactivation Alert ({targetLabel})";
                    _txtBody.Text = $@"Dear {targetLabel} Management,

Your {planLabel} subscription status has been marked as Deactivated. All customer records and operational history remain safely preserved. To reactivate your portal access, please contact the Super Admin team.

Sincerely,
Carwash CRM Super Admin Team";
                    break;

                case 4:
                    _txtSubject.Text = "Platform Update & Notice – Carwash CRM";
                    _txtBody.Text = $@"Dear {targetLabel},

We are reaching out with an important platform update from Carwash CRM Super Admin Operations.

[Write announcement details here]

Best regards,
Carwash CRM Super Admin Team";
                    break;

                default:
                    if (string.IsNullOrWhiteSpace(_txtSubject.Text))
                        _txtSubject.Text = isBroadcast ? "Platform Notice – Carwash CRM" : $"Message from Super Admin – {targetLabel}";
                    if (string.IsNullOrWhiteSpace(_txtBody.Text))
                        _txtBody.Text = $"Dear {targetLabel},\r\n\r\n";
                    break;
            }

            UpdatePreview();
        }

        private void UpdatePreview()
        {
            _txtPreview.Text = $"FROM: billing@carwashcrm.com\r\nTO: {_txtRecipient.Text}\r\nSUBJECT: {_txtSubject.Text}\r\n----------------------------------------\r\n{_txtBody.Text}";
        }

        private async Task SendEmailAsync()
        {
            if (_cmbTenants.SelectedIndex < 0)
            {
                MessageBox.Show(this, "Please select a target tenant or Broadcast.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            bool isBroadcast = _cmbTenants.SelectedIndex == 0;
            TenantDto? t = isBroadcast ? null : _tenants[_cmbTenants.SelectedIndex - 1];
            var recipient = _txtRecipient.Text.Trim();
            var subject = _txtSubject.Text.Trim();
            var body = _txtBody.Text.Trim();

            if (string.IsNullOrWhiteSpace(subject) || string.IsNullOrWhiteSpace(body) || (!isBroadcast && string.IsNullOrWhiteSpace(recipient)))
            {
                MessageBox.Show(this, "Recipient email, subject, and message body cannot be empty.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string confirmTarget = isBroadcast ? "ALL Active Tenants" : recipient;
            var confirm = MessageBox.Show(this,
                $"Confirm dispatching email to:\n{confirmTarget}\n\nSubject: {subject}",
                "Confirm Email Dispatch",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);

            if (confirm != DialogResult.Yes) return;

            _btnSend.Enabled = false;
            _btnSend.Text = "Sending...";

            string templateName = _cmbTemplate.SelectedIndex switch
            {
                1 => "ExpirationNotice",
                2 => "PaymentReminder",
                3 => "DeactivationNotice",
                4 => isBroadcast ? "BroadcastNotice" : "PlatformUpdate",
                _ => string.IsNullOrWhiteSpace(_replySubject) ? (isBroadcast ? "BroadcastNotice" : "DirectNotice") : "SuperAdminReply"
            };

            var payload = new
            {
                companyId = isBroadcast ? (int?)null : t!.CompanyId,
                broadcastAllActive = isBroadcast,
                recipientEmail = isBroadcast ? null : recipient,
                emailTemplate = templateName,
                subject,
                body
            };

            var (ok, msg) = await _api.SendSuperAdminMailboxEmailAsync(payload);
            _btnSend.Enabled = true;
            _btnSend.Text = "✉ Send Email";

            if (ok)
            {
                MessageBox.Show(this, $"Email successfully dispatched to {confirmTarget}!", "Email Sent", MessageBoxButtons.OK, MessageBoxIcon.Information);
                DialogResult = DialogResult.OK;
                Close();
            }
            else
            {
                MessageBox.Show(this, $"Failed to send email:\n{msg}", "Email Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                await LoadHistoryAsync();
            }
        }
    }
}
