using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using Carwash.Desktop.Forms.Tenants;
using Carwash.Desktop.Models;
using Carwash.Desktop.Services;
using Carwash.Desktop.UI;

namespace Carwash.Desktop.Views
{
    [System.ComponentModel.DesignerCategory("Code")]
    public class EmailsView : UserControl
    {
        private readonly ApiClient _api;
        private List<EmailLogDto> _allLogs = new();
        private string _activeFolder = "All";
        private EmailLogDto? _selectedEmail;

        private TableLayoutPanel _kpiGrid = null!;
        private Button _btnFolderAll = null!;
        private Button _btnFolderInbox = null!;
        private Button _btnFolderUnread = null!;
        private Button _btnFolderSent = null!;
        private ComboBox _cmbTenantFilter = null!;
        private TextBox _txtSearch = null!;

        private DataGridView _grid = null!;
        private SplitContainer _split = null!;

        // Reading pane controls
        private Label _lblReadSubject = null!;
        private Label _lblReadFrom = null!;
        private Label _lblReadTo = null!;
        private Label _lblReadMeta = null!;
        private TextBox _txtReadBody = null!;
        private Button _btnReply = null!;
        private Button _btnToggleRead = null!;
        private Button _btnPopOut = null!;

        private Button _btnCompose = null!;
        private Button _btnTrigger = null!;
        private Button _btnRefresh = null!;

        public EmailsView(ApiClient api)
        {
            _api = api;
            InitializeLayout();
        }

        private void InitializeLayout()
        {
            Dock = DockStyle.Fill;
            BackColor = UITheme.SurfaceBg;
            UIComponents.EnableDoubleBuffering(this);

            // 1. Header Bar
            var actionsFlow = new FlowLayoutPanel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                WrapContents = false,
                BackColor = UITheme.CardBg,
                Padding = Padding.Empty,
                Margin = Padding.Empty
            };

            _btnCompose = UIComponents.CreateRoundedButton("✉ Compose / Send Email", UITheme.GoldAccent, Color.Black, 185, 36);
            _btnCompose.Margin = new Padding(0, 0, 10, 0);
            _btnCompose.Click += (s, e) => OpenComposeDialog();

