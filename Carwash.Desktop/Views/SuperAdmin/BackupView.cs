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
    public class BackupView : UserControl
    {
        private readonly ApiClient _api;
        private DataGridView _grid = null!;
        private Button _btnBackup = null!;
        private Button _btnRefresh = null!; // Refresh button
        private Button _btnRestore = null!;
        private ComboBox _cmbRetention = null!; // Retention filter dropdown

        public BackupView(ApiClient api)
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
                "Platform Backup & Disaster Recovery",
                "Create SHA-256 verified SQL backups, download archive copies, or restore database snapshots",
                "💾");

            var toolbar = new Panel
            {
                Dock = DockStyle.Top,
                Height = 56,
                Padding = new Padding(22, 10, 22, 10),
                BackColor = UITheme.CardBg,
                AutoScroll = true
            };
            toolbar.Controls.Add(new Panel { Dock = DockStyle.Bottom, Height = 1, BackColor = UITheme.SoftBorder });

            var lblTarget = new Label
            {
                Text = "Target DB:",
                Location = new Point(22, 17),
                AutoSize = true,
                Font = UITheme.BoldSmallFont,
                ForeColor = UITheme.TextDark
            };
            var cmbTarget = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Location = new Point(92, 14),
                Size = new Size(155, 26),
                Font = UITheme.BodyFont
            };
            cmbTarget.Items.AddRange(new object[] { "FullPlatform", "MasterCrm", "Tenant1", "Tenant2" });
            cmbTarget.SelectedIndex = 0;

            var lblFilter = new Label
            {
                Text = "Days:",
                Location = new Point(260, 17),
                AutoSize = true,
                Font = UITheme.BoldSmallFont,
                ForeColor = UITheme.TextDark
            };
            var cmbDays = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Location = new Point(302, 14),
                Size = new Size(65, 26),
                Font = UITheme.BodyFont
            };
            cmbDays.Items.AddRange(new object[] { "7", "15", "30" });
            cmbDays.SelectedIndex = 2;
            cmbDays.SelectedIndexChanged += async (s, e) => await LoadBackupsAsync();
            _cmbRetention = cmbDays;

            _btnBackup = UIComponents.CreateRoundedButton("+ Create Backup", UITheme.PrimaryBurgundy, Color.White, 140, 34);
            _btnBackup.Location = new Point(382, 11);
            _btnBackup.Click += async (s, e) =>
            {
                string targetDb = cmbTarget.SelectedItem?.ToString() ?? "FullPlatform";
                _btnBackup.Enabled = false;
                var (ok, msg) = await _api.CreateBackupAsync(targetDb, "FullScript");
                _btnBackup.Enabled = true;

                if (ok)
                {
                    MessageBox.Show(this, $"Backup for '{targetDb}' created and SHA-256 verified!", "Backup Complete", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    await LoadBackupsAsync();
                }
                else
                {
                    MessageBox.Show(this, $"Backup failed:\n{msg}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            };

            var btnDownload = UIComponents.CreateRoundedButton("⬇ Download Copy", UITheme.SuccessGreen, Color.White, 136, 34);
            btnDownload.Location = new Point(530, 11);
            btnDownload.Click += async (s, e) =>
            {
                if (_grid.SelectedRows.Count == 0)
                {
                    MessageBox.Show(this, "Please select a backup row to download.", "Select Backup", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                int id = Convert.ToInt32(_grid.SelectedRows[0].Cells["ID"].Value);
                btnDownload.Enabled = false;
                var (ok, bytes, fileName, msg) = await _api.DownloadBackupAsync(id);
                btnDownload.Enabled = true;
                if (!ok || bytes == null)
                {
                    MessageBox.Show(this, $"Download failed: {msg}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }
                using var sfd = new SaveFileDialog { Filter = "SQL Backup (*.sql)|*.sql|All files (*.*)|*.*", FileName = fileName };
                if (sfd.ShowDialog(this) == DialogResult.OK)
                {
                    System.IO.File.WriteAllBytes(sfd.FileName, bytes);
                    MessageBox.Show(this, $"Backup saved to:\n{sfd.FileName}", "Saved", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            };

            _btnRestore = UIComponents.CreateRoundedButton("↻ Restore Selected", UITheme.DangerRed, Color.White, 142, 34);
            _btnRestore.Location = new Point(674, 11);
            _btnRestore.Click += async (s, e) => await HandleRestoreAsync();

            _btnRefresh = UIComponents.CreateRoundedButton("Refresh", UITheme.TextMuted, Color.White, 86, 34);
            _btnRefresh.Location = new Point(824, 11);
            _btnRefresh.Click += async (s, e) => await LoadBackupsAsync();

            toolbar.Controls.AddRange(new Control[] { lblTarget, cmbTarget, lblFilter, cmbDays, _btnBackup, btnDownload, _btnRestore, _btnRefresh });
            UIComponents.ApplyDynamicFilterLayout(toolbar, 22, 10);

            var pnlGrid = new Panel { Dock = DockStyle.Fill, Padding = new Padding(22, 14, 22, 22), BackColor = UITheme.SurfaceBg };
            _grid = UIComponents.CreateModernGrid("No backup archives have been generated yet.");
            _grid.Columns.Add("ID", "ID");
            _grid.Columns.Add("FileName", "Backup File Name");
            _grid.Columns.Add("Type", "Backup Type");
            _grid.Columns.Add("Database", "Database");
            _grid.Columns.Add("Size", "File Size");
            _grid.Columns.Add("Status", "Status");
            _grid.Columns.Add("Date", "Created At (UTC)");
            _grid.Columns.Add("User", "Initiated By");
            _grid.Columns.Add("Details", "Details");

            pnlGrid.Controls.Add(_grid);
            Controls.Add(pnlGrid);
            Controls.Add(toolbar);
            Controls.Add(topPanel);
            Controls.SetChildIndex(pnlGrid, 0);
            Controls.SetChildIndex(toolbar, 1);
            Controls.SetChildIndex(topPanel, 2);

            Load += async (s, e) => await LoadBackupsAsync();
        }

        public async Task LoadBackupsAsync()
        {
            var doc = await _api.GetBackupHistoryAsync();
            _grid.Rows.Clear();

            if (!doc.HasValue || doc.Value.ValueKind != JsonValueKind.Array) return;

            foreach (var item in doc.Value.EnumerateArray())
            {
                var id = item.GetProperty("id").GetInt32();
                var file = item.GetProperty("fileName").GetString() ?? "";
                var type = item.GetProperty("backupType").GetString() ?? "";
                var db = item.GetProperty("targetDatabase").GetString() ?? "";
                var sizeBytes = item.GetProperty("fileSizeBytes").GetInt64();
                var sizeStr = sizeBytes > 1024 * 1024 ? $"{sizeBytes / (1024.0 * 1024.0):F2} MB" : $"{sizeBytes / 1024.0:F2} KB";
                var status = item.GetProperty("status").GetString() ?? "";
                var date = item.GetProperty("createdAt").GetString() ?? "";
                var user = item.GetProperty("createdByUserId").GetString() ?? "";
                var details = (item.TryGetProperty("details", out var d) && d.ValueKind != JsonValueKind.Null ? d.GetString() : null) ?? "";

                _grid.Rows.Add(id, file, type, db, sizeStr, status, date, user, details);
            }
        }

        private async Task HandleRestoreAsync()
        {
            if (_grid.SelectedRows.Count == 0)
            {
                MessageBox.Show(this, "Please select a backup archive to restore.", "Select Backup", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            var id = Convert.ToInt32(_grid.SelectedRows[0].Cells["ID"].Value);
            var file = _grid.SelectedRows[0].Cells["FileName"].Value?.ToString();

            // Strict safety requirement: Require explicit confirmation
            var confirm = MessageBox.Show(this,
                $"CRITICAL SAFETY WARNING:\n\nYou are about to restore backup archive:\n{file}\n\nRestoration will verify archive integrity and validate the current database. Proceed?",
                "Confirm Restoration",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning);

            if (confirm != DialogResult.Yes) return;

            _btnRestore.Enabled = false;
            var (ok, msg) = await _api.RestoreBackupAsync(id);
            _btnRestore.Enabled = true;

            if (ok)
            {
                MessageBox.Show(this, "Backup file verified and restoration executed successfully!", "Restoration Complete", MessageBoxButtons.OK, MessageBoxIcon.Information);
                await LoadBackupsAsync();
            }
            else
            {
                MessageBox.Show(this, $"Restoration failed:\n{msg}", "Restoration Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}
