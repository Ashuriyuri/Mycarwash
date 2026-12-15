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
    public class AuditLogsView : UserControl
    {
        private readonly ApiClient _api;
        private DataGridView _grid = null!;
        private TextBox _txtFilter = null!;
        private ComboBox _cmbResult = null!;
        private Button _btnRefresh = null!;
        private Button _btnExport = null!;

        public AuditLogsView(ApiClient api)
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
                "Platform Security & Audit Logs",
                "Monitor platform-wide authentication, security events, and operator activity",
                "🛡");

            var toolbar = new Panel
            {
                Dock = DockStyle.Top,
                Height = 56,
                Padding = new Padding(22, 10, 22, 10),
                BackColor = UITheme.CardBg,
                AutoScroll = true
            };
            toolbar.Controls.Add(new Panel { Dock = DockStyle.Bottom, Height = 1, BackColor = UITheme.SoftBorder });

            var lblSearch = new Label { Text = "Search:", Location = new Point(22, 17), AutoSize = true, Font = UITheme.BoldBodyFont };
            _txtFilter = new TextBox { Location = new Point(86, 14), Size = new Size(235, 26), Font = UITheme.BodyFont, PlaceholderText = "User, action, target..." };
            _txtFilter.TextChanged += (s, e) => FilterRows();

            var lblRes = new Label { Text = "Result:", Location = new Point(336, 17), AutoSize = true, Font = UITheme.BoldBodyFont };
            _cmbResult = new ComboBox { Location = new Point(394, 14), Size = new Size(130, 26), DropDownStyle = ComboBoxStyle.DropDownList, Font = UITheme.BodyFont };
            _cmbResult.Items.AddRange(new object[] { "All", "Success", "Failed" });
            _cmbResult.SelectedIndex = 0;
            _cmbResult.SelectedIndexChanged += (s, e) => FilterRows();

            _btnRefresh = UIComponents.CreateRoundedButton("↻ Refresh Logs", UITheme.PrimaryBurgundy, Color.White, 134, 34);
            _btnRefresh.Location = new Point(540, 11);
            _btnRefresh.Click += async (s, e) => await LoadLogsAsync();

            _btnExport = UIComponents.CreateRoundedButton("⬇ Export PDF", UITheme.SuccessGreen, Color.White, 122, 34);
            _btnExport.Location = new Point(682, 11);
            _btnExport.Click += (s, e) => CsvExportHelper.ExportGridToCsv(this, _grid, "SuperAdmin_AuditLogs");

            toolbar.Controls.AddRange(new Control[] { lblSearch, _txtFilter, lblRes, _cmbResult, _btnRefresh, _btnExport });
            UIComponents.ApplyDynamicFilterLayout(toolbar, 22, 10);

            var pnlGrid = new Panel { Dock = DockStyle.Fill, Padding = new Padding(22, 14, 22, 22), BackColor = UITheme.SurfaceBg };
            _grid = UIComponents.CreateModernGrid("No audit log events matched the current filter.");
            _grid.Columns.Add("ID", "ID");
            _grid.Columns.Add("Time", "Timestamp (UTC)");
            _grid.Columns.Add("User", "User Email");
            _grid.Columns.Add("Action", "Action");
            _grid.Columns.Add("Target", "Target Record");
            _grid.Columns.Add("Result", "Result");
            _grid.Columns.Add("IP", "IP Address");
            _grid.Columns.Add("Details", "Event Details");
            _grid.CellDoubleClick += (s, e) =>
            {
                if (e.RowIndex < 0) return;
                var row = _grid.Rows[e.RowIndex];
                ShowAuditDetailDialog(
                    row.Cells["Time"].Value?.ToString() ?? "",
                    row.Cells["User"].Value?.ToString() ?? "",
                    row.Cells["Action"].Value?.ToString() ?? "",
                    row.Cells["Target"].Value?.ToString() ?? "",
                    row.Cells["Result"].Value?.ToString() ?? "",
                    row.Cells["IP"].Value?.ToString() ?? "",
                    row.Cells["Details"].Value?.ToString() ?? "");
            };

            pnlGrid.Controls.Add(_grid);
            Controls.Add(pnlGrid);
            Controls.Add(toolbar);
            Controls.Add(topPanel);
            Controls.SetChildIndex(pnlGrid, 0);
            Controls.SetChildIndex(toolbar, 1);
            Controls.SetChildIndex(topPanel, 2);

            Load += async (s, e) => await LoadLogsAsync();
        }

        public async Task LoadLogsAsync()
        {
            var doc = await _api.GetAuditLogsAsync(200);
            _grid.Rows.Clear();

            if (!doc.HasValue || doc.Value.ValueKind != JsonValueKind.Array) return;

            foreach (var item in doc.Value.EnumerateArray())
            {
                var id = item.GetProperty("id").GetInt32();
                var time = item.GetProperty("timestampUtc").GetString() ?? "";
                var user = item.GetProperty("userEmail").GetString() ?? "";
                var act = item.GetProperty("action").GetString() ?? "";
                var target = item.GetProperty("targetRecord").GetString() ?? "";
                var res = item.GetProperty("result").GetString() ?? "";
                var ip = item.TryGetProperty("ipAddress", out var ipVal) && ipVal.ValueKind != JsonValueKind.Null ? ipVal.GetString() : "Unknown";
                var det = item.TryGetProperty("details", out var dVal) && dVal.ValueKind != JsonValueKind.Null ? dVal.GetString() : "";

                var idx = _grid.Rows.Add(id, time ?? "", user ?? "", act ?? "", target ?? "", res ?? "", ip ?? "", det ?? "");
                if (res == "Success")
                {
                    _grid.Rows[idx].DefaultCellStyle.ForeColor = UITheme.SuccessGreen;
                }
                else if (res == "Failed" || res == "Blocked" || res == "Forbidden")
                {
                    _grid.Rows[idx].DefaultCellStyle.ForeColor = UITheme.DangerRed;
                }
            }
        }

        private void FilterRows()
        {
            var term = _txtFilter.Text.Trim().ToLower();
            var resFilter = _cmbResult.SelectedItem?.ToString() ?? "All";
            foreach (DataGridViewRow row in _grid.Rows)
            {
                var resVal = row.Cells["Result"].Value?.ToString() ?? "";
                bool matchesRes = resFilter == "All"
                    || (resFilter == "Success" && string.Equals(resVal, "Success", StringComparison.OrdinalIgnoreCase))
                    || (resFilter == "Failed" && !string.Equals(resVal, "Success", StringComparison.OrdinalIgnoreCase));

                bool matchesTerm = string.IsNullOrEmpty(term);
                if (!matchesTerm)
                {
                    var act = row.Cells["Action"].Value?.ToString()?.ToLower() ?? "";
                    var user = row.Cells["User"].Value?.ToString()?.ToLower() ?? "";
                    var det = row.Cells["Details"].Value?.ToString()?.ToLower() ?? "";
                    var tgt = row.Cells["Target"].Value?.ToString()?.ToLower() ?? "";
                    matchesTerm = act.Contains(term) || user.Contains(term) || det.Contains(term) || tgt.Contains(term);
                }
                row.Visible = matchesRes && matchesTerm;
            }
        }

        private void ShowAuditDetailDialog(string time, string user, string action, string target, string result, string ip, string details)
        {
            using var dlg = new Form
            {
                Text = $"Audit Event – {action}",
                Size = new Size(620, 440),
                MinimumSize = new Size(480, 340),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.Sizable,
                MaximizeBox = true,
                BackColor = UITheme.CardBg
            };

            var pnlTop = new Panel { Dock = DockStyle.Top, Height = 58, BackColor = UITheme.PrimaryBurgundy, Padding = new Padding(18, 12, 18, 10) };
            pnlTop.Controls.Add(new Panel { Dock = DockStyle.Bottom, Height = 2, BackColor = UITheme.GoldAccent });
            pnlTop.Controls.Add(new Label { Text = $"{action} ({result})", Font = UITheme.SubHeaderFont, ForeColor = Color.White, Location = new Point(18, 15), AutoSize = true, UseMnemonic = false });

            var pnlBottom = new Panel { Dock = DockStyle.Bottom, Height = 54, BackColor = Color.White, Padding = new Padding(16, 10, 16, 10) };
            pnlBottom.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 1, BackColor = UITheme.SoftBorder });
            var btnClose = UIComponents.CreateRoundedButton("Close", UITheme.TextMuted, Color.White, 100, 34);
            btnClose.Dock = DockStyle.Right;
            btnClose.Click += (s, e) => dlg.Close();
            pnlBottom.Controls.Add(btnClose);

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
                Text = $"Timestamp (UTC): {time}\r\nOperator:        {user}\r\nAction:          {action}\r\nTarget Record:   {target}\r\nResult:          {result}\r\nIP Address:      {ip}\r\n\r\nDetails:\r\n{details}"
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