            _btnTrigger = UIComponents.CreateRoundedButton("⚡ Run Billing Reminders", UITheme.PrimaryBurgundy, Color.White, 180, 36);
            _btnTrigger.Margin = new Padding(0, 0, 10, 0);
            _btnTrigger.Click += async (s, e) =>
            {
                _btnTrigger.Enabled = false;
                var (ok, msg) = await _api.TriggerBatchRemindersAsync();
                _btnTrigger.Enabled = true;
                MessageBox.Show(this, msg, "Automated Reminder Result", MessageBoxButtons.OK, ok ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
                await LoadEmailsAsync();
            };

            _btnRefresh = UIComponents.CreateRoundedButton("↻ Refresh", UITheme.TextMuted, Color.White, 98, 36);
            _btnRefresh.Margin = Padding.Empty;
            _btnRefresh.Click += async (s, e) => await LoadEmailsAsync();

            actionsFlow.Controls.AddRange(new Control[] { _btnCompose, _btnTrigger, _btnRefresh });

            var topPanel = UIComponents.CreatePageHeader(
                "Tenant Mailbox & Email Center",
                "Receive and read incoming emails from Tenant Admins, reply directly, dispatch notices, and run billing reminders",
                "✉",
                actionsFlow,
                "★ PLATFORM MAILBOX",
                isGoldBadge: true);

            // 2. KPI Strip
            _kpiGrid = UIComponents.CreateKpiGrid(4, 122);
            var kpiHost = new Panel
            {
                Dock = DockStyle.Top,
                Height = _kpiGrid.Height + 14,
                Padding = new Padding(22, 10, 22, 4),
                BackColor = UITheme.SurfaceBg
            };
            kpiHost.Controls.Add(_kpiGrid);

            // 3. Folder & Search Toolbar
            var filterBar = new Panel
            {
                Dock = DockStyle.Top,
                Height = 56,
                BackColor = UITheme.CardBg,
                Padding = new Padding(22, 10, 22, 10),
                AutoScroll = true
            };
            filterBar.Controls.Add(new Panel { Dock = DockStyle.Bottom, Height = 1, BackColor = UITheme.SoftBorder });

            _btnFolderAll = UIComponents.CreateRoundedButton("All Mail", UITheme.PrimaryBurgundy, Color.White, 84, 32);
            _btnFolderAll.Location = new Point(22, 11);
            _btnFolderAll.Click += (s, e) => SetFolderFilter("All");

            _btnFolderInbox = UIComponents.CreateRoundedButton("Inbox (Tenants)", UITheme.MutedRose, UITheme.PrimaryBurgundy, 122, 32, outline: true);
            _btnFolderInbox.Location = new Point(114, 11);
            _btnFolderInbox.Click += (s, e) => SetFolderFilter("Inbox");

            _btnFolderUnread = UIComponents.CreateRoundedButton("Unread", UITheme.MutedRose, UITheme.PrimaryBurgundy, 84, 32, outline: true);
            _btnFolderUnread.Location = new Point(244, 11);
            _btnFolderUnread.Click += (s, e) => SetFolderFilter("Unread");

            _btnFolderSent = UIComponents.CreateRoundedButton("Sent", UITheme.MutedRose, UITheme.PrimaryBurgundy, 78, 32, outline: true);
            _btnFolderSent.Location = new Point(336, 11);
            _btnFolderSent.Click += (s, e) => SetFolderFilter("Sent");

            var lblTenant = new Label { Text = "Tenant:", Location = new Point(428, 17), AutoSize = true, Font = UITheme.BoldSmallFont, ForeColor = UITheme.TextDark };
            _cmbTenantFilter = new ComboBox
            {
                Location = new Point(482, 13),
                Size = new Size(185, 26),
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = UITheme.BodyFont
            };
            _cmbTenantFilter.Items.Add("All Tenants");
            _cmbTenantFilter.SelectedIndex = 0;
            _cmbTenantFilter.SelectedIndexChanged += (s, e) => ApplyFilters();

            _txtSearch = new TextBox
            {
                Location = new Point(679, 13),
                Size = new Size(235, 26),
                Font = UITheme.BodyFont,
                PlaceholderText = "Search subject, tenant, email, body..."
            };
            _txtSearch.TextChanged += (s, e) => ApplyFilters();

            filterBar.Controls.AddRange(new Control[]
            {
                _btnFolderAll, _btnFolderInbox, _btnFolderUnread, _btnFolderSent,
                lblTenant, _cmbTenantFilter, _txtSearch
            });
            UIComponents.ApplyDynamicFilterLayout(filterBar, 22, 10);

            // 4. Master-Detail Workspace (SplitContainer)
            var workspacePanel = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(22, 12, 22, 20),
                BackColor = UITheme.SurfaceBg
            };

            _split = new SplitContainer
            {
                Dock = DockStyle.Fill,
                Orientation = Orientation.Vertical,
                BackColor = UITheme.SurfaceBg,
                SplitterWidth = 8,
                FixedPanel = FixedPanel.None
            };

            void AdjustSplitLayout()
            {
                if (_split.Width > 540)
                {
                    _split.Panel1MinSize = 260;
                    _split.Panel2MinSize = 260;
                    int target = (int)(_split.Width * 0.56);
                    int min = _split.Panel1MinSize;
                    int max = Math.Max(min, _split.Width - _split.Panel2MinSize - _split.SplitterWidth);
                    int clamped = Math.Clamp(target, min, max);
                    if (Math.Abs(_split.SplitterDistance - clamped) > 40)
                    {
                        _split.SplitterDistance = clamped;
                    }
                }
            }

