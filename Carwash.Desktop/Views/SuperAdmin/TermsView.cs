using System;
using System.Drawing;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows.Forms;
using Carwash.Desktop.Services;
using Carwash.Desktop.UI;

namespace Carwash.Desktop.Views
{
    [System.ComponentModel.DesignerCategory("Code")]
    public class TermsView : UserControl
    {
        private readonly ApiClient _api;
        private DataGridView _grid = null!;
        private Button _btnDraft = null!;
        private Button _btnPublish = null!;
        private Button _btnRefresh = null!;

        public TermsView(ApiClient api)
        {
            _api = api;
            InitializeLayout();
        }

        private void InitializeLayout()
        {
            Dock = DockStyle.Fill;
            BackColor = UITheme.SurfaceBg;
            UIComponents.EnableDoubleBuffering(this);

            var topPanel = UIComponents.CreatePageHeader(
                "Terms & Conditions Management & Versioning",
                "Draft, publish, and track tenant compliance acceptances across Master Services Agreement versions",
                "📄");

            var toolbar = new Panel
            {
                Dock = DockStyle.Top,
                Height = 56,
                Padding = new Padding(22, 10, 22, 10),
                BackColor = UITheme.CardBg,
                AutoScroll = true
            };
            toolbar.Controls.Add(new Panel { Dock = DockStyle.Bottom, Height = 1, BackColor = UITheme.SoftBorder });

            _btnDraft = UIComponents.CreateRoundedButton("+ Draft New Version", UITheme.PrimaryBurgundy, Color.White, 165, 34);
            _btnDraft.Location = new Point(22, 11);
            _btnDraft.Click += (s, e) => ShowDraftDialog();

            _btnPublish = UIComponents.CreateRoundedButton("Publish Selected", UITheme.DarkBurgundy, UITheme.GoldAccent, 145, 34);
            _btnPublish.Location = new Point(197, 11);
            _btnPublish.Click += async (s, e) => await PublishSelectedVersionAsync();

            var btnReadTerms = UIComponents.CreateRoundedButton("👁 Read Terms", UITheme.InfoBlue, Color.White, 130, 34);
            btnReadTerms.Location = new Point(352, 11);
            btnReadTerms.Click += (s, e) => ShowReadTermsDialog();

            var btnAcceptances = UIComponents.CreateRoundedButton("View Acceptances", UITheme.SuccessGreen, Color.White, 150, 34);
            btnAcceptances.Location = new Point(492, 11);
            btnAcceptances.Click += async (s, e) =>
            {
                if (_grid.SelectedRows.Count == 0)
                {
                    MessageBox.Show(this, "Select a Terms version to view tenant acceptances.", "Select Version", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                int id = Convert.ToInt32(_grid.SelectedRows[0].Cells["ID"].Value);
                string ver = _grid.SelectedRows[0].Cells["Version"].Value?.ToString() ?? "";
                var accs = await _api.GetTermsAcceptancesAsync(id);
                var accSize = UIComponents.GetProportionalDialogSize(this, 0.68, 0.68, minW: 820, minH: 520, maxW: 1280, maxH: 820);
                using var dlg = new Form
                {
                    Text = $"Tenant Acceptances - Terms v{ver}",
                    AutoScaleMode = AutoScaleMode.None,
                    Size = accSize,
                    MinimumSize = new Size(640, 420),
                    StartPosition = FormStartPosition.CenterParent,
                    FormBorderStyle = FormBorderStyle.Sizable,
                    MaximizeBox = true,
                    BackColor = UITheme.LightBg
                };
                var g = UIComponents.CreateModernGrid("No tenants have accepted this version yet.");
                g.Columns.Add("Company", "Tenant Company");
                g.Columns.Add("User", "Accepted By");
                g.Columns.Add("Date", "Accepted At (UTC)");
                g.Columns.Add("IP", "IP Address");
                if (accs.HasValue && accs.Value.ValueKind == JsonValueKind.Array)
                {
                    foreach (var a in accs.Value.EnumerateArray())
                    {
                        g.Rows.Add(
                            a.TryGetProperty("companyName", out var cn) ? cn.GetString() ?? "" : "",
                            a.TryGetProperty("acceptedByUserId", out var u) ? u.GetString() ?? "" : "",
                            a.TryGetProperty("acceptedAt", out var dt) ? dt.GetString() ?? "" : "",
                            a.TryGetProperty("ipAddress", out var ip) ? ip.GetString() ?? "" : "");
                    }
                }
                dlg.Controls.Add(g);
                dlg.ShowDialog(this);
            };

            _btnRefresh = UIComponents.CreateRoundedButton("↻ Refresh", UITheme.TextMuted, Color.White, 98, 34);
            _btnRefresh.Location = new Point(652, 11);
            _btnRefresh.Click += async (s, e) => await LoadTermsAsync();

            toolbar.Controls.AddRange(new Control[] { _btnDraft, _btnPublish, btnReadTerms, btnAcceptances, _btnRefresh });
            UIComponents.ApplyDynamicFilterLayout(toolbar, 22, 10);

            var pnlGrid = new Panel { Dock = DockStyle.Fill, Padding = new Padding(22, 14, 22, 22), BackColor = UITheme.SurfaceBg };
            _grid = UIComponents.CreateModernGrid("No Terms & Conditions versions drafted yet.");
            _grid.Columns.Add("ID", "ID");
            _grid.Columns.Add("Title", "Title");
            _grid.Columns.Add("Version", "Version");
            _grid.Columns.Add("Status", "Status");
            _grid.Columns.Add("Effective", "Effective Date");
            _grid.Columns.Add("Published", "Published Date");
            _grid.Columns.Add("Acceptances", "Tenant Acceptances");
            _grid.CellDoubleClick += (s, e) => { if (e.RowIndex >= 0) ShowReadTermsDialog(); };

            pnlGrid.Controls.Add(_grid);
            Controls.Add(pnlGrid);
            Controls.Add(toolbar);
            Controls.Add(topPanel);
            Controls.SetChildIndex(pnlGrid, 0);
            Controls.SetChildIndex(toolbar, 1);
            Controls.SetChildIndex(topPanel, 2);

            Load += async (s, e) => await LoadTermsAsync();
        }

        public async Task LoadTermsAsync()
        {
            var doc = await _api.GetTermsAsync();
            _grid.Rows.Clear();

            if (!doc.HasValue || doc.Value.ValueKind != JsonValueKind.Array) return;

            foreach (var item in doc.Value.EnumerateArray())
            {
                var id = item.GetProperty("id").GetInt32();
                var title = item.GetProperty("title").GetString() ?? "";
                var version = item.GetProperty("version").GetString() ?? "";
                var status = item.GetProperty("status").GetString() ?? "";
                var content = item.TryGetProperty("content", out var ct) ? ct.GetString() ?? "" : "";
                var effective = item.GetProperty("effectiveDate").GetString() ?? "";
                var pub = (item.TryGetProperty("publishedDate", out var pd) && pd.ValueKind != JsonValueKind.Null ? pd.GetString() : null) ?? "Not Published";
                var acceptances = item.GetProperty("totalAcceptances").GetInt32();

                var idx = _grid.Rows.Add(id, title, version, status, effective, pub, $"{acceptances} Tenants");
                _grid.Rows[idx].Tag = content;
                if (status == "Published")
                {
                    _grid.Rows[idx].DefaultCellStyle.ForeColor = UITheme.SuccessGreen;
                }
                else if (status == "Archived")
                {
                    _grid.Rows[idx].DefaultCellStyle.ForeColor = UITheme.TextMuted;
                }
            }
        }

        private async Task PublishSelectedVersionAsync()
        {
            if (_grid.SelectedRows.Count == 0)
            {
                MessageBox.Show(this, "Please select a terms version to publish.", "Select Terms", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            var id = Convert.ToInt32(_grid.SelectedRows[0].Cells["ID"].Value);
            var version = _grid.SelectedRows[0].Cells["Version"].Value?.ToString();

            var confirm = MessageBox.Show(this,
                $"Publish version {version}? This will automatically archive any previous published versions and require tenants to accept the updated terms.",
                "Publish Terms",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);

            if (confirm != DialogResult.Yes) return;

            _btnPublish.Enabled = false;
            var (ok, msg) = await _api.PublishTermsAsync(id);
            _btnPublish.Enabled = true;

            if (ok)
            {
                MessageBox.Show(this, $"Terms version {version} published successfully!", "Published", MessageBoxButtons.OK, MessageBoxIcon.Information);
                await LoadTermsAsync();
            }
            else
            {
                MessageBox.Show(this, $"Failed to publish: {msg}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void ShowReadTermsDialog()
        {
            if (_grid.SelectedRows.Count == 0)
            {
                MessageBox.Show(this, "Please select a Terms & Conditions version to read.", "Select Version", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            var row = _grid.SelectedRows[0];
            string title = row.Cells["Title"].Value?.ToString() ?? "";
            string version = row.Cells["Version"].Value?.ToString() ?? "";
            string status = row.Cells["Status"].Value?.ToString() ?? "";
            string content = row.Tag?.ToString() ?? "";

            using var dlg = new Form
            {
                Text = $"{title} (v{version})",
                Size = new Size(720, 560),
                MinimumSize = new Size(540, 420),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.Sizable,
                MaximizeBox = true,
                BackColor = UITheme.CardBg
            };

            var pnlTop = new Panel { Dock = DockStyle.Top, Height = 64, BackColor = UITheme.PrimaryBurgundy, Padding = new Padding(20, 10, 20, 10) };
            pnlTop.Controls.Add(new Panel { Dock = DockStyle.Bottom, Height = 2, BackColor = UITheme.GoldAccent });
            pnlTop.Controls.Add(new Label { Text = $"{title} • v{version} ({status})", Font = UITheme.SubHeaderFont, ForeColor = Color.White, Location = new Point(20, 18), AutoSize = true, UseMnemonic = false });

            var pnlBottom = new Panel { Dock = DockStyle.Bottom, Height = 56, BackColor = Color.White, Padding = new Padding(16, 10, 16, 10) };
            pnlBottom.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 1, BackColor = UITheme.SoftBorder });
            var btnClose = UIComponents.CreateRoundedButton("Close", UITheme.TextMuted, Color.White, 105, 34);
            btnClose.Dock = DockStyle.Right;
            btnClose.Click += (s, e) => dlg.Close();
            pnlBottom.Controls.Add(btnClose);

            var pnlBody = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Padding = new Padding(20) };
            var txt = new TextBox
            {
                Dock = DockStyle.Fill,
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                BorderStyle = BorderStyle.None,
                BackColor = Color.White,
                Font = UITheme.BodyFont,
                Text = content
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

        private void ShowDraftDialog()
        {
            using var dlg = new Form
            {
                Text = "Draft New Terms & Conditions Version",
                Size = new Size(640, 560),
                MinimumSize = new Size(520, 440),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.Sizable,
                MaximizeBox = true,
                MinimizeBox = false,
                BackColor = UITheme.CardBg
            };

            var pnlTop = new Panel { Dock = DockStyle.Top, Height = 60, BackColor = UITheme.PrimaryBurgundy, Padding = new Padding(20, 12, 20, 12) };
            pnlTop.Controls.Add(new Panel { Dock = DockStyle.Bottom, Height = 2, BackColor = UITheme.GoldAccent });
            pnlTop.Controls.Add(new Label { Text = "Draft New Terms & Conditions Version", Font = UITheme.HeaderFont, ForeColor = Color.White, Location = new Point(20, 14), AutoSize = true, UseMnemonic = false });

            var pnlBottom = new Panel { Dock = DockStyle.Bottom, Height = 58, BackColor = Color.White, Padding = new Padding(20, 10, 20, 10) };
            pnlBottom.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 1, BackColor = UITheme.SoftBorder });

            var pnl = new Panel { Dock = DockStyle.Fill, BackColor = UITheme.CardBg, Padding = new Padding(22, 14, 22, 14), AutoScroll = true };

            var l1 = new Label { Text = "Title:", Location = new Point(20, 14), AutoSize = true, Font = UITheme.BoldBodyFont };
            var tTitle = new TextBox { Location = new Point(20, 38), Size = new Size(575, 26), Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right, Font = UITheme.BodyFont, Text = "Carwash CRM Master Services Agreement" };

            var l2 = new Label { Text = "Version Number (e.g. 2.0):", Location = new Point(20, 74), AutoSize = true, Font = UITheme.BoldBodyFont };
            var tVer = new TextBox { Location = new Point(20, 98), Size = new Size(575, 26), Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right, Font = UITheme.BodyFont, Text = "2.0" };

            var l3 = new Label { Text = "Terms Content:", Location = new Point(20, 134), AutoSize = true, Font = UITheme.BoldBodyFont };
            var tContent = new TextBox
            {
                Location = new Point(20, 158),
                Size = new Size(575, 210),
                Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
                Font = UITheme.BodyFont,
                Multiline = true,
                ScrollBars = ScrollBars.Vertical,
                Text = "Updated subscription terms, data retention policies, and multi-tenant SLA commitments."
            };

            var btnSubmit = UIComponents.CreateRoundedButton("Create Draft Version", UITheme.PrimaryBurgundy, Color.White, 185, 36);
            btnSubmit.Location = new Point(22, 11);

            var btnCancel = UIComponents.CreateRoundedButton("Cancel", UITheme.TextMuted, Color.White, 100, 36);
            btnCancel.Location = new Point(217, 11);
            btnCancel.Click += (s, e) => dlg.Close();

            btnSubmit.Click += async (s, e) =>
            {
                if (string.IsNullOrWhiteSpace(tTitle.Text) || string.IsNullOrWhiteSpace(tVer.Text)) return;

                btnSubmit.Enabled = false;
                var (ok, msg) = await _api.CreateTermsAsync(tTitle.Text.Trim(), tContent.Text.Trim(), tVer.Text.Trim());
                btnSubmit.Enabled = true;

                if (ok)
                {
                    MessageBox.Show(dlg, $"Draft version {tVer.Text} created successfully!", "Draft Saved", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    dlg.Close();
                    await LoadTermsAsync();
                }
                else
                {
                    MessageBox.Show(dlg, $"Failed to create draft: {msg}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            };

            pnl.Controls.AddRange(new Control[] { l1, tTitle, l2, tVer, l3, tContent });
            pnlBottom.Controls.AddRange(new Control[] { btnSubmit, btnCancel });
            dlg.Controls.Add(pnl);
            dlg.Controls.Add(pnlBottom);
            dlg.Controls.Add(pnlTop);
            dlg.Controls.SetChildIndex(pnl, 0);
            dlg.Controls.SetChildIndex(pnlBottom, 1);
            dlg.Controls.SetChildIndex(pnlTop, 2);
            dlg.ShowDialog(this);
        }
    }
}
