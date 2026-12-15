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
    public class TenantsView : UserControl
    {
        private readonly ApiClient _api;
        private List<TenantDto> _allTenants = new();

        private TextBox _txtSearch = null!;
        private ComboBox _cmbPlanFilter = null!;
        private ComboBox _cmbStatusFilter = null!;
        private Button _btnAdd = null!;
        private Button _btnRefresh = null!;
        private Button _btnExport = null!;

        private DataGridView _grid = null!;

        public TenantsView(ApiClient api)
        {
            _api = api;
            InitializeLayout();
        }

        private void InitializeLayout()
        {
            Dock = DockStyle.Fill;
            BackColor = UITheme.SurfaceBg;
            UIComponents.EnableDoubleBuffering(this);

            // =====================================================================
            // 1. TOP HEADER BANNER (Title & Global Action Buttons)
            // =====================================================================
            var actionsFlow = new FlowLayoutPanel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                WrapContents = false,
                BackColor = UITheme.CardBg,
                Padding = Padding.Empty,
                Margin = Padding.Empty
            };

            _btnAdd = UIComponents.CreateRoundedButton("+ Add Tenant", UITheme.PrimaryBurgundy, Color.White, 134, 36);
            _btnAdd.Margin = Padding.Empty;
            _btnAdd.Click += (s, e) => OpenAddTenantDialog();

            actionsFlow.Controls.Add(_btnAdd);

            var pnlTop = UIComponents.CreatePageHeader(
                "Manage Tenants",
                "Manage registered carwash companies, account status, and subscription telemetry",
                "🏢",
                actionsFlow);

            // =====================================================================
            // 2. SEARCH & FILTER TOOLBAR (Directly below Header)
            // =====================================================================
            var pnlFilter = new Panel
            {
                Dock = DockStyle.Top,
                Height = 56,
                BackColor = Color.White,
                Padding = new Padding(24, 12, 24, 12)
            };

            var bottomFilterBorder = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 1,
                BackColor = UITheme.SoftBorder
            };
            pnlFilter.Controls.Add(bottomFilterBorder);

            var lblSearch = new Label
            {
                Text = "Search:",
                Location = new Point(24, 17),
                AutoSize = true,
                Font = UITheme.BoldBodyFont,
                ForeColor = UITheme.TextDark
            };
            _txtSearch = new TextBox
            {
                Location = new Point(80, 14),
                Size = new Size(210, 26),
                Font = UITheme.BodyFont,
                PlaceholderText = "Company name or tenant ID..."
            };
            _txtSearch.TextChanged += (s, e) => ApplyFilters();

            var lblPlan = new Label
            {
                Text = "Plan:",
                Location = new Point(310, 17),
                AutoSize = true,
                Font = UITheme.BoldBodyFont,
                ForeColor = UITheme.TextDark
            };
            _cmbPlanFilter = new ComboBox
            {
                Location = new Point(355, 14),
                Size = new Size(165, 26),
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = UITheme.BodyFont
            };
            _cmbPlanFilter.Items.AddRange(new object[] { "All Plans", "Basic Plan", "Platinum Plan", "Gold Multi-Branch Plan" });
            _cmbPlanFilter.SelectedIndex = 0;
            _cmbPlanFilter.SelectedIndexChanged += (s, e) => ApplyFilters();

            var lblStatus = new Label
            {
                Text = "Account Status:",
                Location = new Point(540, 17),
                AutoSize = true,
                Font = UITheme.BoldBodyFont,
                ForeColor = UITheme.TextDark
            };
            _cmbStatusFilter = new ComboBox
            {
                Location = new Point(655, 14),
                Size = new Size(140, 26),
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = UITheme.BodyFont
            };
            _cmbStatusFilter.Items.AddRange(new object[] { "All Statuses", "Active", "Inactive", "Suspended", "Archived" });
            _cmbStatusFilter.SelectedIndex = 0;
            _cmbStatusFilter.SelectedIndexChanged += (s, e) => ApplyFilters();

            _btnRefresh = UIComponents.CreateRoundedButton("↻ Refresh", UITheme.TextMuted, Color.White, 98, 30);
            _btnRefresh.Location = new Point(810, 13);
            _btnRefresh.Click += async (s, e) => await LoadTenantsAsync();

            _btnExport = UIComponents.CreateRoundedButton("⬇ Export PDF", UITheme.SuccessGreen, Color.White, 112, 30);
            _btnExport.Location = new Point(918, 13);
            _btnExport.Click += (s, e) => CsvExportHelper.ExportGridToCsv(this, _grid, "Platform_Tenants");

            pnlFilter.Controls.AddRange(new Control[] { lblSearch, _txtSearch, lblPlan, _cmbPlanFilter, lblStatus, _cmbStatusFilter, _btnRefresh, _btnExport });
            UIComponents.ApplyDynamicFilterLayout(pnlFilter, 24, 10);

            // =====================================================================
            // 3. MAIN TENANT LISTING GRID CONTAINER
            // =====================================================================
            var pnlGrid = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(22, 14, 22, 22),
                BackColor = UITheme.SurfaceBg
            };

            _grid = UIComponents.CreateModernGrid("No registered tenants matched the current filter.");

            // Columns definition
            _grid.Columns.Add("Name", "Company Name");
            _grid.Columns["Name"]!.FillWeight = 135;

            _grid.Columns.Add("ID", "Tenant Ref / ID");
            _grid.Columns["ID"]!.FillWeight = 85;

            _grid.Columns.Add("Owner", "Owner Name");
            _grid.Columns["Owner"]!.FillWeight = 110;

            _grid.Columns.Add("Email", "Admin Email");
            _grid.Columns["Email"]!.FillWeight = 130;

            _grid.Columns.Add("Phone", "Contact Number");
            _grid.Columns["Phone"]!.FillWeight = 95;

            _grid.Columns.Add("Plan", "Subscription Plan");
            _grid.Columns["Plan"]!.FillWeight = 115;

            _grid.Columns.Add("SubExpires", "Subscription Expires");
            _grid.Columns["SubExpires"]!.FillWeight = 95;

            _grid.Columns.Add("AccountStatus", "Account Status");
            _grid.Columns["AccountStatus"]!.FillWeight = 85;

            _grid.Columns.Add("SubStatus", "Subscription Status");
            _grid.Columns["SubStatus"]!.FillWeight = 90;

            _grid.Columns.Add("RegDate", "Registration Date");
            _grid.Columns["RegDate"]!.FillWeight = 85;

            _grid.Columns.Add(UIComponents.CreateRowMenuColumn("ColTenantActions", "Actions"));

            _grid.CellContentClick += async (s, e) => await OnGridCellContentClickAsync(e.RowIndex, e.ColumnIndex);
            _grid.CellFormatting += (s, e) => OnGridCellFormatting(e);
            _grid.CellDoubleClick += (s, e) =>
            {
                if (e.RowIndex >= 0) OpenDetailsForSelectedRow(e.RowIndex);
            };

            pnlGrid.Controls.Add(_grid);

            // Add panels in reverse-dock order to guarantee zero overlap:
            // 1. pnlGrid (Fill)
            // 2. pnlFilter (Top)
            // 3. pnlTop (Top)
            Controls.Add(pnlGrid);
            Controls.Add(pnlFilter);
            Controls.Add(pnlTop);

            pnlTop.SendToBack();
            pnlFilter.SendToBack();
            pnlGrid.BringToFront();

            Load += async (s, e) => await LoadTenantsAsync();
        }

        protected override async void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if (Visible)
            {
                await LoadTenantsAsync();
            }
        }

        public async Task LoadTenantsAsync()
        {
            try
            {
                _allTenants = await _api.GetTenantListAsync();
                ApplyFilters();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"LoadTenantsAsync error: {ex.Message}");
            }
        }

        private void ApplyFilters()
        {
            var search = _txtSearch.Text.Trim().ToLower();
            var planFilter = _cmbPlanFilter.SelectedItem?.ToString();
            var statusFilter = _cmbStatusFilter.SelectedItem?.ToString();

            var filtered = _allTenants.AsEnumerable();

            if (!string.IsNullOrWhiteSpace(search))
            {
                filtered = filtered.Where(t =>
                    (t.CompanyName != null && t.CompanyName.ToLower().Contains(search)) ||
                    (t.CompanyCode != null && t.CompanyCode.ToLower().Contains(search)) ||
                    t.CompanyId.ToString().Contains(search) ||
                    (t.OwnerName != null && t.OwnerName.ToLower().Contains(search)));
            }

            if (!string.IsNullOrWhiteSpace(planFilter) && planFilter != "All Plans")
            {
                filtered = filtered.Where(t =>
                    (t.CurrentPlanName != null && (t.CurrentPlanName.Contains(planFilter, StringComparison.OrdinalIgnoreCase) || (planFilter.Contains("Platinum") && t.CurrentPlanName.Contains("Premium")) || (planFilter.Contains("Premium") && t.CurrentPlanName.Contains("Platinum")))) ||
                    (t.SubscriptionPlan != null && (t.SubscriptionPlan.Contains(planFilter, StringComparison.OrdinalIgnoreCase) || (planFilter.Contains("Platinum") && t.SubscriptionPlan.Contains("Premium")) || (planFilter.Contains("Premium") && t.SubscriptionPlan.Contains("Platinum")))));
            }

            if (!string.IsNullOrWhiteSpace(statusFilter) && statusFilter != "All Statuses")
            {
                filtered = filtered.Where(t => string.Equals(t.AccountStatus, statusFilter, StringComparison.OrdinalIgnoreCase));
            }

            _grid.Rows.Clear();
            foreach (var t in filtered)
            {
                var planDisplay = t.CurrentPlanName ?? t.SubscriptionPlan ?? "Basic Plan";
                if (!planDisplay.Contains("₱")) planDisplay = $"{planDisplay} (₱{(t.SubscriptionAmount > 0 ? t.SubscriptionAmount : 1500m):N0}/mo)";

                var expiresDisplay = t.SubscriptionEndDate.HasValue
                    ? t.SubscriptionEndDate.Value.ToLocalTime().ToString("yyyy-MM-dd")
                    : "2026-12-19";

                int rowIdx = _grid.Rows.Add(
                    t.CompanyName,
                    $"{t.CompanyCode} (#{t.CompanyId})",
                    t.OwnerName ?? "Juan Dela Cruz",
                    t.AdminEmail ?? t.BusinessEmail ?? "admin@carwashcrm.com",
                    t.ContactNumber ?? "+63 917 111 2233",
                    planDisplay,
                    expiresDisplay,
                    t.AccountStatus,
                    t.SubscriptionStatus,
                    t.CreatedAt.ToLocalTime().ToString("yyyy-MM-dd")
                );

                var row = _grid.Rows[rowIdx];
                row.Tag = t;
            }
        }

        private void OnGridCellFormatting(DataGridViewCellFormattingEventArgs e)
        {
            if (e.RowIndex < 0 || e.RowIndex >= _grid.Rows.Count) return;
            var colName = _grid.Columns[e.ColumnIndex].Name;

            // Colorize Account Status
            if (colName == "AccountStatus" && e.Value != null)
            {
                var status = e.Value.ToString();
                e.CellStyle.Font = UITheme.BoldBodyFont;
                e.CellStyle.ForeColor = status switch
                {
                    "Active" => UITheme.SuccessGreen,
                    "Suspended" => UITheme.WarningAmber,
                    "Archived" => UITheme.DangerRed,
                    _ => UITheme.TextMuted
                };
            }

            // Colorize Subscription Status
            if (colName == "SubStatus" && e.Value != null)
            {
                var status = e.Value.ToString();
                e.CellStyle.Font = UITheme.BoldBodyFont;
                e.CellStyle.ForeColor = status switch
                {
                    "Active" => UITheme.SuccessGreen,
                    "Expired" => UITheme.DangerRed,
                    "Deactivated" => UITheme.WarningAmber,
                    "Cancelled" => UITheme.TextMuted,
                    _ => UITheme.TextDark
                };
            }

            // Colorize Subscription Expiration
            if (colName == "SubExpires" && e.Value != null)
            {
                e.CellStyle.Font = UITheme.BoldBodyFont;
                e.CellStyle.ForeColor = UITheme.TextDark;
            }

            // Dynamic Subscription Action button styling
            if (colName == "ColSubAction" && e.Value != null)
            {
                var val = e.Value.ToString();
                e.CellStyle.Font = UITheme.BoldSmallFont;
                if (val == "Deactivate")
                {
                    e.CellStyle.ForeColor = UITheme.DangerRed;
                }
                else if (val == "Reactivate")
                {
                    e.CellStyle.ForeColor = UITheme.SuccessGreen;
                }
            }
        }

        private Task OnGridCellContentClickAsync(int rowIndex, int columnIndex)
        {
            if (rowIndex < 0 || rowIndex >= _grid.Rows.Count) return Task.CompletedTask;
            var row = _grid.Rows[rowIndex];
            if (row.Tag is not TenantDto tenant) return Task.CompletedTask;

            if (_grid.Columns[columnIndex].Name != "ColTenantActions") return Task.CompletedTask;

            bool isSubActive = tenant.SubscriptionStatus.Equals("Active", StringComparison.OrdinalIgnoreCase);
            UIComponents.ShowRowActionMenu(
                _grid,
                rowIndex,
                columnIndex,
                ("👁 View Details", () => OpenDetailsForSelectedRow(rowIndex), UITheme.PrimaryBurgundy),
                ("✏ Edit Tenant", () => OpenEditTenantDialog(tenant.CompanyId), UITheme.PrimaryBurgundy),
                (isSubActive ? "⏸ Deactivate Subscription" : "▶ Reactivate Subscription", () => this.BeginInvoke(async () => await ToggleSubscriptionAsync(tenant)), isSubActive ? UITheme.DangerRed : UITheme.SuccessGreen),
                ("-", () => { }, null),
                ("📦 Archive Tenant", () => this.BeginInvoke(async () => await ArchiveTenantAsync(tenant)), Color.FromArgb(146, 64, 14)));
            return Task.CompletedTask;
        }

        private void OpenDetailsForSelectedRow(int rowIndex)
        {
            var row = _grid.Rows[rowIndex];
            if (row.Tag is not TenantDto tenant) return;
            using var details = new TenantDetailsForm(_api, tenant.CompanyId);
            details.ShowDialog(this);
        }

        private void OpenAddTenantDialog()
        {
            using var dlg = new AddTenantForm(_api);
            if (dlg.ShowDialog(this) == DialogResult.OK)
            {
                _ = LoadTenantsAsync();
            }
        }

        private void OpenEditTenantDialog(int tenantId)
        {
            using var dlg = new AddTenantForm(_api, tenantId);
            if (dlg.ShowDialog(this) == DialogResult.OK)
            {
                _ = LoadTenantsAsync();
            }
        }

        private async Task ArchiveTenantAsync(TenantDto tenant)
        {
            var confirm = MessageBox.Show(this,
                $"Are you sure you want to ARCHIVE tenant company '{tenant.CompanyName}' ({tenant.CompanyCode})?\n\n" +
                "This marks the tenant as Archived. Platform access is blocked, but historical and CRM data are strictly preserved.",
                "Confirm Tenant Archival",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning);

            if (confirm != DialogResult.Yes) return;

            var (success, msg) = await _api.ArchiveTenantAsync(tenant.CompanyId);
            if (!success)
            {
                MessageBox.Show(this, $"Failed to archive tenant: {msg}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            MessageBox.Show(this, $"Tenant '{tenant.CompanyName}' has been archived successfully. Historical data is preserved.", "Tenant Archived", MessageBoxButtons.OK, MessageBoxIcon.Information);
            await LoadTenantsAsync();
        }

        private async Task ToggleSubscriptionAsync(TenantDto tenant)
        {
            var currentStatus = tenant.SubscriptionStatus;

            if (currentStatus.Equals("Active", StringComparison.OrdinalIgnoreCase))
            {
                var confirm = MessageBox.Show(this,
                    $"Are you sure you want to DEACTIVATE the subscription for '{tenant.CompanyName}'?\n\n" +
                    "Tenant operational and payment data will be safely preserved.",
                    "Confirm Deactivation",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Warning);

                if (confirm != DialogResult.Yes) return;

                var (success, msg) = await _api.ToggleTenantSubscriptionAsync(tenant.CompanyId, "Deactivated");
                if (!success)
                {
                    MessageBox.Show(this, $"Failed to deactivate subscription: {msg}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }

                MessageBox.Show(this, "Subscription deactivated. Tenant CRM data preserved.", "Deactivated", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            else
            {
                var confirm = MessageBox.Show(this,
                    $"Reactivate subscription for '{tenant.CompanyName}'?\n\n" +
                    "The system will verify eligibility and restore platform access.",
                    "Confirm Reactivation",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question);

                if (confirm != DialogResult.Yes) return;

                var (success, msg) = await _api.ToggleTenantSubscriptionAsync(tenant.CompanyId, "Active");
                if (!success)
                {
                    MessageBox.Show(this, $"Reactivation failed: {msg}", "Eligibility Check", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                MessageBox.Show(this, "Subscription successfully reactivated.", "Reactivated", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }

            await LoadTenantsAsync();
        }
    }
}