            // Left: Mailbox List
            var listSurface = UIComponents.CreateCardSurface(new Padding(10));
            listSurface.Padding = new Padding(0);
            _grid = UIComponents.CreateModernGrid("No emails found in this mailbox folder.");
            _grid.Columns.Add("Direction", "Direction");
            _grid.Columns["Direction"]!.FillWeight = 62;
            _grid.Columns.Add("Tenant", "Tenant");
            _grid.Columns["Tenant"]!.FillWeight = 95;
            _grid.Columns.Add("Correspondent", "From / To");
            _grid.Columns["Correspondent"]!.FillWeight = 110;
            _grid.Columns.Add("Subject", "Subject");
            _grid.Columns["Subject"]!.FillWeight = 160;
            _grid.Columns.Add("Date", "Date & Time");
            _grid.Columns["Date"]!.FillWeight = 85;
            _grid.Columns.Add("Status", "Status");
            _grid.Columns["Status"]!.FillWeight = 62;

            _grid.SelectionChanged += async (s, e) => await OnSelectedEmailChangedAsync();
            _grid.CellDoubleClick += (s, e) =>
            {
                if (e.RowIndex >= 0) OpenPopOutReader();
            };

            UIComponents.GetCardInner(listSurface).Controls.Add(_grid);
            _split.Panel1.Controls.Add(listSurface);

            // Right: Email Reading & Reply Pane
            var readSurface = UIComponents.CreateCardSurface(new Padding(0));
            readSurface.Padding = new Padding(0);
            var readInner = UIComponents.GetCardInner(readSurface);

            var pnlReadHeader = new Panel
            {
                Dock = DockStyle.Top,
                Height = 124,
                BackColor = UITheme.HeaderTintBg,
                Padding = new Padding(16, 12, 16, 10)
            };
            pnlReadHeader.Controls.Add(new Panel { Dock = DockStyle.Bottom, Height = 1, BackColor = UITheme.SoftBorder });

            _lblReadSubject = new Label
            {
                Text = "Select an email to read",
                Font = UITheme.SubHeaderFont,
                ForeColor = UITheme.PrimaryBurgundy,
                Location = new Point(16, 10),
                Size = new Size(380, 26),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                AutoEllipsis = true,
                UseMnemonic = false
            };
            _lblReadFrom = new Label
            {
                Text = "From: —",
                Font = UITheme.BoldSmallFont,
                ForeColor = UITheme.TextDark,
                Location = new Point(16, 40),
                Size = new Size(380, 20),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                AutoEllipsis = true,
                UseMnemonic = false
            };
            _lblReadTo = new Label
            {
                Text = "To: —",
                Font = UITheme.SmallFont,
                ForeColor = UITheme.TextMuted,
                Location = new Point(16, 62),
                Size = new Size(380, 20),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                AutoEllipsis = true,
                UseMnemonic = false
            };
            _lblReadMeta = new Label
            {
                Text = "Tenant: —",
                Font = UITheme.SmallFont,
                ForeColor = UITheme.TextMuted,
                Location = new Point(16, 84),
                Size = new Size(380, 22),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                AutoEllipsis = true,
                UseMnemonic = false
            };
            pnlReadHeader.Controls.AddRange(new Control[] { _lblReadSubject, _lblReadFrom, _lblReadTo, _lblReadMeta });

            var pnlReadActions = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 54,
                BackColor = Color.White,
                Padding = new Padding(14, 9, 14, 9)
            };
            pnlReadActions.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 1, BackColor = UITheme.SoftBorder });

            var readActionFlow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                WrapContents = false,
                AutoScroll = true,
                BackColor = Color.White,
                Padding = Padding.Empty
            };

            _btnReply = UIComponents.CreateRoundedButton("↩ Reply", UITheme.PrimaryBurgundy, Color.White, 110, 34);
            _btnReply.Margin = new Padding(0, 0, 8, 0);
            _btnReply.Enabled = false;
            _btnReply.Click += (s, e) => OpenReplyDialog();

            _btnToggleRead = UIComponents.CreateRoundedButton("● Mark Unread", UITheme.GoldAccent, Color.Black, 120, 34);
            _btnToggleRead.Margin = new Padding(0, 0, 8, 0);
            _btnToggleRead.Enabled = false;
            _btnToggleRead.Click += async (s, e) => await ToggleSelectedReadStateAsync();

            _btnPopOut = UIComponents.CreateRoundedButton("🗔 Full View", UITheme.TextMuted, Color.White, 110, 34);
            _btnPopOut.Margin = Padding.Empty;
            _btnPopOut.Enabled = false;
            _btnPopOut.Click += (s, e) => OpenPopOutReader();

            readActionFlow.Controls.AddRange(new Control[] { _btnReply, _btnToggleRead, _btnPopOut });
            pnlReadActions.Controls.Add(readActionFlow);

            var pnlReadBodyHost = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.White,
                Padding = new Padding(16, 14, 16, 14)
            };
            _txtReadBody = new TextBox
            {
                Dock = DockStyle.Fill,
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                WordWrap = true,
                BorderStyle = BorderStyle.None,
                BackColor = Color.White,
                Font = UITheme.BodyFont,
                ForeColor = UITheme.TextDark,
                Text = "Select an email from the list on the left to inspect its full contents or reply directly to the Tenant Administrator."
            };
            pnlReadBodyHost.Controls.Add(_txtReadBody);

            readInner.Controls.Add(pnlReadBodyHost);
            readInner.Controls.Add(pnlReadActions);
            readInner.Controls.Add(pnlReadHeader);
            readInner.Controls.SetChildIndex(pnlReadBodyHost, 0);
            readInner.Controls.SetChildIndex(pnlReadActions, 1);
            readInner.Controls.SetChildIndex(pnlReadHeader, 2);

            _split.Panel2.Controls.Add(readSurface);
            workspacePanel.Controls.Add(_split);

            Controls.Add(workspacePanel);
            Controls.Add(filterBar);
            Controls.Add(kpiHost);
            Controls.Add(topPanel);
            Controls.SetChildIndex(workspacePanel, 0);
            Controls.SetChildIndex(filterBar, 1);
            Controls.SetChildIndex(kpiHost, 2);
            Controls.SetChildIndex(topPanel, 3);

            Resize += (s, e) => AdjustSplitLayout();
            Load += async (s, e) =>
            {
                AdjustSplitLayout();
                await LoadEmailsAsync();
            };
        }

        protected override async void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if (Visible)
            {
                await LoadEmailsAsync();
            }
        }

        public void SetFolderFilter(string folder)
        {
            _activeFolder = folder;

            void StyleBtn(Button b, bool active)
            {
                b.BackColor = active ? UITheme.PrimaryBurgundy : UITheme.MutedRose;
                b.ForeColor = active ? Color.White : UITheme.PrimaryBurgundy;
                b.Invalidate();
            }

            StyleBtn(_btnFolderAll, folder == "All");
            StyleBtn(_btnFolderInbox, folder == "Inbox");
            StyleBtn(_btnFolderUnread, folder == "Unread");
            StyleBtn(_btnFolderSent, folder == "Sent");

            ApplyFilters();
        }

        public async Task LoadEmailsAsync()
        {
            _allLogs = await _api.GetEmailLogsAsync();
            PopulateTenantFilterOptions();
            UpdateKpiCards();
            ApplyFilters();
        }

        private void PopulateTenantFilterOptions()
        {
            string? current = _cmbTenantFilter.SelectedItem?.ToString();
            var names = _allLogs
                .Select(l => string.IsNullOrWhiteSpace(l.CompanyName) ? "Platform / System" : l.CompanyName)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(n => n)
                .ToList();

            _cmbTenantFilter.Items.Clear();
            _cmbTenantFilter.Items.Add("All Tenants");
            foreach (var n in names) _cmbTenantFilter.Items.Add(n);

            if (!string.IsNullOrEmpty(current) && _cmbTenantFilter.Items.Contains(current))
                _cmbTenantFilter.SelectedItem = current;
            else
                _cmbTenantFilter.SelectedIndex = 0;
        }

        private void UpdateKpiCards()
        {
            _kpiGrid.Controls.Clear();
            int totalInbox = _allLogs.Count(x => x.Direction == "Incoming");
            int unreadInbox = _allLogs.Count(x => x.Direction == "Incoming" && !x.IsRead);
            int totalSent = _allLogs.Count(x => x.Direction != "Incoming");
            int failed = _allLogs.Count(x => x.Status.Equals("Failed", StringComparison.OrdinalIgnoreCase));

            _kpiGrid.Controls.Add(UIComponents.CreateKpiCard("Tenant Inbox", totalInbox.ToString(), "Incoming Tenant Admin emails", UITheme.PrimaryBurgundy, "📥", () => SetFolderFilter("Inbox")), 0, 0);
            _kpiGrid.Controls.Add(UIComponents.CreateKpiCard("Unread Inquiries", unreadInbox.ToString(), unreadInbox > 0 ? "Requires Super Admin review" : "All tenant emails read", unreadInbox > 0 ? UITheme.WarningAmber : UITheme.SuccessGreen, "●", () => SetFolderFilter("Unread")), 1, 0);
            _kpiGrid.Controls.Add(UIComponents.CreateKpiCard("Sent & Dispatched", totalSent.ToString(), "Replies, notices & reminders", UITheme.InfoBlue, "✉", () => SetFolderFilter("Sent")), 2, 0);
            _kpiGrid.Controls.Add(UIComponents.CreateKpiCard("Delivery Health", failed == 0 ? "100% OK" : $"{failed} Failed", $"{_allLogs.Count} total platform logs", failed == 0 ? UITheme.SuccessGreen : UITheme.DangerRed, "✓", () => SetFolderFilter("All")), 3, 0);
        }

        private void ApplyFilters()
        {
            string q = _txtSearch.Text.Trim();
            string tenantFilter = _cmbTenantFilter.SelectedItem?.ToString() ?? "All Tenants";

            var filtered = _allLogs.AsEnumerable();

            if (_activeFolder == "Inbox")
                filtered = filtered.Where(x => x.Direction == "Incoming");
            else if (_activeFolder == "Unread")
                filtered = filtered.Where(x => x.Direction == "Incoming" && !x.IsRead);
            else if (_activeFolder == "Sent")
                filtered = filtered.Where(x => x.Direction != "Incoming");

            if (tenantFilter != "All Tenants")
            {
                filtered = filtered.Where(x =>
                    (string.IsNullOrWhiteSpace(x.CompanyName) ? "Platform / System" : x.CompanyName)
                    .Equals(tenantFilter, StringComparison.OrdinalIgnoreCase));
            }

            if (!string.IsNullOrWhiteSpace(q))
            {
                filtered = filtered.Where(x =>
                    x.Subject.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                    (x.Body?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false) ||
                    x.CompanyName.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                    x.SenderEmail.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                    x.RecipientEmail.Contains(q, StringComparison.OrdinalIgnoreCase));
            }

            int? prevId = _selectedEmail?.Id;
            _grid.Rows.Clear();

            foreach (var item in filtered)
            {
                string tenantLabel = string.IsNullOrWhiteSpace(item.CompanyName) ? "Platform" : item.CompanyName;
                string correspondent = item.Direction == "Incoming" ? item.SenderEmail : item.RecipientEmail;
                string subj = (item.Direction == "Incoming" && !item.IsRead)
                    ? $"● [UNREAD] {item.Subject}"
                    : item.Subject;

                int idx = _grid.Rows.Add(
                    item.Direction,
                    tenantLabel,
                    correspondent,
                    subj,
                    item.SentAt.ToLocalTime().ToString("yyyy-MM-dd HH:mm"),
                    item.Status);

                var row = _grid.Rows[idx];
                row.Tag = item;
                if (item.Direction == "Incoming" && !item.IsRead)
                {
                    row.DefaultCellStyle.Font = UITheme.BoldBodyFont;
                    row.DefaultCellStyle.ForeColor = UITheme.PrimaryBurgundy;
                }
            }

            if (prevId.HasValue)
            {
                foreach (DataGridViewRow r in _grid.Rows)
                {
                    if (r.Tag is EmailLogDto dto && dto.Id == prevId.Value)
                    {
                        r.Selected = true;
                        break;
                    }
                }
            }

            if (_grid.Rows.Count == 0)
            {
                ClearReadingPane();
            }
        }

        private void ClearReadingPane()
        {
            _selectedEmail = null;
            _lblReadSubject.Text = "No email selected";
            _lblReadFrom.Text = "From: —";
            _lblReadTo.Text = "To: —";
            _lblReadMeta.Text = "Tenant: —";
            _txtReadBody.Text = "Select an email on the left to inspect its full contents or compose a new message.";
            _btnReply.Enabled = false;
            _btnToggleRead.Enabled = false;
            _btnPopOut.Enabled = false;
        }

        private async Task OnSelectedEmailChangedAsync()
        {
            if (_grid.SelectedRows.Count == 0 || _grid.SelectedRows[0].Tag is not EmailLogDto item)
            {
                return;
            }

            _selectedEmail = item;
            _lblReadSubject.Text = item.Subject;
            _lblReadFrom.Text = $"From: {item.SenderEmail}";
            _lblReadTo.Text = $"To: {item.RecipientEmail}";
            string tenantInfo = string.IsNullOrWhiteSpace(item.CompanyName) ? "Platform" : item.CompanyName;
            _lblReadMeta.Text = $"Tenant: {tenantInfo}  •  Type: {item.NotificationType}  •  {item.SentAt.ToLocalTime():MMM dd, yyyy hh:mm tt}  •  Status: {item.Status}";
            _txtReadBody.Text = string.IsNullOrWhiteSpace(item.Body)
                ? (item.ErrorMessage ?? "(No message body recorded.)")
                : item.Body;

            _btnReply.Enabled = item.CompanyId.HasValue && item.CompanyId.Value > 0;
            _btnToggleRead.Enabled = item.Direction == "Incoming";
            _btnToggleRead.Text = item.IsRead ? "● Mark Unread" : "✓ Mark Read";
            _btnPopOut.Enabled = true;

            if (item.Direction == "Incoming" && !item.IsRead)
            {
                var (ok, _) = await _api.MarkSuperAdminEmailReadAsync(item.Id, true);
                if (ok)
                {
                    item.IsRead = true;
                    item.Status = "Read";
                    if (_grid.SelectedRows.Count > 0 && _grid.SelectedRows[0].Tag is EmailLogDto rowDto && rowDto.Id == item.Id)
                    {
                        var row = _grid.SelectedRows[0];
                        row.Cells["Subject"].Value = item.Subject;
                        row.Cells["Status"].Value = "Read";
                        row.DefaultCellStyle.Font = UITheme.BodyFont;
                        row.DefaultCellStyle.ForeColor = UITheme.TextDark;
                    }
                    _lblReadMeta.Text = $"Tenant: {tenantInfo}  •  Type: {item.NotificationType}  •  {item.SentAt.ToLocalTime():MMM dd, yyyy hh:mm tt}  •  Status: Read";
                    _btnToggleRead.Text = "● Mark Unread";
                    UpdateKpiCards();
                }
            }
        }

        private async Task ToggleSelectedReadStateAsync()
        {
            if (_selectedEmail == null || _selectedEmail.Direction != "Incoming") return;
            bool nextRead = !_selectedEmail.IsRead;
            var (ok, _) = await _api.MarkSuperAdminEmailReadAsync(_selectedEmail.Id, nextRead);
            if (ok)
            {
                _selectedEmail.IsRead = nextRead;
                _selectedEmail.Status = nextRead ? "Read" : "Delivered";
                UpdateKpiCards();
                ApplyFilters();
            }
        }

        private void OpenComposeDialog()
        {
            int? targetCompanyId = _selectedEmail?.CompanyId;
            using var dlg = new EmailDispatcherForm(_api, targetCompanyId);
            if (dlg.ShowDialog(this) == DialogResult.OK)
            {
                _ = LoadEmailsAsync();
            }
        }

        private void OpenReplyDialog()
        {
            if (_selectedEmail == null || !_selectedEmail.CompanyId.HasValue) return;
            string replyTarget = _selectedEmail.Direction == "Incoming"
                ? _selectedEmail.SenderEmail
                : _selectedEmail.RecipientEmail;

            using var dlg = new EmailDispatcherForm(
                _api,
                _selectedEmail.CompanyId.Value,
                _selectedEmail.Subject,
                _selectedEmail.Body,
                replyTarget);
            if (dlg.ShowDialog(this) == DialogResult.OK)
            {
                _ = LoadEmailsAsync();
            }
        }

        private void OpenPopOutReader()
        {
            if (_selectedEmail == null) return;
            var item = _selectedEmail;

            using var dlg = new Form
            {
                Text = $"Email – {item.Subject}",
                Size = new Size(720, 560),
                MinimumSize = new Size(540, 420),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.Sizable,
                MaximizeBox = true,
                BackColor = UITheme.CardBg
            };

            var pnlTop = new Panel { Dock = DockStyle.Top, Height = 104, BackColor = UITheme.HeaderTintBg, Padding = new Padding(18, 12, 18, 10) };
            pnlTop.Controls.Add(new Panel { Dock = DockStyle.Bottom, Height = 2, BackColor = UITheme.GoldAccent });
            pnlTop.Controls.Add(new Label { Text = item.Subject, Font = UITheme.SubHeaderFont, ForeColor = UITheme.PrimaryBurgundy, Location = new Point(18, 10), Size = new Size(660, 26), Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right, AutoEllipsis = true, UseMnemonic = false });
            pnlTop.Controls.Add(new Label { Text = $"From: {item.SenderEmail}    →    To: {item.RecipientEmail}", Font = UITheme.BoldSmallFont, ForeColor = UITheme.TextDark, Location = new Point(18, 42), AutoSize = true, UseMnemonic = false });
            pnlTop.Controls.Add(new Label { Text = $"Tenant: {item.CompanyName}  •  Sent: {item.SentAt.ToLocalTime():MMM dd, yyyy hh:mm tt}  •  Status: {item.Status}", Font = UITheme.SmallFont, ForeColor = UITheme.TextMuted, Location = new Point(18, 68), AutoSize = true, UseMnemonic = false });

            var pnlBottom = new Panel { Dock = DockStyle.Bottom, Height = 56, BackColor = Color.White, Padding = new Padding(16, 10, 16, 10) };
            pnlBottom.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 1, BackColor = UITheme.SoftBorder });
            if (item.CompanyId.HasValue && item.CompanyId.Value > 0)
            {
                var btnDlgReply = UIComponents.CreateRoundedButton("↩ Reply to Tenant", UITheme.PrimaryBurgundy, Color.White, 150, 34);
                btnDlgReply.Location = new Point(16, 11);
                btnDlgReply.Click += (s, e) => { dlg.Close(); OpenReplyDialog(); };
                pnlBottom.Controls.Add(btnDlgReply);
            }
            var btnDlgClose = UIComponents.CreateRoundedButton("Close", UITheme.TextMuted, Color.White, 100, 34);
            btnDlgClose.Location = new Point(dlg.ClientSize.Width - 116, 11);
            btnDlgClose.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnDlgClose.Click += (s, e) => dlg.Close();
            pnlBottom.Controls.Add(btnDlgClose);

            var pnlBody = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Padding = new Padding(18) };
            var txt = new TextBox
            {
                Dock = DockStyle.Fill,
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                BorderStyle = BorderStyle.None,
                BackColor = Color.White,
                Font = UITheme.BodyFont,
                Text = item.Body ?? item.ErrorMessage ?? ""
            };
            pnlBody.Controls.Add(txt);

            dlg.Controls.Add(pnlBody);
            dlg.Controls.Add(pnlBottom);
            dlg.Controls.Add(pnlTop);
            dlg.Controls.SetChildIndex(pnlBody, 0);
            dlg.Controls.SetChildIndex(pnlBottom, 1);
            dlg.Controls.SetChildIndex(pnlTop, 2);
            dlg.ShowDialog(this);
        }
    }
}
