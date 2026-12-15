using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Printing;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows.Forms;
using Carwash.Desktop.Services;

namespace Carwash.Desktop.UI
{
    /// <summary>
    /// Shared operational workflow dialogs & hubs (Service Receipts, Quick Booking Feedback,
    /// Tenant Team Login Management, Manager Crew Controls, and 2-Tab Activities & Follow-ups Hub).
    /// </summary>
    public static class OperationalWorkflowViews
    {
        private static void ArrangePanels(Panel container, Control topPanel, Control? subTopPanel, Control fillPanel)
        {
            if (container.IsDisposed || !container.Controls.Contains(topPanel))
            {
                if (container.Controls.Contains(fillPanel)) container.Controls.Remove(fillPanel);
                if (subTopPanel != null && container.Controls.Contains(subTopPanel)) container.Controls.Remove(subTopPanel);
                return;
            }

            if (subTopPanel != null && container.Controls.Contains(subTopPanel))
            {
                if (container.Controls.Contains(fillPanel)) container.Controls.SetChildIndex(fillPanel, 0);
                container.Controls.SetChildIndex(subTopPanel, 1);
                container.Controls.SetChildIndex(topPanel, container.Controls.Count - 1);
            }
            else
            {
                if (container.Controls.Contains(fillPanel)) container.Controls.SetChildIndex(fillPanel, 0);
                container.Controls.SetChildIndex(topPanel, container.Controls.Count - 1);
            }
        }

        // =====================================================================
        // 1. PRINTABLE SERVICE RECEIPT / JOB ORDER SLIP
        // =====================================================================
        public static void ShowBookingReceiptDialog(Form owner, ApiClient api, JsonElement booking)
        {
            string companyName = api.CurrentUserCompanyName ?? "MyCarwash Service Center";
            string planName = api.CurrentUserPlanName ?? (api.IsPlatinumPlan ? "Platinum Plan" : "Basic Plan");

            string code = booking.TryGetProperty("bookingCode", out var bc) ? bc.GetString() ?? "N/A" : "N/A";
            string custName = booking.TryGetProperty("customerName", out var cn) ? cn.GetString() ?? "Walk-in Customer" : "Walk-in Customer";
            string custPhone = booking.TryGetProperty("customerPhone", out var cp) ? cp.GetString() ?? "" : "";
            string vehicle = booking.TryGetProperty("vehicleDetails", out var vd) ? vd.GetString() ?? "" : "";
            string service = booking.TryGetProperty("serviceName", out var sn) ? sn.GetString() ?? "Carwash Service" : "Carwash Service";
            string detailer = booking.TryGetProperty("employeeName", out var en) ? en.GetString() ?? "Unassigned" : "Unassigned";
            decimal total = booking.TryGetProperty("totalAmount", out var ta) ? ta.GetDecimal() : 0m;
            string status = booking.TryGetProperty("bookingStatus", out var bs) ? bs.GetString() ?? "In Queue" : "In Queue";
            string payMethod = booking.TryGetProperty("paymentMethod", out var pm) ? pm.GetString() ?? "Cash" : "Cash";
            string rawPayStatus = booking.TryGetProperty("paymentStatus", out var ps) ? ps.GetString() ?? "Unpaid" : "Unpaid";
            string payStatus = rawPayStatus.Equals("Paid", StringComparison.OrdinalIgnoreCase) ? "Paid" : "Unpaid";
            string appliedPromo = booking.TryGetProperty("appliedPromoCode", out var apc) ? apc.GetString() ?? "" : "";
            string promoState = booking.TryGetProperty("promoRedemptionStatus", out var prs) ? prs.GetString() ?? "" : "";
            string notes = booking.TryGetProperty("notes", out var nt) ? nt.GetString() ?? "" : "";

            string schedStr = booking.TryGetProperty("bookingDate", out var bd) && bd.TryGetDateTime(out var bdt)
                ? bdt.ToLocalTime().ToString("MMM dd, yyyy hh:mm tt")
                : "N/A";

            DateTime? startTime = booking.TryGetProperty("startTime", out var st) && st.TryGetDateTime(out var sdt) ? sdt : null;
            DateTime? endTime = booking.TryGetProperty("endTime", out var et) && et.TryGetDateTime(out var edt) ? edt : null;

            string durationText = (startTime.HasValue && endTime.HasValue && endTime.Value >= startTime.Value)
                ? $"{Math.Max(1, (int)Math.Round((endTime.Value - startTime.Value).TotalMinutes))} min ({startTime.Value.ToLocalTime():hh:mm tt} - {endTime.Value.ToLocalTime():hh:mm tt})"
                : (startTime.HasValue ? $"Started {startTime.Value.ToLocalTime():hh:mm tt}" : "Not started");

            var sb = new StringBuilder();
            sb.AppendLine("============================================");
            sb.AppendLine($"  {companyName.ToUpperInvariant()}");
            sb.AppendLine($"  CARWASH SERVICE RECEIPT & JOB ORDER SLIP");
            sb.AppendLine($"  Tier: {planName}");
            sb.AppendLine("============================================");
            sb.AppendLine($"Receipt / Job No.: {code}");
            sb.AppendLine($"Scheduled Date   : {schedStr}");
            sb.AppendLine($"Bay Status       : {status}");
            sb.AppendLine($"Wash Duration    : {durationText}");
            sb.AppendLine("--------------------------------------------");
            sb.AppendLine($"Customer         : {custName}");
            if (!string.IsNullOrWhiteSpace(custPhone)) sb.AppendLine($"Contact No.      : {custPhone}");
            sb.AppendLine($"Vehicle / Plate  : {(string.IsNullOrWhiteSpace(vehicle) ? "Not specified" : vehicle)}");
            sb.AppendLine("--------------------------------------------");
            sb.AppendLine($"Service Package  : {service}");
            sb.AppendLine($"Assigned Detailer: {detailer}");
            sb.AppendLine($"Payment Method   : {payMethod}");
            sb.AppendLine($"Payment Status   : {payStatus}");
            if (!string.IsNullOrWhiteSpace(appliedPromo))
            {
                string promoLabel = string.IsNullOrWhiteSpace(promoState) ? "Applied" : promoState;
                sb.AppendLine($"Promotion Offer  : {appliedPromo} ({promoLabel})");
            }
            if (!string.IsNullOrWhiteSpace(notes))
            {
                sb.AppendLine($"Notes / Promo    : {notes}");
            }
            sb.AppendLine("--------------------------------------------");
            sb.AppendLine($"TOTAL AMOUNT     : ₱{total:N2}");
            sb.AppendLine("============================================");
            sb.AppendLine("  Thank you for choosing MyCarwash CRM!");
            sb.AppendLine($"  Printed: {DateTime.Now:MMM dd, yyyy hh:mm tt}");

            string receiptText = sb.ToString();

            var rcSize = UIComponents.GetProportionalDialogSize(owner, 0.46, 0.78, minW: 580, minH: 600, maxW: 860, maxH: 940);
            using var dlg = new Form
            {
                Text = $"Service Receipt • {code}",
                AutoScaleMode = AutoScaleMode.None,
                Size = rcSize,
                MinimumSize = new Size(520, 520),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.Sizable,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = UITheme.SurfaceBg
            };

            var hdr = new Panel { Dock = DockStyle.Top, Height = 74, BackColor = UITheme.PrimaryBurgundy, Padding = new Padding(18, 12, 18, 10) };
            hdr.Controls.Add(new Panel { Dock = DockStyle.Bottom, Height = 3, BackColor = UITheme.GoldAccent });
            var lblRcTitle = new Label
            {
                Text = $"🧾 {companyName} - Job Slip {code}",
                Font = UITheme.SubHeaderFont,
                ForeColor = Color.White,
                Location = new Point(16, 12),
                AutoSize = true,
                UseMnemonic = false
            };
            var lblRcSub = new Label
            {
                Text = $"{status.ToUpperInvariant()}  •  PAYMENT: {payStatus.ToUpperInvariant()}  •  ₱{total:N2}",
                Font = UITheme.BoldSmallFont,
                ForeColor = UITheme.GoldAccent,
                AutoSize = true,
                UseMnemonic = false
            };
            hdr.Controls.AddRange(new Control[] { lblRcTitle, lblRcSub });
            void LayoutRcHeader()
            {
                lblRcSub.Location = new Point(18, lblRcTitle.Bottom + 4);
                int needH = Math.Max(70, lblRcSub.Bottom + 14);
                if (hdr.Height != needH) hdr.Height = needH;
            }
            hdr.HandleCreated += (_, _) => LayoutRcHeader();
            hdr.Resize += (_, _) => LayoutRcHeader();
            LayoutRcHeader();

            var footer = new Panel { Dock = DockStyle.Bottom, Height = 58, BackColor = UITheme.CardBg, Padding = new Padding(16, 11, 16, 11) };
            footer.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 1, BackColor = UITheme.SoftBorder });

            var btnPrint = UIComponents.CreateRoundedButton("🖨 Print Preview", UITheme.PrimaryBurgundy, Color.White, 148, 34);
            btnPrint.Location = new Point(16, 12);
            btnPrint.Click += (s, e) =>
            {
                try
                {
                    using var pd = new PrintDocument { DocumentName = $"Receipt_{code}" };
                    pd.PrintPage += (psArgsOwner, ev) =>
                    {
                        if (ev.Graphics == null) return;
                        using var monoFont = new Font("Consolas", 10.5f, FontStyle.Regular);
                        ev.Graphics.DrawString(receiptText, monoFont, Brushes.Black, new RectangleF(48, 48, ev.MarginBounds.Width, ev.MarginBounds.Height));
                    };
                    using var preview = new PrintPreviewDialog { Document = pd, Width = 780, Height = 640, StartPosition = FormStartPosition.CenterParent };
                    preview.ShowDialog(dlg);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(dlg, $"Print preview unavailable: {ex.Message}", "Print", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            };

            var btnSave = UIComponents.CreateRoundedButton("💾 Save Slip (.txt)", UITheme.SuccessGreen, Color.White, 148, 34);
            btnSave.Location = new Point(174, 12);
            btnSave.Click += (s, e) =>
            {
                using var sfd = new SaveFileDialog
                {
                    Filter = "Text Receipt (*.txt)|*.txt",
                    FileName = $"{code}_Receipt.txt"
                };
                if (sfd.ShowDialog(dlg) == DialogResult.OK)
                {
                    File.WriteAllText(sfd.FileName, receiptText, new UTF8Encoding(true));
                    MessageBox.Show(dlg, $"Receipt saved to:\n{sfd.FileName}", "Saved", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            };

            var btnClose = UIComponents.CreateRoundedButton("Close", UITheme.TextMuted, Color.White, 100, 34);
            btnClose.Click += (s, e) => dlg.Close();

            footer.Controls.AddRange(new Control[] { btnPrint, btnSave, btnClose });
            UIComponents.ApplyDynamicFilterLayout(footer, 16, 10);

            var bodyPanel = new Panel { Dock = DockStyle.Fill, Padding = new Padding(18), BackColor = UITheme.SurfaceBg };
            var txtPreview = new TextBox
            {
                Dock = DockStyle.Fill,
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                BackColor = Color.White,
                ForeColor = UITheme.TextDark,
                Font = new Font("Consolas", 10f, FontStyle.Regular),
                BorderStyle = BorderStyle.FixedSingle,
                Text = receiptText
            };
            bodyPanel.Controls.Add(txtPreview);

            dlg.Controls.Add(bodyPanel);
            dlg.Controls.Add(footer);
            dlg.Controls.Add(hdr);
            bodyPanel.BringToFront();
            dlg.ShowDialog(owner);
        }

        // =====================================================================
        // 2. QUICK POST-WASH FEEDBACK MODAL (BOOKINGS -> CUSTOMER FEEDBACK)
        // =====================================================================
        public static Task<bool> ShowQuickBookingFeedbackDialogAsync(
            Form owner,
            ApiClient api,
            int bookingId,
            string bookingCode,
            int customerId,
            string customerName)
        {
            bool saved = false;
            if (customerId <= 0)
            {
                MessageBox.Show(owner, "This booking has no linked customer record to rate.", "Feedback", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return Task.FromResult(false);
            }

            using var dlg = new Form
            {
                Text = $"Rate Completed Service • {bookingCode}",
                Size = new Size(465, 385),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = UITheme.LightBg
            };

            var pnl = new Panel { Dock = DockStyle.Fill, Padding = new Padding(22), BackColor = UITheme.CardBg };
            int top = 14;

            pnl.Controls.Add(new Label
            {
                Text = $"Customer: {customerName}  •  Ref: {bookingCode}",
                Location = new Point(18, top),
                AutoSize = true,
                Font = UITheme.BoldBodyFont,
                ForeColor = UITheme.PrimaryBurgundy,
                UseMnemonic = false
            });
            top += 30;

            pnl.Controls.Add(new Label
            {
                Text = "Feedback Category *",
                Location = new Point(18, top),
                AutoSize = true,
                Font = UITheme.BoldSmallFont,
                UseMnemonic = false
            });
            top += 20;

            var cmbType = new ComboBox
            {
                Location = new Point(18, top),
                Size = new Size(405, 26),
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = UITheme.BodyFont
            };
            cmbType.Items.AddRange(new object[]
            {
                "Service Quality & Cleanliness",
                "Speed & Waiting Time",
                "Staff Politeness & Professionalism",
                "Pricing & Value",
                "General / Overall Experience",
                "Complaint / Service Issue"
            });
            cmbType.SelectedIndex = 0;
            pnl.Controls.Add(cmbType);
            top += 36;

            pnl.Controls.Add(new Label
            {
                Text = "Star Rating (1★ – 5★) *",
                Location = new Point(18, top),
                AutoSize = true,
                Font = UITheme.BoldSmallFont,
                UseMnemonic = false
            });
            top += 20;

            var cmbRating = new ComboBox
            {
                Location = new Point(18, top),
                Size = new Size(405, 26),
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = UITheme.BodyFont
            };
            cmbRating.Items.AddRange(new object[]
            {
                "5 - ★★★★★ Excellent",
                "4 - ★★★★☆ Very Good",
                "3 - ★★★☆☆ Satisfactory",
                "2 - ★★☆☆☆ Needs Improvement",
                "1 - ★☆☆☆☆ Poor / Complaint"
            });
            cmbRating.SelectedIndex = 0;
            pnl.Controls.Add(cmbRating);
            top += 36;

            pnl.Controls.Add(new Label
            {
                Text = "Customer Comments",
                Location = new Point(18, top),
                AutoSize = true,
                Font = UITheme.BoldSmallFont,
                UseMnemonic = false
            });
            top += 20;

            var txtComments = new TextBox
            {
                Location = new Point(18, top),
                Size = new Size(405, 74),
                Multiline = true,
                Font = UITheme.BodyFont,
                PlaceholderText = "Optional comments about wash quality, shine, or detailer care..."
            };
            pnl.Controls.Add(txtComments);
            top += 86;

            var btnSave = UIComponents.CreateRoundedButton("Submit Feedback", UITheme.PrimaryBurgundy, Color.White, 405, 38);
            btnSave.Location = new Point(18, top);
            btnSave.Click += async (s, e) =>
            {
                int rating = Math.Clamp(5 - cmbRating.SelectedIndex, 1, 5);
                string fbType = cmbType.SelectedItem?.ToString() ?? "Service Quality & Cleanliness";
                btnSave.Enabled = false;
                var (ok, msg) = await api.CreateTenantFeedbackAsync(customerId, bookingId, rating, txtComments.Text.Trim(), fbType);
                btnSave.Enabled = true;
                if (ok)
                {
                    saved = true;
                    MessageBox.Show(dlg, msg, "Feedback Recorded", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    dlg.Close();
                }
                else
                {
                    MessageBox.Show(dlg, $"Failed to record feedback: {msg}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            };
            pnl.Controls.Add(btnSave);

            dlg.Controls.Add(pnl);
            UIComponents.ShowScaledDialog(dlg, owner);
            return Task.FromResult(saved);
        }

        // =====================================================================
        // 3. TENANT TEAM LOGIN ACCOUNTS MODAL (ISOLATED PER TENANT)
        // =====================================================================
        public static async Task ShowTeamAccountsDialogAsync(Form owner, ApiClient api)
        {
            var teamSize = UIComponents.GetProportionalDialogSize(owner, 0.72, 0.72, minW: 880, minH: 580, maxW: 1380, maxH: 880);
            using var dlg = new Form
            {
                Text = $"Team Login Accounts • {api.CurrentUserCompanyName ?? "Tenant"}",
                AutoScaleMode = AutoScaleMode.None,
                Size = teamSize,
                MinimumSize = new Size(760, 500),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.Sizable,
                BackColor = UITheme.SurfaceBg,
                KeyPreview = true
            };
            dlg.KeyDown += (_, ev) => { if (ev.KeyCode == Keys.Escape) dlg.Close(); };

            var btnAddAccount = UIComponents.CreateRoundedButton("+ New Manager / Staff Login", UITheme.PrimaryBurgundy, Color.White, 225, 36);
            var topBar = UIComponents.CreatePageHeader(
                "Manage Manager & Staff Login Credentials",
                "Isolated strictly to your company. Create new logins or reset forgotten passwords.",
                "🔑",
                btnAddAccount);

            var pnlGrid = new Panel { Dock = DockStyle.Fill, Padding = new Padding(18), BackColor = UITheme.SurfaceBg };
            bool isMultiBranch = api.IsGoldPlan || api.HasModule("MultiBranch");
            var grid = UIComponents.CreateModernGrid("No login accounts found for this tenant.");
            grid.Columns.Add("UserId", "UserId");
            grid.Columns["UserId"]!.Visible = false;
            grid.Columns.Add("Email", "Login Email");
            grid.Columns.Add("Role", "Assigned Role");
            grid.Columns.Add("Branch", "Assigned Branch");
            grid.Columns["Branch"]!.Visible = isMultiBranch;
            grid.Columns.Add("Status", "Account Status");
            grid.Columns["Email"]!.FillWeight = 165;
            grid.Columns["Role"]!.FillWeight = 85;
            grid.Columns["Branch"]!.FillWeight = 115;
            grid.Columns["Status"]!.FillWeight = 80;
            grid.Columns.Add(new DataGridViewButtonColumn
            {
                Name = "ColResetPwd",
                HeaderText = "Password",
                Text = "Reset Password",
                UseColumnTextForButtonValue = true,
                FillWeight = 95
            });
            pnlGrid.Controls.Add(grid);

            async Task LoadAccountsAsync()
            {
                var data = await api.GetTenantTeamAccountsAsync();
                if (dlg.IsDisposed || grid.IsDisposed) return;
                grid.Rows.Clear();
                if (data.HasValue && data.Value.ValueKind == JsonValueKind.Array)
                {
                    foreach (var u in data.Value.EnumerateArray())
                    {
                        string uid = u.GetProperty("userId").GetString() ?? "";
                        string email = u.GetProperty("email").GetString() ?? "";
                        string role = u.GetProperty("role").GetString() ?? "Staff";
                        string branch = u.TryGetProperty("branchName", out var bn) ? bn.GetString() ?? "-" : "-";
                        bool locked = u.TryGetProperty("isLocked", out var lk) && lk.GetBoolean();
                        int idx = grid.Rows.Add(uid, email, role, branch, locked ? "Locked" : "Active");
                        grid.Rows[idx].Cells["Status"].Style.ForeColor = locked ? UITheme.DangerRed : UITheme.SuccessGreen;
                        grid.Rows[idx].Cells["Status"].Style.Font = UITheme.BoldBodyFont;
                    }
                }
            }

            btnAddAccount.Click += async (s, e) =>
            {
                var branchItems = new List<(int Id, string Name)>();
                if (isMultiBranch)
                {
                    var brData = await api.GetTenantBranchesAsync();
                    if (brData.HasValue && brData.Value.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var br in brData.Value.EnumerateArray())
                        {
                            int bid = br.TryGetProperty("branchId", out var bi) && bi.ValueKind == JsonValueKind.Number ? bi.GetInt32() : 0;
                            string bname = br.TryGetProperty("branchName", out var bn) ? bn.GetString() ?? "" : "";
                            if (bid > 0 && !string.IsNullOrWhiteSpace(bname)) branchItems.Add((bid, bname));
                        }
                    }
                }

                using var addDlg = UIComponents.CreateModalDialog(dlg, "Create Manager / Staff Login", 440, isMultiBranch ? 390 : 325);
                int y = 18;
                addDlg.Controls.Add(new Label { Text = "Login Email *", Location = new Point(20, y), AutoSize = true, Font = UITheme.BoldSmallFont });
                var tEmail = new TextBox { Location = new Point(20, y + 20), Size = new Size(380, 26), Font = UITheme.BodyFont, PlaceholderText = "staff.member@carwash.com" };
                y += 58;
                addDlg.Controls.Add(new Label { Text = "Role *", Location = new Point(20, y), AutoSize = true, Font = UITheme.BoldSmallFont });
                var cmbRole = new ComboBox { Location = new Point(20, y + 20), Size = new Size(380, 26), DropDownStyle = ComboBoxStyle.DropDownList, Font = UITheme.BodyFont };
                cmbRole.Items.AddRange(new object[] { "Staff", "Manager" });
                cmbRole.SelectedIndex = 0;
                y += 58;

                ComboBox? cmbBranch = null;
                if (isMultiBranch)
                {
                    addDlg.Controls.Add(new Label { Text = "Assigned Branch *", Location = new Point(20, y), AutoSize = true, Font = UITheme.BoldSmallFont });
                    cmbBranch = new ComboBox { Location = new Point(20, y + 20), Size = new Size(380, 26), DropDownStyle = ComboBoxStyle.DropDownList, Font = UITheme.BodyFont };
                    foreach (var bi in branchItems) cmbBranch.Items.Add(bi.Name);
                    if (cmbBranch.Items.Count > 0) cmbBranch.SelectedIndex = 0;
                    addDlg.Controls.Add(cmbBranch);
                    y += 58;
                }

                addDlg.Controls.Add(new Label { Text = "Initial Password * (min 8 chars, e.g. Staff123!)", Location = new Point(20, y), AutoSize = true, Font = UITheme.BoldSmallFont });
                var tPwd = new TextBox { Location = new Point(20, y + 20), Size = new Size(380, 26), Font = UITheme.BodyFont, UseSystemPasswordChar = true };
                y += 60;

                var btnSave = UIComponents.CreateRoundedButton("Create Login Account", UITheme.PrimaryBurgundy, Color.White, 380, 38);
                btnSave.Location = new Point(20, y);
                btnSave.Click += async (sender, ev) =>
                {
                    int? selBranchId = null;
                    string? selBranchName = null;
                    if (cmbBranch != null && cmbBranch.SelectedIndex >= 0 && cmbBranch.SelectedIndex < branchItems.Count)
                    {
                        selBranchId = branchItems[cmbBranch.SelectedIndex].Id;
                        selBranchName = branchItems[cmbBranch.SelectedIndex].Name;
                    }
                    btnSave.Enabled = false;
                    var (ok, msg) = await api.CreateTenantTeamAccountAsync(tEmail.Text.Trim(), tPwd.Text, cmbRole.SelectedItem?.ToString() ?? "Staff", selBranchId, selBranchName);
                    btnSave.Enabled = true;
                    MessageBox.Show(addDlg, msg, ok ? "Created" : "Failed", MessageBoxButtons.OK, ok ? MessageBoxIcon.Information : MessageBoxIcon.Error);
                    if (ok) addDlg.Close();
                };
                addDlg.AcceptButton = btnSave;
                addDlg.Controls.AddRange(new Control[] { tEmail, cmbRole, tPwd, btnSave });
                UIComponents.ShowScaledDialog(addDlg, dlg);
                await LoadAccountsAsync();
            };

            grid.CellContentClick += async (s, e) =>
            {
                if (e.RowIndex < 0 || e.ColumnIndex != grid.Columns["ColResetPwd"]!.Index) return;
                string uid = grid.Rows[e.RowIndex].Cells["UserId"].Value?.ToString() ?? "";
                string email = grid.Rows[e.RowIndex].Cells["Email"].Value?.ToString() ?? "";

                using var rstDlg = new Form
                {
                    Text = $"Reset Password • {email}",
                    Size = new Size(420, 210),
                    StartPosition = FormStartPosition.CenterParent,
                    FormBorderStyle = FormBorderStyle.FixedDialog,
                    MaximizeBox = false,
                    MinimizeBox = false,
                    BackColor = UITheme.CardBg
                };
                rstDlg.Controls.Add(new Label { Text = $"New Password for {email} * (min 6 chars)", Location = new Point(20, 18), AutoSize = true, Font = UITheme.BoldSmallFont, UseMnemonic = false });
                var tNewPwd = new TextBox { Location = new Point(20, 42), Size = new Size(360, 26), Font = UITheme.BodyFont, UseSystemPasswordChar = true };
                var btnApply = UIComponents.CreateRoundedButton("Apply New Password", UITheme.PrimaryBurgundy, Color.White, 360, 38);
                btnApply.Location = new Point(20, 92);
                btnApply.Click += async (sender, ev) =>
                {
                    btnApply.Enabled = false;
                    var (ok, msg) = await api.ResetTenantTeamPasswordAsync(uid, tNewPwd.Text);
                    btnApply.Enabled = true;
                    MessageBox.Show(rstDlg, msg, ok ? "Password Updated" : "Failed", MessageBoxButtons.OK, ok ? MessageBoxIcon.Information : MessageBoxIcon.Error);
                    if (ok) rstDlg.Close();
                };
                rstDlg.Controls.AddRange(new Control[] { tNewPwd, btnApply });
                UIComponents.ShowScaledDialog(rstDlg, dlg);
                await LoadAccountsAsync();
            };

            dlg.Controls.Add(pnlGrid);
            dlg.Controls.Add(topBar);
            pnlGrid.BringToFront();
            await LoadAccountsAsync();
            dlg.ShowDialog(owner);
        }

        // =====================================================================
        // 4. MANAGER CONSOLE: TEAM & STAFF MANAGEMENT VIEW
        // =====================================================================
        public static async Task ShowManagerEmployeesViewAsync(Form owner, Panel contentPanel, ApiClient api)
        {
            contentPanel.Controls.Clear();

            var btnAdd = UIComponents.CreateRoundedButton("+ Add Crew Member", UITheme.PrimaryBurgundy, Color.White, 175, 36);
            var topPanel = UIComponents.CreatePageHeader(
                "Staff & Detailing Team",
                "View active bay detailers, toggle duty availability, and manage operational assignments",
                "🧑‍🔧",
                btnAdd,
                api.IsPlatinumPlan ? "★ PLATINUM PLAN" : "BASIC PLAN",
                api.IsPlatinumPlan);
            contentPanel.Controls.Add(topPanel);

            var filterBar = new Panel { Dock = DockStyle.Top, Height = 56, BackColor = UITheme.CardBg, Padding = new Padding(20, 11, 20, 11) };
            filterBar.Controls.Add(new Panel { Dock = DockStyle.Bottom, Height = 1, BackColor = UITheme.SoftBorder });

            var txtSearch = new TextBox { Location = new Point(20, 14), Size = new Size(250, 28), Font = UITheme.BodyFont, PlaceholderText = "Search name, code, role, or phone..." };
            var cmbStatus = new ComboBox { Location = new Point(282, 14), Size = new Size(135, 28), DropDownStyle = ComboBoxStyle.DropDownList, Font = UITheme.BodyFont };
            cmbStatus.Items.AddRange(new object[] { "All Staff", "Active Duty", "Inactive" });
            cmbStatus.SelectedIndex = 0;

            var btnExport = UIComponents.CreateRoundedButton("Export PDF", UITheme.SuccessGreen, Color.White, 115, 32);
            btnExport.Location = new Point(429, 12);

            var lblSummary = new Label
            {
                Text = "Total: 0  •  Active Duty: 0",
                Font = UITheme.BoldSmallFont,
                ForeColor = UITheme.PrimaryBurgundy,
                AutoSize = true,
                UseMnemonic = false
            };

            filterBar.Controls.AddRange(new Control[] { txtSearch, cmbStatus, btnExport, lblSummary });
            UIComponents.ApplyDynamicFilterLayout(filterBar, 20, 10);
            contentPanel.Controls.Add(filterBar);

            var pnlBody = new Panel { Dock = DockStyle.Fill, BackColor = UITheme.SurfaceBg, Padding = new Padding(20) };
            var grid = UIComponents.CreateModernGrid("No staff members found.");
            grid.Columns.Add("Id", "ID");
            grid.Columns["Id"]!.Visible = false;
            grid.Columns.Add("Code", "Employee Code");
            grid.Columns.Add("Name", "Full Name");
            grid.Columns.Add("Position", "Role / Position");
            grid.Columns.Add("Phone", "Contact Number");
            grid.Columns.Add("Assigned", "Assigned Washes");
            grid.Columns.Add("Status", "Duty Status");

            grid.Columns.Add(UIComponents.CreateRowMenuColumn("ColActions", "Actions"));

            pnlBody.Controls.Add(grid);
            contentPanel.Controls.Add(pnlBody);
            ArrangePanels(contentPanel, topPanel, filterBar, pnlBody);

            var all = new List<(int Id, string Code, string Name, string Position, string Phone, int Assigned, bool IsActive)>();

            void ApplyFilter()
            {
                string q = txtSearch.Text.Trim();
                string st = cmbStatus.SelectedItem?.ToString() ?? "All Staff";
                grid.Rows.Clear();
                foreach (var emp in all)
                {
                    if (st == "Active Duty" && !emp.IsActive) continue;
                    if (st == "Inactive" && emp.IsActive) continue;
                    if (!string.IsNullOrEmpty(q) &&
                        !emp.Code.Contains(q, StringComparison.OrdinalIgnoreCase) &&
                        !emp.Name.Contains(q, StringComparison.OrdinalIgnoreCase) &&
                        !emp.Position.Contains(q, StringComparison.OrdinalIgnoreCase) &&
                        !emp.Phone.Contains(q, StringComparison.OrdinalIgnoreCase)) continue;

                    int idx = grid.Rows.Add(emp.Id, emp.Code, emp.Name, emp.Position, string.IsNullOrWhiteSpace(emp.Phone) ? "—" : emp.Phone, emp.Assigned, emp.IsActive ? "Active Duty" : "Inactive");
                    var row = grid.Rows[idx];
                    row.Cells["Status"].Style.ForeColor = emp.IsActive ? UITheme.SuccessGreen : UITheme.DangerRed;
                    row.Cells["Status"].Style.Font = UITheme.BoldBodyFont;
                    row.Tag = emp.IsActive;
                }
                int act = all.Count(x => x.IsActive);
                lblSummary.Text = $"Total: {all.Count}  •  Active Duty: {act}  •  Inactive: {all.Count - act}";
                filterBar.PerformLayout();
            }

            async Task LoadAsync()
            {
                var res = await api.GetTenantEmployeesAsync(includeInactive: true);
                if (contentPanel.IsDisposed || grid.IsDisposed || !contentPanel.Controls.Contains(topPanel)) return;
                all.Clear();
                if (res.HasValue && res.Value.ValueKind == JsonValueKind.Array)
                {
                    foreach (var e in res.Value.EnumerateArray())
                    {
                        all.Add((
                            e.GetProperty("employeeId").GetInt32(),
                            e.TryGetProperty("employeeCode", out var ec) ? ec.GetString() ?? "" : "",
                            e.TryGetProperty("employeeName", out var en) ? en.GetString() ?? "" : "",
                            e.TryGetProperty("position", out var ps) ? ps.GetString() ?? "" : "",
                            e.TryGetProperty("contactNumber", out var ph) ? ph.GetString() ?? "" : "",
                            e.TryGetProperty("assignedBookings", out var ab) && ab.ValueKind == JsonValueKind.Number ? ab.GetInt32() : 0,
                            !e.TryGetProperty("isActive", out var ia) || ia.GetBoolean()
                        ));
                    }
                }
                ApplyFilter();
            }

            static Task<bool> ShowEmployeeFormAsync(Form parent, ApiClient client, int? empId, string curName, string curPhone, string curPos)
            {
                bool saved = false;
                using var dlg = new Form
                {
                    Text = empId.HasValue ? "Edit Crew Member" : "Add Crew Member",
                    Size = new Size(440, 345),
                    StartPosition = FormStartPosition.CenterParent,
                    FormBorderStyle = FormBorderStyle.FixedDialog,
                    MaximizeBox = false,
                    MinimizeBox = false,
                    BackColor = UITheme.CardBg
                };
                int top = 16;
                dlg.Controls.Add(new Label { Text = "Staff Name *", Location = new Point(20, top), AutoSize = true, Font = UITheme.BoldBodyFont });
                var tName = new TextBox { Location = new Point(20, top + 24), Size = new Size(380, 26), Font = UITheme.BodyFont, Text = curName };
                top += 62;
                dlg.Controls.Add(new Label { Text = "Contact Number *", Location = new Point(20, top), AutoSize = true, Font = UITheme.BoldBodyFont });
                var tPhone = new TextBox { Location = new Point(20, top + 24), Size = new Size(380, 26), Font = UITheme.BodyFont, Text = curPhone };
                top += 62;
                dlg.Controls.Add(new Label { Text = "Role / Position *", Location = new Point(20, top), AutoSize = true, Font = UITheme.BoldBodyFont });
                var cmbPos = new ComboBox { Location = new Point(20, top + 24), Size = new Size(380, 26), DropDownStyle = ComboBoxStyle.DropDownList, Font = UITheme.BodyFont };
                cmbPos.Items.AddRange(new object[] { "Carwash Specialist", "Senior Detailer", "Interior Detailing Specialist", "Branch Manager / Supervisor", "Detailer", "Washer" });
                if (!string.IsNullOrWhiteSpace(curPos) && !cmbPos.Items.Contains(curPos)) cmbPos.Items.Add(curPos);
                cmbPos.SelectedItem = !string.IsNullOrWhiteSpace(curPos) ? curPos : "Carwash Specialist";
                top += 68;

                var btnSave = UIComponents.CreateRoundedButton(empId.HasValue ? "Save Changes" : "Add Crew Member", UITheme.PrimaryBurgundy, Color.White, 380, 38);
                btnSave.Location = new Point(20, top);
                btnSave.Click += async (s, e) =>
                {
                    if (string.IsNullOrWhiteSpace(tName.Text))
                    {
                        MessageBox.Show(dlg, "Staff name is required.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                    btnSave.Enabled = false;
                    var (ok, msg) = empId.HasValue
                        ? await client.UpdateTenantEmployeeAsync(empId.Value, tName.Text.Trim(), tPhone.Text.Trim(), cmbPos.SelectedItem?.ToString())
                        : await client.CreateTenantEmployeeAsync(tName.Text.Trim(), tPhone.Text.Trim(), cmbPos.SelectedItem?.ToString());
                    btnSave.Enabled = true;
                    if (ok) { saved = true; dlg.Close(); }
                    else MessageBox.Show(dlg, $"Error: {msg}", "Failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
                };
                dlg.Controls.AddRange(new Control[] { tName, tPhone, cmbPos, btnSave });
                UIComponents.ShowScaledDialog(dlg, parent);
                return Task.FromResult(saved);
            }

            btnAdd.Click += async (s, e) =>
            {
                if (await ShowEmployeeFormAsync(owner, api, null, "", "09", "Carwash Specialist")) await LoadAsync();
            };
            btnExport.Click += (s, e) => CsvExportHelper.ExportGridToCsv(owner, grid, "Team_And_Staff");
            txtSearch.TextChanged += (s, e) => ApplyFilter();
            cmbStatus.SelectedIndexChanged += (s, e) => ApplyFilter();

            grid.CellContentClick += async (s, e) =>
            {
                if (e.RowIndex < 0) return;
                int id = Convert.ToInt32(grid.Rows[e.RowIndex].Cells["Id"].Value);
                string name = grid.Rows[e.RowIndex].Cells["Name"].Value?.ToString() ?? "";
                string pos = grid.Rows[e.RowIndex].Cells["Position"].Value?.ToString() ?? "";
                string phone = grid.Rows[e.RowIndex].Cells["Phone"].Value?.ToString() ?? "";
                if (phone == "—") phone = "";

                if (e.ColumnIndex == grid.Columns["ColActions"]!.Index)
                {
                    bool isActive = grid.Rows[e.RowIndex].Tag is bool b ? b : true;
                    UIComponents.ShowRowActionMenu(
                        grid,
                        e.RowIndex,
                        e.ColumnIndex,
                        ("Edit Staff", async () =>
                        {
                            if (await ShowEmployeeFormAsync(owner, api, id, name, phone, pos)) await LoadAsync();
                        }, UITheme.PrimaryBurgundy),
                        (isActive ? "Deactivate Staff" : "Activate Staff", async () =>
                        {
                            string actionWord = isActive ? "deactivate" : "activate";
                            if (MessageBox.Show(owner, $"Are you sure you want to {actionWord} staff member '{name}'?", "Confirm Status Change", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                                return;
                            var (ok, msg) = await api.ToggleTenantEmployeeStatusAsync(id);
                            if (!ok) MessageBox.Show(owner, $"Error: {msg}", "Failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
                            await LoadAsync();
                        }, isActive ? UITheme.DangerRed : UITheme.SuccessGreen));
                }
            };

            await LoadAsync();
        }

        // =====================================================================
        // 5. ACTIVITIES & FOLLOW-UPS HUB (2 TABS WITH FULL CRUD + BOOK WASH)
        // =====================================================================
        public static async Task ShowActivitiesAndFollowUpsHubAsync(
            Form owner,
            Panel contentPanel,
            ApiClient api,
            Action<int, string>? onBookCustomer = null,
            bool staffAssignedOnly = false)
        {
            contentPanel.Controls.Clear();

            var btnPrimary = UIComponents.CreateRoundedButton("Scan & Refresh", UITheme.PrimaryBurgundy, Color.White, 165, 36);
            if (staffAssignedOnly) btnPrimary.Visible = false;
            var topPanel = UIComponents.CreatePageHeader(
                staffAssignedOnly ? "Assigned CRM Follow-ups & Tasks" : "Activities & Retention Follow-ups",
                staffAssignedOnly
                    ? "View and update outreach follow-ups and CRM tasks assigned to you"
                    : "Track inactive-customer outreach, complaint recovery, and daily CRM call/SMS activity logs",
                "🔔",
                btnPrimary,
                api.IsPlatinumPlan ? "★ PLATINUM CRM" : "BASIC",
                api.IsPlatinumPlan);
            contentPanel.Controls.Add(topPanel);

            // Sub-tab switcher bar
            var tabBar = new Panel { Dock = DockStyle.Top, Height = 52, BackColor = UITheme.CardBg, Padding = new Padding(18, 9, 18, 9) };
            tabBar.Controls.Add(new Panel { Dock = DockStyle.Bottom, Height = 1, BackColor = UITheme.SoftBorder });

            var btnTabFollowUps = UIComponents.CreateRoundedButton("🔔 Retention Follow-ups", UITheme.PrimaryBurgundy, Color.White, 195, 32);
            btnTabFollowUps.Location = new Point(18, 10);
            var btnTabActivities = UIComponents.CreateRoundedButton("📋 Logged CRM Activities", UITheme.CardBg, UITheme.PrimaryBurgundy, 195, 32, outline: true);
            btnTabActivities.Location = new Point(223, 10);

            var lblTabHint = new Label
            {
                Text = "Follow-ups progress: Returned - Booking Made → Checked In → Completed (Paid)",
                Font = UITheme.SmallFont,
                ForeColor = UITheme.TextMuted,
                AutoSize = true,
                UseMnemonic = false
            };
            bool showActBranch = (api.IsGoldPlan || api.HasModule("MultiBranch")) && !staffAssignedOnly && string.IsNullOrWhiteSpace(api.CurrentUserBranchName);
            var actBranches = new List<(int Id, string Name)>();
            int? selectedActBranchId = null;
            ComboBox? cmbActBranch = null;
            if (showActBranch)
            {
                var brData = await api.GetTenantBranchesAsync();
                if (brData.HasValue && brData.Value.ValueKind == JsonValueKind.Array)
                {
                    foreach (var br in brData.Value.EnumerateArray())
                    {
                        int bid = br.TryGetProperty("branchId", out var bi) && bi.ValueKind == JsonValueKind.Number ? bi.GetInt32() : 0;
                        string bname = br.TryGetProperty("branchName", out var bn) ? bn.GetString() ?? "" : "";
                        if (bid > 0 && !string.IsNullOrWhiteSpace(bname)) actBranches.Add((bid, bname));
                    }
                }
                var lblBr = new Label { Text = "🏢 Branch:", Font = UITheme.BoldSmallFont, ForeColor = UITheme.PrimaryBurgundy, AutoSize = true, UseMnemonic = false };
                cmbActBranch = new ComboBox { Size = new Size(175, 26), DropDownStyle = ComboBoxStyle.DropDownList, Font = UITheme.BodyFont };
                cmbActBranch.Items.Add("All Branches");
                foreach (var b in actBranches) cmbActBranch.Items.Add(b.Name);
                cmbActBranch.SelectedIndex = 0;
                tabBar.Controls.AddRange(new Control[] { btnTabFollowUps, btnTabActivities, lblBr, cmbActBranch, lblTabHint });
            }
            else
            {
                tabBar.Controls.AddRange(new Control[] { btnTabFollowUps, btnTabActivities, lblTabHint });
            }
            UIComponents.ApplyDynamicFilterLayout(tabBar, 18, 10);
            contentPanel.Controls.Add(tabBar);

            var host = new Panel { Dock = DockStyle.Fill, BackColor = UITheme.SurfaceBg, Padding = new Padding(0, 6, 0, 0) };
            contentPanel.Controls.Add(host);
            ArrangePanels(contentPanel, topPanel, tabBar, host);

            bool onFollowUpsTab = true;

            void StyleTabButtons()
            {
                if (onFollowUpsTab)
                {
                    btnTabFollowUps.BackColor = UITheme.PrimaryBurgundy;
                    btnTabFollowUps.ForeColor = Color.White;
                    btnTabActivities.BackColor = UITheme.MutedRose;
                    btnTabActivities.ForeColor = UITheme.PrimaryBurgundy;
                    btnPrimary.Text = "Scan & Refresh";
                }
                else
                {
                    btnTabFollowUps.BackColor = UITheme.MutedRose;
                    btnTabFollowUps.ForeColor = UITheme.PrimaryBurgundy;
                    btnTabActivities.BackColor = UITheme.PrimaryBurgundy;
                    btnTabActivities.ForeColor = Color.White;
                    btnPrimary.Text = "+ Log CRM Activity";
                }
            }

            async Task RenderFollowUpsTabAsync(bool runGenerate)
            {
                onFollowUpsTab = true;
                StyleTabButtons();
                host.Controls.Clear();

                var bar = new Panel { Dock = DockStyle.Top, Height = 50, BackColor = UITheme.CardBg, Padding = new Padding(20, 10, 20, 10) };
                bar.Controls.Add(new Panel { Dock = DockStyle.Bottom, Height = 1, BackColor = UITheme.SoftBorder });

                var txtSearch = new TextBox { Location = new Point(20, 12), Size = new Size(215, 26), Font = UITheme.BodyFont, PlaceholderText = "Search customer, reason, offer..." };
                var cmbFilter = new ComboBox { Location = new Point(247, 12), Size = new Size(185, 26), DropDownStyle = ComboBoxStyle.DropDownList, Font = UITheme.BodyFont };
                cmbFilter.Items.AddRange(new object[] { "All", "Pending", "Scheduled", "Returned - Booking Made", "Returned - Checked In", "Completed", "Cancelled" });
                cmbFilter.SelectedIndex = 0;

                var btnAddFu = UIComponents.CreateRoundedButton("+ Add Follow-up", UITheme.GoldAccent, Color.Black, 145, 30);
                btnAddFu.Location = new Point(444, 10);
                btnAddFu.Visible = !staffAssignedOnly;

                var btnExport = UIComponents.CreateRoundedButton("Export PDF", UITheme.SuccessGreen, Color.White, 110, 30);
                btnExport.Location = new Point(staffAssignedOnly ? 444 : 601, 10);

                bar.Controls.AddRange(new Control[] { txtSearch, cmbFilter, btnAddFu, btnExport });
                UIComponents.ApplyDynamicFilterLayout(bar, 20, 10);
                host.Controls.Add(bar);

                var pnlBody = new Panel { Dock = DockStyle.Fill, BackColor = UITheme.CardBg, Padding = new Padding(18) };
                var grid = UIComponents.CreateModernGrid("No follow-ups found.");
                grid.Columns.Add("Id", "ID");
                grid.Columns["Id"]!.Visible = false;
                grid.Columns.Add("CustomerId", "CustomerId");
                grid.Columns["CustomerId"]!.Visible = false;
                grid.Columns.Add("Customer", "Customer Name");
                grid.Columns.Add("Phone", "Contact Number");
                grid.Columns.Add("LastVisit", "Last Visit");
                grid.Columns.Add("InactiveDays", "Inactive");
                grid.Columns.Add("Reason", "Trigger / Subject");
                grid.Columns.Add("Recommendation", "Notes / Offer");
                grid.Columns.Add("Scheduled", "Scheduled");
                grid.Columns.Add("Status", "Status");

                grid.Columns["Recommendation"]!.FillWeight = 140;
                grid.Columns.Add(UIComponents.CreateRowMenuColumn("ColFuActions", "Actions"));

                pnlBody.Controls.Add(grid);
                host.Controls.Add(pnlBody);
                host.Controls.SetChildIndex(pnlBody, 0);
                host.Controls.SetChildIndex(bar, 1);

                var rowsCache = new List<(int Id, int CustId, string Cust, string Phone, string LastVisit, int Days, string Reason, string Rec, string Sched, string Status, DateTime SchedDt)>();

                void ApplyFuFilter()
                {
                    string q = txtSearch.Text.Trim();
                    grid.Rows.Clear();
                    foreach (var r in rowsCache)
                    {
                        if (!string.IsNullOrEmpty(q) &&
                            !r.Cust.Contains(q, StringComparison.OrdinalIgnoreCase) &&
                            !r.Reason.Contains(q, StringComparison.OrdinalIgnoreCase) &&
                            !r.Rec.Contains(q, StringComparison.OrdinalIgnoreCase)) continue;

                        int idx = grid.Rows.Add(r.Id, r.CustId, r.Cust, r.Phone, r.LastVisit, $"{r.Days}d", r.Reason, r.Rec, r.Sched, r.Status);
                        var row = grid.Rows[idx];
                        row.Tag = r.SchedDt;
                        row.Cells["Status"].Style.Font = UITheme.BoldBodyFont;
                        row.Cells["Status"].Style.ForeColor = (r.Status == "Completed" || r.Status == "Booked")
                            ? UITheme.SuccessGreen
                            : (r.Status == "Returned - Booking Made" || r.Status == "Returned - Checked In"
                                ? UITheme.InfoBlue
                                : (r.Status == "Cancelled" ? UITheme.DangerRed : UITheme.WarningAmber));
                    }
                }

                async Task LoadFuAsync(string? statusFilter, bool generate)
                {
                    if (generate)
                    {
                        await api.GenerateTenantFollowUpsAsync();
                        if (host.IsDisposed || grid.IsDisposed || !contentPanel.Controls.Contains(topPanel)) return;
                    }
                    var acts = await api.GetTenantFollowUpsAsync(statusFilter, selectedActBranchId);
                    if (host.IsDisposed || grid.IsDisposed || !contentPanel.Controls.Contains(topPanel)) return;

                    rowsCache.Clear();
                    if (acts.HasValue && acts.Value.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var a in acts.Value.EnumerateArray())
                        {
                            int id = a.TryGetProperty("followUpId", out var fid) ? fid.GetInt32() : (a.TryGetProperty("id", out var idp) ? idp.GetInt32() : 0);
                            int custId = a.TryGetProperty("customerId", out var cid) ? cid.GetInt32() : 0;
                            string cust = a.TryGetProperty("customerName", out var cn) ? cn.GetString() ?? "" : "";
                            string phone = a.TryGetProperty("customerPhone", out var cph) ? cph.GetString() ?? "" : "";
                            string lastVisit = a.TryGetProperty("lastVisit", out var lv) ? lv.GetString() ?? "—" : "—";
                            int days = a.TryGetProperty("inactiveDays", out var idays) ? idays.GetInt32() : 0;
                            string reason = a.TryGetProperty("reason", out var rs) ? rs.GetString() ?? "" : (a.TryGetProperty("subject", out var sb) ? sb.GetString() ?? "" : "");
                            string notes = a.TryGetProperty("notes", out var nts) ? nts.GetString() ?? "" : (a.TryGetProperty("recommendedOffer", out var ro) ? ro.GetString() ?? "" : "");
                            DateTime sdt = a.TryGetProperty("scheduledDate", out var sd) && sd.TryGetDateTime(out var dt) ? dt : DateTime.UtcNow;
                            string st = a.TryGetProperty("status", out var stp) ? stp.GetString() ?? "Pending" : "Pending";
                            rowsCache.Add((id, custId, cust, phone, lastVisit, days, reason, notes, sdt.ToLocalTime().ToString("MMM dd, yyyy"), st, sdt));
                        }
                    }
                    ApplyFuFilter();
                }

                txtSearch.TextChanged += (s, e) => ApplyFuFilter();
                cmbFilter.SelectedIndexChanged += async (s, e) => await LoadFuAsync(cmbFilter.SelectedItem?.ToString(), false);
                btnExport.Click += (s, e) => CsvExportHelper.ExportGridToCsv(owner, grid, "Retention_FollowUps");

                btnAddFu.Click += async (s, e) =>
                {
                    await ShowCreateOrEditFollowUpDialogAsync(owner, api, null, 0, "", "", DateTime.Now, "Pending");
                    await LoadFuAsync(cmbFilter.SelectedItem?.ToString(), false);
                };

                grid.CellContentClick += (s, e) =>
                {
                    if (e.RowIndex < 0 || e.ColumnIndex != grid.Columns["ColFuActions"]!.Index) return;
                    var row = grid.Rows[e.RowIndex];
                    int id = Convert.ToInt32(row.Cells["Id"].Value);
                    int custId = Convert.ToInt32(row.Cells["CustomerId"].Value ?? 0);
                    string custName = row.Cells["Customer"].Value?.ToString() ?? "";
                    string curSubject = row.Cells["Reason"].Value?.ToString() ?? "";
                    string curNotes = row.Cells["Recommendation"].Value?.ToString() ?? "";
                    string curStatus = row.Cells["Status"].Value?.ToString() ?? "Pending";
                    DateTime curDate = row.Tag is DateTime dt ? dt.ToLocalTime() : DateTime.Now;

                    var menuItems = new List<(string Label, Action OnClick, Color? ForeColor)>
                    {
                        ("🔄 Update Status / Edit", () => owner.BeginInvoke(async () =>
                        {
                            await ShowCreateOrEditFollowUpDialogAsync(owner, api, id, custId, curSubject, curNotes, curDate, curStatus);
                            await LoadFuAsync(cmbFilter.SelectedItem?.ToString(), false);
                        }), UITheme.PrimaryBurgundy)
                    };

                    if (onBookCustomer != null)
                    {
                        menuItems.Add(("📅 Book Wash", () =>
                        {
                            if (custId > 0) onBookCustomer.Invoke(custId, custName);
                            else MessageBox.Show(owner, "This follow-up has no linked customer record.", "Book Wash", MessageBoxButtons.OK, MessageBoxIcon.Information);
                        }, UITheme.SuccessGreen));
                    }

                    if (!staffAssignedOnly)
                    {
                        menuItems.Add(("-", () => { }, null));
                        menuItems.Add(("📦 Archive Follow-up", () => owner.BeginInvoke(async () =>
                        {
                            if (MessageBox.Show(owner, $"Archive follow-up '{curSubject}'?", "Confirm Archive", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes)
                            {
                                var (ok, msg) = await api.DeleteTenantFollowUpAsync(id);
                                if (!ok) MessageBox.Show(owner, $"Archive failed: {msg}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                                await LoadFuAsync(cmbFilter.SelectedItem?.ToString(), false);
                            }
                        }), Color.FromArgb(146, 64, 14)));
                    }

                    UIComponents.ShowRowActionMenu(grid, e.RowIndex, e.ColumnIndex, menuItems.ToArray());
                };

                await LoadFuAsync("All", runGenerate);
            }

            async Task RenderActivitiesTabAsync()
            {
                onFollowUpsTab = false;
                StyleTabButtons();
                host.Controls.Clear();

                var bar = new Panel { Dock = DockStyle.Top, Height = 50, BackColor = UITheme.CardBg, Padding = new Padding(20, 10, 20, 10) };
                bar.Controls.Add(new Panel { Dock = DockStyle.Bottom, Height = 1, BackColor = UITheme.SoftBorder });

                var txtSearch = new TextBox { Location = new Point(20, 12), Size = new Size(220, 26), Font = UITheme.BodyFont, PlaceholderText = "Search subject, customer, staff..." };
                var cmbStatus = new ComboBox { Location = new Point(252, 12), Size = new Size(135, 26), DropDownStyle = ComboBoxStyle.DropDownList, Font = UITheme.BodyFont };
                cmbStatus.Items.AddRange(new object[] { "All", "Pending", "Completed", "Cancelled" });
                cmbStatus.SelectedIndex = 0;

                var btnLog = UIComponents.CreateRoundedButton("+ Log Activity", UITheme.GoldAccent, Color.Black, 135, 30);
                btnLog.Location = new Point(399, 10);
                btnLog.Visible = !staffAssignedOnly;

                var btnExport = UIComponents.CreateRoundedButton("Export PDF", UITheme.SuccessGreen, Color.White, 110, 30);
                btnExport.Location = new Point(staffAssignedOnly ? 399 : 546, 10);

                bar.Controls.AddRange(new Control[] { txtSearch, cmbStatus, btnLog, btnExport });
                UIComponents.ApplyDynamicFilterLayout(bar, 20, 10);
                host.Controls.Add(bar);

                var pnlBody = new Panel { Dock = DockStyle.Fill, BackColor = UITheme.CardBg, Padding = new Padding(18) };
                var grid = UIComponents.CreateModernGrid("No logged CRM activities yet.");
                grid.Columns.Add("Id", "ID");
                grid.Columns["Id"]!.Visible = false;
                grid.Columns.Add("Type", "Channel / Type");
                grid.Columns.Add("Subject", "Activity Subject");
                grid.Columns.Add("Customer", "Customer");
                grid.Columns.Add("Staff", "Assigned Staff");
                grid.Columns.Add("DueDate", "Due Date");
                grid.Columns.Add("Description", "Details");
                grid.Columns.Add("Status", "Status");

                grid.Columns["Subject"]!.FillWeight = 135;
                grid.Columns["Description"]!.FillWeight = 140;
                grid.Columns.Add(UIComponents.CreateRowMenuColumn("ColActActions", "Actions"));

                pnlBody.Controls.Add(grid);
                host.Controls.Add(pnlBody);
                host.Controls.SetChildIndex(pnlBody, 0);
                host.Controls.SetChildIndex(bar, 1);

                var cache = new List<(int Id, string Type, string Subject, string Customer, string Staff, string DueStr, DateTime? DueDt, string Desc, string Status)>();

                void ApplyActFilter()
                {
                    string q = txtSearch.Text.Trim();
                    string st = cmbStatus.SelectedItem?.ToString() ?? "All";
                    grid.Rows.Clear();
                    foreach (var a in cache)
                    {
                        if (st != "All" && !a.Status.Equals(st, StringComparison.OrdinalIgnoreCase)) continue;
                        if (!string.IsNullOrEmpty(q) &&
                            !a.Subject.Contains(q, StringComparison.OrdinalIgnoreCase) &&
                            !a.Customer.Contains(q, StringComparison.OrdinalIgnoreCase) &&
                            !a.Staff.Contains(q, StringComparison.OrdinalIgnoreCase) &&
                            !a.Desc.Contains(q, StringComparison.OrdinalIgnoreCase)) continue;

                        int idx = grid.Rows.Add(a.Id, a.Type, a.Subject, string.IsNullOrWhiteSpace(a.Customer) ? "General" : a.Customer, a.Staff, a.DueStr, a.Desc, a.Status);
                        var row = grid.Rows[idx];
                        row.Tag = a.DueDt;
                        row.Cells["Status"].Style.Font = UITheme.BoldBodyFont;
                        row.Cells["Status"].Style.ForeColor = a.Status == "Completed"
                            ? UITheme.SuccessGreen
                            : (a.Status == "Cancelled" ? UITheme.DangerRed : UITheme.WarningAmber);
                    }
                }

                async Task LoadActAsync()
                {
                    var res = await api.GetTenantActivitiesAsync(selectedActBranchId);
                    if (host.IsDisposed || grid.IsDisposed || !contentPanel.Controls.Contains(topPanel)) return;
                    cache.Clear();
                    if (res.HasValue && res.Value.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var a in res.Value.EnumerateArray())
                        {
                            int id = a.GetProperty("activityId").GetInt32();
                            string type = a.TryGetProperty("activityType", out var tp) ? tp.GetString() ?? "Call" : "Call";
                            string subj = a.TryGetProperty("subject", out var sb) ? sb.GetString() ?? "" : "";
                            string cust = a.TryGetProperty("customerName", out var cn) ? cn.GetString() ?? "" : "";
                            string staff = a.TryGetProperty("assignedEmployeeName", out var stf) ? stf.GetString() ?? "Unassigned" : "Unassigned";
                            DateTime? dueDt = a.TryGetProperty("dueDate", out var dd) && dd.TryGetDateTime(out var ddt) ? ddt : null;
                            string desc = a.TryGetProperty("description", out var ds) ? ds.GetString() ?? "" : "";
                            string st = a.TryGetProperty("status", out var stp) ? stp.GetString() ?? "Pending" : "Pending";
                            cache.Add((id, type, subj, cust, staff, dueDt.HasValue ? dueDt.Value.ToLocalTime().ToString("MMM dd, yyyy") : "—", dueDt, desc, st));
                        }
                    }
                    ApplyActFilter();
                }

                txtSearch.TextChanged += (s, e) => ApplyActFilter();
                cmbStatus.SelectedIndexChanged += (s, e) => ApplyActFilter();
                btnExport.Click += (s, e) => CsvExportHelper.ExportGridToCsv(owner, grid, "CRM_Activities");
                btnLog.Click += async (s, e) =>
                {
                    await ShowCreateOrEditActivityDialogAsync(owner, api, null, "Call", "", "", "Pending", DateTime.Now);
                    await LoadActAsync();
                };

                grid.CellContentClick += (s, e) =>
                {
                    if (e.RowIndex < 0 || e.ColumnIndex != grid.Columns["ColActActions"]!.Index) return;
                    var row = grid.Rows[e.RowIndex];
                    int id = Convert.ToInt32(row.Cells["Id"].Value);
                    string type = row.Cells["Type"].Value?.ToString() ?? "Call";
                    string subj = row.Cells["Subject"].Value?.ToString() ?? "";
                    string desc = row.Cells["Description"].Value?.ToString() ?? "";
                    DateTime dueDt = row.Tag is DateTime dt ? dt.ToLocalTime() : DateTime.Now;
                    string status = row.Cells["Status"].Value?.ToString() ?? "Pending";

                    var menuItems = new List<(string Label, Action OnClick, Color? ForeColor)>
                    {
                        ("✔ Mark Done", () => owner.BeginInvoke(async () =>
                        {
                            var (ok, msg) = await api.UpdateTenantActivityAsync(id, type, subj, desc, "Completed", dueDt, null);
                            if (!ok) MessageBox.Show(owner, $"Update failed: {msg}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                            await LoadActAsync();
                        }), UITheme.SuccessGreen),
                        ("✏ Edit Activity", () => owner.BeginInvoke(async () =>
                        {
                            await ShowCreateOrEditActivityDialogAsync(owner, api, id, type, subj, desc, status, dueDt);
                            await LoadActAsync();
                        }), UITheme.PrimaryBurgundy)
                    };

                    if (!staffAssignedOnly)
                    {
                        menuItems.Add(("-", () => { }, null));
                        menuItems.Add(("📦 Archive Activity", () => owner.BeginInvoke(async () =>
                        {
                            if (MessageBox.Show(owner, $"Archive activity '{subj}'?", "Confirm Archive", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes)
                            {
                                var (ok, msg) = await api.DeleteTenantActivityAsync(id);
                                if (!ok) MessageBox.Show(owner, $"Archive failed: {msg}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                                await LoadActAsync();
                            }
                        }), Color.FromArgb(146, 64, 14)));
                    }

                    UIComponents.ShowRowActionMenu(grid, e.RowIndex, e.ColumnIndex, menuItems.ToArray());
                };

                await LoadActAsync();
            }

            btnTabFollowUps.Click += async (s, e) => await RenderFollowUpsTabAsync(false);
            btnTabActivities.Click += async (s, e) => await RenderActivitiesTabAsync();
            if (cmbActBranch != null)
            {
                cmbActBranch.SelectedIndexChanged += async (s, e) =>
                {
                    selectedActBranchId = (cmbActBranch.SelectedIndex > 0 && cmbActBranch.SelectedIndex - 1 < actBranches.Count)
                        ? actBranches[cmbActBranch.SelectedIndex - 1].Id
                        : null;
                    if (onFollowUpsTab) await RenderFollowUpsTabAsync(false);
                    else await RenderActivitiesTabAsync();
                };
            }
            btnPrimary.Click += async (s, e) =>
            {
                if (onFollowUpsTab)
                {
                    btnPrimary.Enabled = false;
                    await RenderFollowUpsTabAsync(true);
                    btnPrimary.Enabled = true;
                }
                else
                {
                    await ShowCreateOrEditActivityDialogAsync(owner, api, null, "Call", "", "", "Pending", DateTime.Now);
                    await RenderActivitiesTabAsync();
                }
            };

            await RenderFollowUpsTabAsync(!staffAssignedOnly);
        }

        private static async Task ShowCreateOrEditFollowUpDialogAsync(
            Form owner,
            ApiClient api,
            int? followUpId,
            int curCustId,
            string curSubject,
            string curNotes,
            DateTime curScheduled,
            string curStatus)
        {
            using var dlg = new Form
            {
                Text = followUpId.HasValue ? "Edit Follow-up" : "Add Retention Follow-up",
                Size = new Size(470, 430),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = UITheme.CardBg
            };

            int top = 16;
            ComboBox? cmbCust = null;
            var custMap = new List<int>();
            if (!followUpId.HasValue)
            {
                dlg.Controls.Add(new Label { Text = "Customer (Optional)", Location = new Point(20, top), AutoSize = true, Font = UITheme.BoldSmallFont });
                cmbCust = new ComboBox { Location = new Point(20, top + 20), Size = new Size(410, 26), DropDownStyle = ComboBoxStyle.DropDownList, Font = UITheme.BodyFont };
                cmbCust.Items.Add("— General / No Specific Customer —");
                custMap.Add(0);
                var cDoc = await api.GetTenantCustomersAsync();
                if (cDoc.HasValue && cDoc.Value.ValueKind == JsonValueKind.Array)
                {
                    foreach (var c in cDoc.Value.EnumerateArray())
                    {
                        custMap.Add(c.GetProperty("customerId").GetInt32());
                        cmbCust.Items.Add($"{c.GetProperty("customerName").GetString()} ({c.GetProperty("contactNumber").GetString()})");
                    }
                }
                cmbCust.SelectedIndex = curCustId > 0 && custMap.Contains(curCustId) ? custMap.IndexOf(curCustId) : 0;
                dlg.Controls.Add(cmbCust);
                top += 54;
            }

            dlg.Controls.Add(new Label { Text = "Subject / Trigger *", Location = new Point(20, top), AutoSize = true, Font = UITheme.BoldSmallFont });
            var txtSubj = new TextBox { Location = new Point(20, top + 20), Size = new Size(410, 26), Font = UITheme.BodyFont, Text = curSubject };
            top += 54;

            dlg.Controls.Add(new Label { Text = "Scheduled Date *", Location = new Point(20, top), AutoSize = true, Font = UITheme.BoldSmallFont });
            var dtSched = new DateTimePicker { Location = new Point(20, top + 20), Size = new Size(200, 26), Format = DateTimePickerFormat.Short, Value = curScheduled < DateTimePicker.MinimumDateTime ? DateTime.Now : curScheduled };

            dlg.Controls.Add(new Label { Text = "Status *", Location = new Point(235, top), AutoSize = true, Font = UITheme.BoldSmallFont });
            var cmbSt = new ComboBox { Location = new Point(235, top + 20), Size = new Size(195, 26), DropDownStyle = ComboBoxStyle.DropDownList, Font = UITheme.BodyFont };
            cmbSt.Items.AddRange(new object[] { "Pending", "Scheduled", "Returned - Booking Made", "Returned - Checked In", "Completed", "Cancelled" });
            cmbSt.SelectedItem = cmbSt.Items.Contains(curStatus) ? curStatus : "Pending";
            top += 54;

            dlg.Controls.Add(new Label { Text = "Outreach Notes / Promo Offer", Location = new Point(20, top), AutoSize = true, Font = UITheme.BoldSmallFont });
            var txtNotes = new TextBox { Location = new Point(20, top + 20), Size = new Size(410, 68), Multiline = true, Font = UITheme.BodyFont, Text = curNotes };
            top += 100;

            var btnSave = UIComponents.CreateRoundedButton(followUpId.HasValue ? "Save Follow-up" : "Create Follow-up", UITheme.PrimaryBurgundy, Color.White, 410, 38);
            btnSave.Location = new Point(20, top);
            btnSave.Click += async (s, e) =>
            {
                if (string.IsNullOrWhiteSpace(txtSubj.Text))
                {
                    MessageBox.Show(dlg, "Subject is required.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                btnSave.Enabled = false;
                var (ok, msg) = followUpId.HasValue
                    ? await api.UpdateTenantFollowUpAsync(followUpId.Value, txtSubj.Text.Trim(), cmbSt.SelectedItem?.ToString() ?? "Pending", dtSched.Value, txtNotes.Text.Trim())
                    : await api.CreateTenantFollowUpAsync(cmbCust != null && cmbCust.SelectedIndex > 0 ? custMap[cmbCust.SelectedIndex] : null, txtSubj.Text.Trim(), txtNotes.Text.Trim(), dtSched.Value);
                btnSave.Enabled = true;
                if (ok) dlg.Close();
                else MessageBox.Show(dlg, $"Failed: {msg}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            };
            dlg.Controls.AddRange(new Control[] { txtSubj, dtSched, cmbSt, txtNotes, btnSave });
            dlg.Height = top + 90;
            UIComponents.ShowScaledDialog(dlg, owner);
        }

        private static async Task ShowCreateOrEditActivityDialogAsync(
            Form owner,
            ApiClient api,
            int? activityId,
            string curType,
            string curSubject,
            string curDesc,
            string curStatus,
            DateTime curDue)
        {
            using var dlg = new Form
            {
                Text = activityId.HasValue ? "Edit CRM Activity" : "Log CRM Activity",
                Size = new Size(470, 450),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = UITheme.CardBg
            };

            int top = 16;
            ComboBox? cmbCust = null;
            var custMap = new List<int>();
            ComboBox? cmbStaff = null;
            var staffMap = new List<int>();

            if (!activityId.HasValue)
            {
                dlg.Controls.Add(new Label { Text = "Customer (Optional)", Location = new Point(20, top), AutoSize = true, Font = UITheme.BoldSmallFont });
                cmbCust = new ComboBox { Location = new Point(20, top + 20), Size = new Size(200, 26), DropDownStyle = ComboBoxStyle.DropDownList, Font = UITheme.BodyFont };
                cmbCust.Items.Add("— General —");
                custMap.Add(0);
                var cDoc = await api.GetTenantCustomersAsync();
                if (cDoc.HasValue && cDoc.Value.ValueKind == JsonValueKind.Array)
                {
                    foreach (var c in cDoc.Value.EnumerateArray())
                    {
                        custMap.Add(c.GetProperty("customerId").GetInt32());
                        cmbCust.Items.Add(c.GetProperty("customerName").GetString() ?? "");
                    }
                }
                cmbCust.SelectedIndex = 0;

                dlg.Controls.Add(new Label { Text = "Assign Staff (Optional)", Location = new Point(235, top), AutoSize = true, Font = UITheme.BoldSmallFont });
                cmbStaff = new ComboBox { Location = new Point(235, top + 20), Size = new Size(195, 26), DropDownStyle = ComboBoxStyle.DropDownList, Font = UITheme.BodyFont };
                cmbStaff.Items.Add("— Unassigned —");
                staffMap.Add(0);
                var eDoc = await api.GetTenantEmployeesAsync();
                if (eDoc.HasValue && eDoc.Value.ValueKind == JsonValueKind.Array)
                {
                    foreach (var emp in eDoc.Value.EnumerateArray())
                    {
                        staffMap.Add(emp.GetProperty("employeeId").GetInt32());
                        cmbStaff.Items.Add(emp.GetProperty("employeeName").GetString() ?? "");
                    }
                }
                cmbStaff.SelectedIndex = 0;

                dlg.Controls.AddRange(new Control[] { cmbCust, cmbStaff });
                top += 54;
            }

            dlg.Controls.Add(new Label { Text = "Activity Type *", Location = new Point(20, top), AutoSize = true, Font = UITheme.BoldSmallFont });
            var cmbType = new ComboBox { Location = new Point(20, top + 20), Size = new Size(200, 26), DropDownStyle = ComboBoxStyle.DropDownList, Font = UITheme.BodyFont };
            cmbType.Items.AddRange(new object[] { "Call", "SMS / Viber", "Email", "Walk-in Inquiry", "Service Check-in" });
            if (!cmbType.Items.Contains(curType)) cmbType.Items.Add(curType);
            cmbType.SelectedItem = curType;

            dlg.Controls.Add(new Label { Text = "Due Date", Location = new Point(235, top), AutoSize = true, Font = UITheme.BoldSmallFont });
            var dtDue = new DateTimePicker { Location = new Point(235, top + 20), Size = new Size(195, 26), Format = DateTimePickerFormat.Short, Value = curDue < DateTimePicker.MinimumDateTime ? DateTime.Now : curDue };
            top += 54;

            dlg.Controls.Add(new Label { Text = "Subject *", Location = new Point(20, top), AutoSize = true, Font = UITheme.BoldSmallFont });
            var txtSubj = new TextBox { Location = new Point(20, top + 20), Size = new Size(410, 26), Font = UITheme.BodyFont, Text = curSubject };
            top += 54;

            ComboBox? cmbSt = null;
            if (activityId.HasValue)
            {
                dlg.Controls.Add(new Label { Text = "Status *", Location = new Point(20, top), AutoSize = true, Font = UITheme.BoldSmallFont });
                cmbSt = new ComboBox { Location = new Point(20, top + 20), Size = new Size(410, 26), DropDownStyle = ComboBoxStyle.DropDownList, Font = UITheme.BodyFont };
                cmbSt.Items.AddRange(new object[] { "Pending", "Completed", "Cancelled" });
                cmbSt.SelectedItem = cmbSt.Items.Contains(curStatus) ? curStatus : "Pending";
                dlg.Controls.Add(cmbSt);
                top += 54;
            }

            dlg.Controls.Add(new Label { Text = "Notes / Outcome", Location = new Point(20, top), AutoSize = true, Font = UITheme.BoldSmallFont });
            var txtDesc = new TextBox { Location = new Point(20, top + 20), Size = new Size(410, 66), Multiline = true, Font = UITheme.BodyFont, Text = curDesc };
            top += 98;

            var btnSave = UIComponents.CreateRoundedButton(activityId.HasValue ? "Save Activity" : "Log Activity", UITheme.PrimaryBurgundy, Color.White, 410, 38);
            btnSave.Location = new Point(20, top);
            btnSave.Click += async (s, e) =>
            {
                if (string.IsNullOrWhiteSpace(txtSubj.Text))
                {
                    MessageBox.Show(dlg, "Subject is required.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                btnSave.Enabled = false;
                var (ok, msg) = activityId.HasValue
                    ? await api.UpdateTenantActivityAsync(activityId.Value, cmbType.SelectedItem?.ToString() ?? "Call", txtSubj.Text.Trim(), txtDesc.Text.Trim(), cmbSt?.SelectedItem?.ToString() ?? "Pending", dtDue.Value, null)
                    : await api.CreateTenantActivityAsync(
                        cmbType.SelectedItem?.ToString() ?? "Call",
                        txtSubj.Text.Trim(),
                        txtDesc.Text.Trim(),
                        cmbCust != null && cmbCust.SelectedIndex > 0 ? custMap[cmbCust.SelectedIndex] : null,
                        cmbStaff != null && cmbStaff.SelectedIndex > 0 ? staffMap[cmbStaff.SelectedIndex] : null,
                        dtDue.Value);
                btnSave.Enabled = true;
                if (ok) dlg.Close();
                else MessageBox.Show(dlg, $"Failed: {msg}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            };
            dlg.Controls.AddRange(new Control[] { cmbType, dtDue, txtSubj, txtDesc, btnSave });
            dlg.Height = top + 90;
            UIComponents.ShowScaledDialog(dlg, owner);
        }

        // =====================================================================
        // 6. CLICK-TO-VIEW BOOKING & CUSTOMER DETAILS MODAL
        // =====================================================================
        public static void ShowBookingDetailsDialog(IWin32Window owner, JsonElement booking, Action<int>? onOpenCustomerProfile = null)
        {
            string code = booking.TryGetProperty("bookingCode", out var bc) ? bc.GetString() ?? "N/A" : "N/A";
            int customerId = booking.TryGetProperty("customerId", out var cid) && cid.ValueKind == JsonValueKind.Number ? cid.GetInt32() : 0;
            string custName = booking.TryGetProperty("customerName", out var cn) ? cn.GetString() ?? "Walk-in Customer" : "Walk-in Customer";
            string custPhone = booking.TryGetProperty("customerPhone", out var cp) ? cp.GetString() ?? "—" : "—";
            string custEmail = booking.TryGetProperty("customerEmail", out var ce) ? ce.GetString() ?? "" : "";
            string vehicle = booking.TryGetProperty("vehicleDetails", out var vd) ? vd.GetString() ?? "" : "";
            string detailer = booking.TryGetProperty("employeeName", out var en) ? en.GetString() ?? "Unassigned" : "Unassigned";
            string svcNames = booking.TryGetProperty("serviceName", out var sn) ? sn.GetString() ?? "Wash Service" : "Wash Service";
            string status = booking.TryGetProperty("bookingStatus", out var bs) ? bs.GetString() ?? "Pending" : "Pending";
            string payMethod = booking.TryGetProperty("paymentMethod", out var pm) ? pm.GetString() ?? "Cash" : "Cash";
            string rawPay = booking.TryGetProperty("paymentStatus", out var ps) ? ps.GetString() ?? "Unpaid" : "Unpaid";
            string payStatus = rawPay.Equals("Paid", StringComparison.OrdinalIgnoreCase) ? "Paid" : "Unpaid";
            decimal totalAmt = booking.TryGetProperty("totalAmount", out var ta) ? ta.GetDecimal() : 0m;
            decimal discountAmt = booking.TryGetProperty("discountAmount", out var da) && da.ValueKind == JsonValueKind.Number ? da.GetDecimal() : 0m;
            string promoCode = booking.TryGetProperty("appliedPromoCode", out var pc) ? pc.GetString() ?? "" : "";
            string promoStatus = booking.TryGetProperty("promoRedemptionStatus", out var prs) ? prs.GetString() ?? "" : "";
            string notes = booking.TryGetProperty("notes", out var nt) ? nt.GetString() ?? "" : "";

            int durMins = booking.TryGetProperty("durationMinutes", out var dm) && dm.ValueKind == JsonValueKind.Number && dm.GetInt32() > 0 ? dm.GetInt32() : 30;
            string schedText = "Not set";
            if (booking.TryGetProperty("bookingDate", out var bd) && bd.ValueKind == JsonValueKind.String && bd.TryGetDateTime(out var dtVal))
            {
                var startLoc = dtVal.ToLocalTime();
                var endLoc = booking.TryGetProperty("scheduledEndTime", out var se) && se.ValueKind == JsonValueKind.String && se.TryGetDateTime(out var seVal)
                    ? seVal.ToLocalTime()
                    : startLoc.AddMinutes(durMins);
                schedText = $"{startLoc:MMM dd, yyyy  hh:mm tt} – {endLoc:hh:mm tt} ({durMins} mins)";
            }

            var ownerCtrl = owner as Control;
            var bkSize = UIComponents.GetProportionalDialogSize(ownerCtrl, 0.56, 0.80, minW: 720, minH: 640, maxW: 1020, maxH: 960);
            int dlgW = bkSize.Width;
            int cardW = dlgW - 56;

            using var dlg = new Form
            {
                Text = $"Booking & Customer Details - {code}",
                AutoScaleMode = AutoScaleMode.None,
                Size = bkSize,
                MinimumSize = new Size(640, 540),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.Sizable,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = UITheme.LightBg
            };

            var body = new Panel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                Padding = new Padding(18, 14, 18, 16),
                BackColor = UITheme.LightBg
            };

            var footer = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 64,
                BackColor = UITheme.CardBg,
                Padding = new Padding(20, 10, 20, 10)
            };
            footer.Paint += (s, e) =>
            {
                using var pen = new Pen(UITheme.BorderColor, 1);
                e.Graphics.DrawLine(pen, 0, 0, footer.Width, 0);
            };

            int y = 12;

            // Header Banner Card
            var hdrCard = new Panel
            {
                Location = new Point(18, y),
                Size = new Size(cardW, 88),
                BackColor = UITheme.CardBg,
                Padding = new Padding(14)
            };
            hdrCard.Paint += (s, e) => ControlPaint.DrawBorder(e.Graphics, hdrCard.ClientRectangle, UITheme.BorderColor, ButtonBorderStyle.Solid);

            Color stBg = status switch
            {
                "Completed" => Color.FromArgb(220, 252, 231),
                "In Progress" => Color.FromArgb(219, 234, 254),
                "In Queue" => Color.FromArgb(254, 243, 199),
                "Cancelled" => Color.FromArgb(254, 226, 226),
                _ => Color.FromArgb(241, 245, 249)
            };
            Color stFg = status switch
            {
                "Completed" => Color.FromArgb(22, 101, 52),
                "In Progress" => Color.FromArgb(30, 64, 175),
                "In Queue" => Color.FromArgb(146, 64, 14),
                "Cancelled" => Color.FromArgb(153, 27, 27),
                _ => UITheme.TextMuted
            };
            var lblPayBadge = new Label
            {
                Text = $" {payStatus} ",
                Font = UITheme.BoldSmallFont,
                BackColor = payStatus == "Paid" ? Color.FromArgb(220, 252, 231) : Color.FromArgb(254, 226, 226),
                ForeColor = payStatus == "Paid" ? Color.FromArgb(22, 101, 52) : Color.FromArgb(153, 27, 27),
                AutoSize = true,
                Padding = new Padding(8, 4, 8, 4),
                UseMnemonic = false
            };
            var lblStatusBadge = new Label
            {
                Text = $" {status} ",
                Font = UITheme.BoldSmallFont,
                BackColor = stBg,
                ForeColor = stFg,
                AutoSize = true,
                Padding = new Padding(8, 4, 8, 4),
                UseMnemonic = false
            };
            int payBadgeW = lblPayBadge.PreferredSize.Width;
            int stBadgeW = lblStatusBadge.PreferredSize.Width;
            lblPayBadge.Location = new Point(cardW - payBadgeW - 14, 14);
            lblStatusBadge.Location = new Point(lblPayBadge.Left - stBadgeW - 8, 14);

            var lblHdrTitle = new Label
            {
                Text = $"Booking {code}",
                Font = UITheme.HeaderFont,
                ForeColor = UITheme.PrimaryBurgundy,
                Location = new Point(14, 10),
                AutoSize = true,
                MaximumSize = new Size(Math.Max(180, lblStatusBadge.Left - 24), 0),
                UseMnemonic = false
            };
            int hdrSubY = lblHdrTitle.Top + lblHdrTitle.PreferredSize.Height + 6;
            var lblHdrSched = new Label
            {
                Text = $"Scheduled: {schedText}",
                Font = UITheme.SmallFont,
                ForeColor = UITheme.TextMuted,
                Location = new Point(14, hdrSubY),
                AutoSize = true,
                MaximumSize = new Size(cardW - 28, 0),
                UseMnemonic = false
            };
            hdrCard.Controls.AddRange(new Control[] { lblHdrTitle, lblHdrSched, lblStatusBadge, lblPayBadge });
            hdrCard.Height = Math.Max(84, lblHdrSched.Top + lblHdrSched.PreferredSize.Height + 12);
            body.Controls.Add(hdrCard);
            y += hdrCard.Height + 12;

            // Helper to add stacked labels cleanly using PreferredSize.Height
            int AddCardLine(Panel card, int lineY, string text, Font font, Color color, int x = 14)
            {
                var lbl = new Label
                {
                    Text = text,
                    Font = font,
                    ForeColor = color,
                    Location = new Point(x, lineY),
                    AutoSize = true,
                    MaximumSize = new Size(cardW - x - 14, 0),
                    UseMnemonic = false
                };
                card.Controls.Add(lbl);
                return lineY + lbl.PreferredSize.Height + 6;
            }

            // Customer & Vehicle Card
            var custCard = new Panel
            {
                Location = new Point(18, y),
                Size = new Size(cardW, 100),
                BackColor = UITheme.CardBg
            };
            custCard.Paint += (s, e) => ControlPaint.DrawBorder(e.Graphics, custCard.ClientRectangle, UITheme.BorderColor, ButtonBorderStyle.Solid);
            int cy = 12;
            cy = AddCardLine(custCard, cy, "CUSTOMER & VEHICLE", UITheme.BoldSmallFont, UITheme.PrimaryBurgundy);
            cy = AddCardLine(custCard, cy, $"Name: {custName}", UITheme.BoldBodyFont, UITheme.TextDark);
            cy = AddCardLine(custCard, cy, $"Phone: {(string.IsNullOrWhiteSpace(custPhone) ? "—" : custPhone)}", UITheme.BodyFont, UITheme.TextDark);
            if (!string.IsNullOrWhiteSpace(custEmail))
            {
                cy = AddCardLine(custCard, cy, $"Email: {custEmail}", UITheme.BodyFont, UITheme.TextDark);
            }
            cy = AddCardLine(custCard, cy, $"Vehicle / Plate: {(string.IsNullOrWhiteSpace(vehicle) ? "Not specified" : vehicle)}", UITheme.BodyFont, UITheme.TextMuted);
            custCard.Height = cy + 6;
            body.Controls.Add(custCard);
            y += custCard.Height + 12;

            // Operations & Promo Card
            var opsCard = new Panel
            {
                Location = new Point(18, y),
                Size = new Size(cardW, 80),
                BackColor = UITheme.CardBg
            };
            opsCard.Paint += (s, e) => ControlPaint.DrawBorder(e.Graphics, opsCard.ClientRectangle, UITheme.BorderColor, ButtonBorderStyle.Solid);
            int oy = 12;
            oy = AddCardLine(opsCard, oy, "ASSIGNMENT & PAYMENT", UITheme.BoldSmallFont, UITheme.PrimaryBurgundy);
            oy = AddCardLine(opsCard, oy, $"Assigned Detailer: {detailer}", UITheme.BodyFont, UITheme.TextDark);
            oy = AddCardLine(opsCard, oy, $"Payment: {payStatus} via {payMethod}", UITheme.BodyFont, UITheme.TextDark);
            if (!string.IsNullOrWhiteSpace(promoCode))
            {
                string pTxt = discountAmt > 0
                    ? $"Promo Applied: {promoCode} (-₱{discountAmt:N2}) [{promoStatus}]"
                    : $"Promo Applied: {promoCode} [{promoStatus}]";
                oy = AddCardLine(opsCard, oy, pTxt, UITheme.BoldSmallFont, UITheme.SuccessGreen);
            }
            opsCard.Height = oy + 6;
            body.Controls.Add(opsCard);
            y += opsCard.Height + 12;

            // Services Breakdown Card
            var svcItems = new List<(string Name, decimal Price)>();
            if (booking.TryGetProperty("serviceDetails", out var sdArr) && sdArr.ValueKind == JsonValueKind.Array)
            {
                foreach (var sd in sdArr.EnumerateArray())
                {
                    string itemN = sd.TryGetProperty("serviceName", out var isn) ? isn.GetString() ?? "Service" : "Service";
                    decimal itemP = sd.TryGetProperty("unitPrice", out var iup) && iup.ValueKind == JsonValueKind.Number ? iup.GetDecimal() : 0m;
                    svcItems.Add((itemN, itemP));
                }
            }
            if (svcItems.Count == 0)
            {
                svcItems.Add((svcNames, totalAmt));
            }

            var svcCard = new Panel
            {
                Location = new Point(18, y),
                Size = new Size(cardW, 90),
                BackColor = UITheme.CardBg
            };
            svcCard.Paint += (s, e) => ControlPaint.DrawBorder(e.Graphics, svcCard.ClientRectangle, UITheme.BorderColor, ButtonBorderStyle.Solid);
            int sy = 12;
            sy = AddCardLine(svcCard, sy, $"SERVICES SELECTED ({svcItems.Count})", UITheme.BoldSmallFont, UITheme.PrimaryBurgundy);
            int priceColW = 132;
            int priceColX = cardW - priceColW - 16;
            int nameColW = Math.Max(180, priceColX - 24);
            foreach (var (sName, sPrice) in svcItems)
            {
                var lblName = new Label
                {
                    Text = $"• {sName}",
                    Font = UITheme.BodyFont,
                    ForeColor = UITheme.TextDark,
                    Location = new Point(16, sy),
                    AutoSize = true,
                    MaximumSize = new Size(nameColW, 0),
                    UseMnemonic = false
                };
                int rowH = Math.Max(22, lblName.PreferredSize.Height);
                var lblPrice = new Label
                {
                    Text = $"₱{sPrice:N2}",
                    Font = UITheme.BodyFont,
                    ForeColor = UITheme.TextDark,
                    Location = new Point(priceColX, sy),
                    Size = new Size(priceColW, rowH),
                    TextAlign = ContentAlignment.TopRight,
                    UseMnemonic = false
                };
                svcCard.Controls.AddRange(new Control[] { lblName, lblPrice });
                sy += rowH + 6;
            }
            sy += 2;
            var lblTotTitle = new Label
            {
                Text = "Total Payable",
                Font = UITheme.BoldBodyFont,
                ForeColor = UITheme.PrimaryBurgundy,
                Location = new Point(16, sy),
                AutoSize = true,
                UseMnemonic = false
            };
            int totH = Math.Max(24, lblTotTitle.PreferredSize.Height);
            var lblTotAmt = new Label
            {
                Text = $"₱{totalAmt:N2}",
                Font = UITheme.BoldBodyFont,
                ForeColor = UITheme.PrimaryBurgundy,
                Location = new Point(priceColX, sy),
                Size = new Size(priceColW, totH),
                TextAlign = ContentAlignment.TopRight,
                UseMnemonic = false
            };
            svcCard.Controls.AddRange(new Control[] { lblTotTitle, lblTotAmt });
            svcCard.Height = sy + totH + 12;
            body.Controls.Add(svcCard);
            y += svcCard.Height + 12;

            // Notes Card
            if (!string.IsNullOrWhiteSpace(notes))
            {
                var lblNotesHdr = new Label
                {
                    Text = "NOTES / REMARKS",
                    Font = UITheme.BoldSmallFont,
                    ForeColor = UITheme.PrimaryBurgundy,
                    Location = new Point(18, y),
                    AutoSize = true,
                    UseMnemonic = false
                };
                int notesTop = y + lblNotesHdr.PreferredSize.Height + 6;
                var notesBox = new TextBox
                {
                    Location = new Point(18, notesTop),
                    Size = new Size(cardW, 74),
                    Multiline = true,
                    ReadOnly = true,
                    ScrollBars = ScrollBars.Vertical,
                    Font = UITheme.SmallFont,
                    BackColor = Color.White,
                    Text = notes
                };
                body.Controls.Add(lblNotesHdr);
                body.Controls.Add(notesBox);
                y = notesBox.Bottom + 14;
            }

            if (customerId > 0 && onOpenCustomerProfile != null)
            {
                var btnProfile = UIComponents.CreateRoundedButton("👤 View Full Customer Profile", UITheme.GoldAccent, Color.White, 225, 38);
                btnProfile.Location = new Point(20, (footer.Height - btnProfile.Height) / 2);
                btnProfile.Click += (s, e) =>
                {
                    dlg.Close();
                    onOpenCustomerProfile(customerId);
                };
                footer.Controls.Add(btnProfile);
            }

            var btnClose = UIComponents.CreateRoundedButton("Close", UITheme.PrimaryBurgundy, Color.White, 120, 38);
            btnClose.Click += (s, e) => dlg.Close();
            footer.Controls.Add(btnClose);
            UIComponents.ApplyDynamicFilterLayout(footer, 20, 12);

            dlg.Height = Math.Max(bkSize.Height, Math.Min(bkSize.Height + 60, y + footer.Height + 52));
            dlg.Controls.Add(body);
            dlg.Controls.Add(footer);
            dlg.ShowDialog(owner);
        }

        public static async Task ShowBulkEmailCustomersDialogAsync(Form owner, ApiClient api, string? defaultSubject = null, string? defaultBody = null)
        {
            var workArea = Screen.FromControl(owner).WorkingArea;
            int dlgW = Math.Clamp((int)(workArea.Width * 0.72), Math.Min(860, workArea.Width - 60), Math.Min(1480, workArea.Width - 80));
            int dlgH = Math.Clamp((int)(workArea.Height * 0.78), Math.Min(640, workArea.Height - 60), Math.Min(1040, workArea.Height - 80));

            using var dlg = new Form
            {
                Text = "Send Multi-Recipient Customer Email",
                AutoScaleMode = AutoScaleMode.None,
                Size = new Size(dlgW, dlgH),
                MinimumSize = new Size(Math.Min(760, workArea.Width - 60), Math.Min(560, workArea.Height - 60)),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.Sizable,
                BackColor = UITheme.SurfaceBg,
                KeyPreview = true
            };
            dlg.KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape) dlg.Close(); };

            var header = UIComponents.CreatePageHeader(
                "Multi-Recipient Customer Email",
                "All customers are listed below. Only customers who provided an email address can be selected for email delivery.",
                "✉");

            var toolbar = new Panel { Dock = DockStyle.Top, Height = 56, BackColor = UITheme.CardBg, Padding = new Padding(16, 8, 16, 8) };
            toolbar.Controls.Add(new Panel { Dock = DockStyle.Bottom, Height = 1, BackColor = UITheme.SoftBorder });

            var lblTarget = new Label { Text = "Target Group:", AutoSize = true, Font = UITheme.BoldSmallFont, UseMnemonic = false };
            var cmbTarget = new ComboBox
            {
                Size = new Size(215, 28),
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = UITheme.BodyFont
            };
            cmbTarget.Items.AddRange(new object[]
            {
                "All Customers",
                "Inactive 15+ Days (Win-Back)",
                "Inactive 30+ Days (At-Risk)",
                "Loyal / VIP Customers (Promos)",
                "Returning Customers",
                "First-Time / New Customers"
            });
            cmbTarget.SelectedIndex = 0;

            var btnSelectAllEmail = UIComponents.CreateRoundedButton("Select All With Email", UITheme.PrimaryBurgundy, Color.White, 165, 32);
            var btnClearSel = UIComponents.CreateRoundedButton("Clear", UITheme.CardBg, UITheme.PrimaryBurgundy, 78, 32, outline: true);
            var lblSummary = new Label
            {
                Text = "Loading customers...",
                AutoSize = true,
                Font = UITheme.BoldSmallFont,
                ForeColor = UITheme.PrimaryBurgundy,
                UseMnemonic = false
            };
            toolbar.Controls.AddRange(new Control[] { lblTarget, cmbTarget, btnSelectAllEmail, btnClearSel, lblSummary });
            UIComponents.ApplyDynamicFilterLayout(toolbar, leftPad: 16, gap: 10);

            var grid = UIComponents.CreateModernGrid("No customers matched this target group.");
            grid.ReadOnly = false;
            grid.Columns.Add(new DataGridViewCheckBoxColumn { Name = "ColSelect", HeaderText = "Send", Width = 54, FillWeight = 42 });
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "ColId", HeaderText = "ID", Visible = false, ReadOnly = true });
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "ColCode", HeaderText = "Code", ReadOnly = true, FillWeight = 72 });
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "ColName", HeaderText = "Customer Name", ReadOnly = true, FillWeight = 120 });
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "ColStage", HeaderText = "Segment", ReadOnly = true, FillWeight = 105 });
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "ColInactive", HeaderText = "Days Inactive", ReadOnly = true, FillWeight = 82 });
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "ColEmail", HeaderText = "Email Address", ReadOnly = true, FillWeight = 155 });
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "ColEmailStatus", HeaderText = "Email Status", ReadOnly = true, FillWeight = 98 });

            var composePanel = new Panel { Dock = DockStyle.Bottom, Height = 200, BackColor = UITheme.CardBg, Padding = new Padding(16, 10, 16, 10) };
            composePanel.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 1, BackColor = UITheme.SoftBorder });

            var lblSubj = new Label { Text = "Subject:", AutoSize = true, Font = UITheme.BoldSmallFont, UseMnemonic = false };
            var txtSubj = new TextBox
            {
                Font = UITheme.BodyFont,
                Text = defaultSubject ?? "Special Carwash Offer from Mycarwash CRM"
            };
            var lblMsg = new Label { Text = "Message:", AutoSize = true, Font = UITheme.BoldSmallFont, UseMnemonic = false };
            var txtMsg = new TextBox
            {
                Multiline = true,
                ScrollBars = ScrollBars.Vertical,
                Font = UITheme.BodyFont,
                Text = defaultBody ?? "Hello! We have an exclusive carwash promo and loyalty reward waiting for you on your next visit."
            };

            var btnSend = UIComponents.CreateRoundedButton("✉ Send Email to Selected", UITheme.SuccessGreen, Color.White, 220, 38);
            var btnCancel = UIComponents.CreateRoundedButton("Close", UITheme.CardBg, UITheme.PrimaryBurgundy, 110, 38, outline: true);
            btnCancel.Click += (s, e) => dlg.Close();
            composePanel.Controls.AddRange(new Control[] { lblSubj, txtSubj, lblMsg, txtMsg, btnSend, btnCancel });

            bool layoutingCompose = false;
            void LayoutCompose()
            {
                if (layoutingCompose || composePanel.IsDisposed) return;
                layoutingCompose = true;
                try
                {
                    float scale = composePanel.DeviceDpi / 96f;
                    int padX = (int)Math.Ceiling(16 * scale);
                    int topY = (int)Math.Ceiling(12 * scale);
                    int gapY = (int)Math.Ceiling(10 * scale);
                    int gapX = (int)Math.Ceiling(12 * scale);

                    int labelW = Math.Max(lblSubj.PreferredWidth, lblMsg.PreferredWidth);
                    int inputX = padX + labelW + gapX;
                    int availW = Math.Max(260, composePanel.ClientSize.Width - inputX - padX);

                    txtSubj.Location = new Point(inputX, topY);
                    txtSubj.Width = availW;
                    lblSubj.Location = new Point(padX, topY + Math.Max(0, (txtSubj.Height - lblSubj.Height) / 2));

                    int msgY = txtSubj.Bottom + gapY;
                    int msgH = (int)Math.Ceiling(76 * scale);
                    txtMsg.Location = new Point(inputX, msgY);
                    txtMsg.Size = new Size(availW, msgH);
                    lblMsg.Location = new Point(padX, msgY + (int)Math.Ceiling(4 * scale));

                    int btnY = txtMsg.Bottom + gapY;
                    btnSend.Location = new Point(inputX, btnY);
                    btnCancel.Location = new Point(btnSend.Right + gapX, btnY);

                    int neededH = Math.Max(btnSend.Bottom, btnCancel.Bottom) + (int)Math.Ceiling(14 * scale);
                    if (composePanel.Height != neededH) composePanel.Height = neededH;
                }
                finally
                {
                    layoutingCompose = false;
                }
            }
            composePanel.HandleCreated += (_, _) => LayoutCompose();
            composePanel.Resize += (_, _) => LayoutCompose();
            composePanel.DpiChangedAfterParent += (_, _) => LayoutCompose();
            btnSend.SizeChanged += (_, _) => LayoutCompose();
            LayoutCompose();

            var gridHost = new Panel { Dock = DockStyle.Fill, Padding = new Padding(12, 8, 12, 8), BackColor = UITheme.SurfaceBg };
            gridHost.Controls.Add(grid);

            var tabs = new TabControl
            {
                Dock = DockStyle.Fill,
                Font = UITheme.BoldSmallFont
            };
            var tabCompose = new TabPage("✉ Compose & Select Recipients") { BackColor = UITheme.SurfaceBg };
            tabCompose.Controls.Add(gridHost);
            tabCompose.Controls.Add(toolbar);
            tabCompose.Controls.Add(composePanel);

            var tabHistory = new TabPage("📋 Sent Email History") { BackColor = UITheme.SurfaceBg, Padding = new Padding(12) };
            var histBar = new Panel { Dock = DockStyle.Top, Height = 52, BackColor = UITheme.CardBg, Padding = new Padding(10, 6, 10, 6) };
            var lblHistInfo = new Label
            {
                Text = "Recent customer outreach emails dispatched from this tenant",
                AutoSize = true,
                Font = UITheme.BoldSmallFont,
                ForeColor = UITheme.TextMuted,
                UseMnemonic = false
            };
            var btnRefreshHist = UIComponents.CreateRoundedButton("↻ Refresh History", UITheme.PrimaryBurgundy, Color.White, 155, 32);
            histBar.Controls.AddRange(new Control[] { lblHistInfo, btnRefreshHist });
            histBar.Controls.Add(new Panel { Dock = DockStyle.Bottom, Height = 1, BackColor = UITheme.SoftBorder });
            UIComponents.ApplyDynamicFilterLayout(histBar, leftPad: 12, gap: 12);

            var histGrid = UIComponents.CreateModernGrid("No customer outreach emails have been sent yet.");
            histGrid.Columns.Add("SentAt", "Sent At");
            histGrid.Columns.Add("Recipient", "Recipient Email");
            histGrid.Columns.Add("Subject", "Subject");
            histGrid.Columns.Add("Status", "Status");
            histGrid.Columns.Add("TriggeredBy", "Sent By");
            histGrid.Columns.Add("Details", "Delivery Note");
            histGrid.Columns["SentAt"]!.FillWeight = 95;
            histGrid.Columns["Recipient"]!.FillWeight = 135;
            histGrid.Columns["Subject"]!.FillWeight = 155;
            histGrid.Columns["Status"]!.FillWeight = 70;
            histGrid.Columns["TriggeredBy"]!.FillWeight = 110;
            histGrid.Columns["Details"]!.FillWeight = 135;

            var histGridHost = new Panel { Dock = DockStyle.Fill, Padding = new Padding(0, 8, 0, 0), BackColor = UITheme.SurfaceBg };
            histGridHost.Controls.Add(histGrid);
            tabHistory.Controls.Add(histGridHost);
            tabHistory.Controls.Add(histBar);

            tabs.TabPages.Add(tabCompose);
            tabs.TabPages.Add(tabHistory);

            async Task LoadHistoryAsync()
            {
                var hist = await api.GetTenantBulkEmailHistoryAsync();
                if (histGrid.IsDisposed) return;
                histGrid.Rows.Clear();
                int count = 0;
                if (hist.HasValue && hist.Value.ValueKind == JsonValueKind.Array)
                {
                    foreach (var item in hist.Value.EnumerateArray())
                    {
                        count++;
                        string sentStr = item.TryGetProperty("sentAt", out var sa) && sa.TryGetDateTime(out var dt)
                            ? dt.ToLocalTime().ToString("MMM dd, yyyy hh:mm tt")
                            : "-";
                        string recip = item.TryGetProperty("recipientEmail", out var re) ? re.GetString() ?? "" : "";
                        string subj = item.TryGetProperty("subject", out var sj) ? sj.GetString() ?? "" : "";
                        string st = item.TryGetProperty("status", out var stp) ? stp.GetString() ?? "" : "";
                        string by = item.TryGetProperty("triggeredBy", out var tb) ? tb.GetString() ?? "" : "";
                        string det = item.TryGetProperty("details", out var dtProp) ? dtProp.GetString() ?? "" : "";
                        histGrid.Rows.Add(sentStr, recip, subj, st, by, det);
                    }
                }
                lblHistInfo.Text = $"Showing {count} recent customer outreach email log(s)";
            }

            btnRefreshHist.Click += async (s, e) => await LoadHistoryAsync();
            tabs.SelectedIndexChanged += async (s, e) =>
            {
                if (tabs.SelectedTab == tabHistory) await LoadHistoryAsync();
            };

            // Load enrichment from BI Retentions (if Platinum/Gold) + full customer list
            var retById = new Dictionary<int, (string Segment, int DaysInactive)>();
            if (api.IsPlatinumPlan)
            {
                var retDoc = await api.GetBiRetentionsAsync();
                if (retDoc.HasValue && retDoc.Value.TryGetProperty("customers", out var rcArr) && rcArr.ValueKind == JsonValueKind.Array)
                {
                    foreach (var rc in rcArr.EnumerateArray())
                    {
                        int rcid = rc.TryGetProperty("customerId", out var rid) ? rid.GetInt32() : 0;
                        string rseg = rc.TryGetProperty("segment", out var rs) ? rs.GetString() ?? "" : "";
                        int rdays = rc.TryGetProperty("daysSinceLastVisit", out var rd) && rd.ValueKind == JsonValueKind.Number ? rd.GetInt32() : 0;
                        if (rcid > 0) retById[rcid] = (rseg, rdays);
                    }
                }
            }

            var allRecords = new List<(int Id, string Code, string Name, string Stage, int DaysInactive, string Email, bool HasEmail)>();
            var data = await api.GetTenantCustomersAsync();
            if (data.HasValue && data.Value.ValueKind == JsonValueKind.Array)
            {
                foreach (var c in data.Value.EnumerateArray())
                {
                    int id = c.TryGetProperty("customerId", out var cid) ? cid.GetInt32() : 0;
                    string code = c.TryGetProperty("customerCode", out var cc) ? cc.GetString() ?? "" : "";
                    string name = c.TryGetProperty("customerName", out var cn) ? cn.GetString() ?? "" : "";
                    string email = c.TryGetProperty("emailAddress", out var ce) ? ce.GetString()?.Trim() ?? "" : "";
                    string fallbackStage = c.TryGetProperty("lifecycleStage", out var ls) ? ls.GetString() ?? "Customer" : "Customer";
                    bool hasEmail = !string.IsNullOrWhiteSpace(email) && email.Contains("@");

                    string stage = retById.TryGetValue(id, out var info) && !string.IsNullOrWhiteSpace(info.Segment) ? info.Segment : fallbackStage;
                    int daysInactive = retById.TryGetValue(id, out var info2) ? info2.DaysInactive : 0;
                    allRecords.Add((id, code, name, stage, daysInactive, email, hasEmail));
                }
            }

            void PopulateFiltered(bool applyTemplate)
            {
                string filter = cmbTarget.SelectedItem?.ToString() ?? "All Customers";
                IEnumerable<(int Id, string Code, string Name, string Stage, int DaysInactive, string Email, bool HasEmail)> filtered = filter switch
                {
                    "Inactive 15+ Days (Win-Back)" => allRecords.Where(x => x.DaysInactive >= 15 || x.Stage.Contains("Inactive", StringComparison.OrdinalIgnoreCase) || x.Stage.Contains("Win-Back", StringComparison.OrdinalIgnoreCase)),
                    "Inactive 30+ Days (At-Risk)" => allRecords.Where(x => x.DaysInactive >= 30 || x.Stage.Contains("Inactive", StringComparison.OrdinalIgnoreCase) || x.Stage.Contains("Win-Back", StringComparison.OrdinalIgnoreCase)),
                    "Loyal / VIP Customers (Promos)" => allRecords.Where(x => x.Stage.Contains("Loyal", StringComparison.OrdinalIgnoreCase)),
                    "Returning Customers" => allRecords.Where(x => x.Stage.Contains("Returning", StringComparison.OrdinalIgnoreCase)),
                    "First-Time / New Customers" => allRecords.Where(x => x.Stage.Contains("First-Time", StringComparison.OrdinalIgnoreCase) || x.Stage.Contains("New", StringComparison.OrdinalIgnoreCase)),
                    _ => allRecords
                };

                if (applyTemplate)
                {
                    if (filter.Contains("15+"))
                    {
                        txtSubj.Text = "We Miss Your Car! Come Back for a Fresh Wash";
                        txtMsg.Text = "Hello! It has been over 15 days since your last carwash. Visit us this week to earn 2 to 5 loyalty points and enjoy our latest wash promos!";
                    }
                    else if (filter.Contains("30+"))
                    {
                        txtSubj.Text = "Special Win-Back Offer Waiting for You!";
                        txtMsg.Text = "Hello! It has been over 30 days since your last visit. Come back this week and redeem your loyalty points (20 pts = PHP 50 OFF) or grab an active promo!";
                    }
                    else if (filter.Contains("Loyal"))
                    {
                        txtSubj.Text = "VIP Exclusive Promo for Our Loyal Customers";
                        txtMsg.Text = "Thank you for being one of our Loyal VIP customers! Enjoy priority bay service, exclusive promos, and up to +5 loyalty points on premium detailing packages.";
                    }
                    else if (filter.Contains("Returning"))
                    {
                        txtSubj.Text = "Upgrade Your Next Wash & Earn More Loyalty Points";
                        txtMsg.Text = "Thank you for coming back to us! Try our Hydro-Wax or Interior Detailing packages on your next visit to earn 3 to 5 loyalty points per wash.";
                    }
                    else if (filter.Contains("First-Time"))
                    {
                        txtSubj.Text = "Welcome to Mycarwash! Your Next Wash Awaits";
                        txtMsg.Text = "Thanks for choosing us! Book your next wash soon and start stacking 2 to 5 loyalty points toward PHP 50 OFF rewards.";
                    }
                }

                grid.Rows.Clear();
                int withEmailCount = 0;
                int noEmailCount = 0;
                foreach (var rec in filtered)
                {
                    if (rec.HasEmail) withEmailCount++; else noEmailCount++;
                    int rIdx = grid.Rows.Add(
                        rec.HasEmail,
                        rec.Id,
                        rec.Code,
                        rec.Name,
                        rec.Stage,
                        rec.DaysInactive > 0 ? $"{rec.DaysInactive} days" : "Recent",
                        rec.HasEmail ? rec.Email : "No Email Provided",
                        rec.HasEmail ? "Ready to Email" : "No Email Provided");

                    if (!rec.HasEmail)
                    {
                        grid.Rows[rIdx].Cells["ColSelect"].ReadOnly = true;
                        grid.Rows[rIdx].DefaultCellStyle.ForeColor = UITheme.TextMuted;
                    }
                }
                lblSummary.Text = $"Shown: {withEmailCount + noEmailCount}  |  With Email: {withEmailCount}  |  No Email: {noEmailCount}";
            }

            cmbTarget.SelectedIndexChanged += (s, e) => PopulateFiltered(applyTemplate: true);
            PopulateFiltered(applyTemplate: false);

            btnSelectAllEmail.Click += (s, e) =>
            {
                foreach (DataGridViewRow row in grid.Rows)
                {
                    if (!row.Cells["ColSelect"].ReadOnly) row.Cells["ColSelect"].Value = true;
                }
            };
            btnClearSel.Click += (s, e) =>
            {
                foreach (DataGridViewRow row in grid.Rows)
                {
                    row.Cells["ColSelect"].Value = false;
                }
            };
            btnSend.Click += async (s, e) =>
            {
                var selectedIds = new List<int>();
                foreach (DataGridViewRow row in grid.Rows)
                {
                    if (!row.Cells["ColSelect"].ReadOnly && row.Cells["ColSelect"].Value is bool b && b)
                    {
                        if (int.TryParse(row.Cells["ColId"].Value?.ToString(), out int cid)) selectedIds.Add(cid);
                    }
                }
                if (selectedIds.Count == 0)
                {
                    MessageBox.Show(dlg, "Please select at least one customer who has an email address.", "No Recipients Selected", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                if (string.IsNullOrWhiteSpace(txtSubj.Text) || string.IsNullOrWhiteSpace(txtMsg.Text))
                {
                    MessageBox.Show(dlg, "Please enter both a subject and message.", "Missing Fields", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                btnSend.Enabled = false;
                btnSend.Text = "Sending...";
                var (ok, msg) = await api.SendTenantBulkEmailAsync(selectedIds, txtSubj.Text.Trim(), txtMsg.Text.Trim());
                btnSend.Enabled = true;
                btnSend.Text = "✉ Send Email to Selected";
                MessageBox.Show(dlg, msg, ok ? "Bulk Email Dispatched" : "Email Error", MessageBoxButtons.OK, ok ? MessageBoxIcon.Information : MessageBoxIcon.Error);
                if (ok)
                {
                    await LoadHistoryAsync();
                    tabs.SelectedTab = tabHistory;
                }
            };

            dlg.Controls.Add(tabs);
            dlg.Controls.Add(header);
            dlg.ShowDialog(owner);
        }

        public static async Task ShowMultiBranchManagementViewAsync(Form owner, Panel contentPanel, ApiClient api)
        {
            contentPanel.Controls.Clear();

            bool isGoldAdmin = string.Equals(api.CurrentUserRole, "TenantAdmin", StringComparison.OrdinalIgnoreCase)
                || string.Equals(api.CurrentUserRole, "Admin", StringComparison.OrdinalIgnoreCase);

            Button? btnAddBranch = isGoldAdmin
                ? UIComponents.CreateRoundedButton("+ Add Branch", UITheme.GoldAccent, Color.Black, 140, 36)
                : null;
            var btnExport = UIComponents.CreateRoundedButton("⬇ Export PDF", UITheme.SuccessGreen, Color.White, 130, 36);
            var btnRefresh = UIComponents.CreateRoundedButton("↻ Refresh", UITheme.PrimaryBurgundy, Color.White, 115, 36);
            var actionsFlow = new FlowLayoutPanel
            {
                AutoSize = true,
                WrapContents = false,
                BackColor = Color.Transparent,
                Margin = new Padding(0),
                Padding = new Padding(0)
            };
            if (btnAddBranch != null)
            {
                btnAddBranch.Margin = new Padding(0, 0, 8, 0);
                actionsFlow.Controls.Add(btnAddBranch);
            }
            btnExport.Margin = new Padding(0, 0, 8, 0);
            actionsFlow.Controls.AddRange(new Control[] { btnExport, btnRefresh });

            var topPanel = UIComponents.CreatePageHeader(
                "Multi-Branch Management",
                "Gold Multi-Branch Exclusive: add and manage carwash branches, locations, branch managers, and branch staff teams",
                "🏢",
                actionsFlow,
                "★ GOLD EXCLUSIVE",
                isGoldBadge: true);
            contentPanel.Controls.Add(topPanel);

            var kpiHost = new Panel
            {
                Dock = DockStyle.Top,
                Height = 148,
                Padding = new Padding(20, 10, 20, 4),
                BackColor = UITheme.SurfaceBg
            };
            var kpiGrid = UIComponents.CreateKpiGrid(3, 132);
            kpiHost.Controls.Add(kpiGrid);
            contentPanel.Controls.Add(kpiHost);

            var pnlBody = new Panel { Dock = DockStyle.Fill, BackColor = UITheme.SurfaceBg, Padding = new Padding(20, 8, 20, 20) };
            var grid = UIComponents.CreateModernGrid("No branches configured yet.");
            grid.Columns.Add("RawBranchId", "RawBranchId");
            grid.Columns["RawBranchId"]!.Visible = false;
            grid.Columns.Add("BranchId", "Branch #");
            grid.Columns.Add("BranchName", "Branch Name");
            grid.Columns.Add("BranchAddress", "Location / Address");
            grid.Columns.Add("Status", "Operational Status");
            grid.Columns.Add("CreatedAt", "Date Opened");
            grid.Columns["BranchName"]!.FillWeight = 140;
            grid.Columns["BranchAddress"]!.FillWeight = 200;
            if (isGoldAdmin)
            {
                grid.Columns.Add(UIComponents.CreateRowMenuColumn("ColBranchActions", "Actions"));
            }

            pnlBody.Controls.Add(UIComponents.CreateSectionCard(
                "Active Carwash Branches (Gold Multi-Branch Directory)",
                "Exclusive multi-branch directory available only on the Gold Multi-Branch Plan",
                grid,
                UITheme.GoldAccent));
            contentPanel.Controls.Add(pnlBody);
            ArrangePanels(contentPanel, topPanel, kpiHost, pnlBody);

            async Task LoadAsync()
            {
                var branchesEl = await api.GetTenantBranchesAsync();
                var empsEl = await api.GetTenantEmployeesAsync(includeInactive: false);
                if (grid.IsDisposed) return;

                grid.Rows.Clear();
                int branchCount = 0;
                if (branchesEl.HasValue && branchesEl.Value.ValueKind == JsonValueKind.Array)
                {
                    foreach (var b in branchesEl.Value.EnumerateArray())
                    {
                        branchCount++;
                        int id = b.TryGetProperty("branchId", out var bid) ? bid.GetInt32() : branchCount;
                        string name = b.TryGetProperty("branchName", out var bn) ? bn.GetString() ?? "" : "";
                        string addr = b.TryGetProperty("branchAddress", out var ba) ? ba.GetString() ?? "" : "";
                        bool active = !b.TryGetProperty("isActive", out var ia) || ia.GetBoolean();
                        string opened = b.TryGetProperty("createdAt", out var ca) && ca.TryGetDateTime(out var dt)
                            ? dt.ToLocalTime().ToString("MMM dd, yyyy")
                            : "-";
                        grid.Rows.Add(id, $"BR-{id:D3}", name, addr, active ? "Active" : "Archived", opened);
                    }
                }

                int staffCount = 0;
                if (empsEl.HasValue && empsEl.Value.ValueKind == JsonValueKind.Array)
                {
                    staffCount = empsEl.Value.GetArrayLength();
                }

                kpiGrid.Controls.Clear();
                kpiGrid.Controls.Add(UIComponents.CreateKpiCard("Active Branches", branchCount.ToString(), "Gold multi-branch network", UITheme.GoldAccent, "🏢"), 0, 0);
                kpiGrid.Controls.Add(UIComponents.CreateKpiCard("Branch Team Members", staffCount.ToString(), "Managers & staff across sites", UITheme.PrimaryBurgundy, "👥"), 1, 0);
                kpiGrid.Controls.Add(UIComponents.CreateKpiCard("Subscription Tier", "GOLD PLAN", "Basic + Platinum + Multi-Branch", UITheme.SuccessGreen, "★"), 2, 0);
            }

            if (btnAddBranch != null)
            {
                btnAddBranch.Click += (s, e) =>
                {
                    var workArea = Screen.FromControl(owner).WorkingArea;
                    int dlgW = Math.Clamp((int)(workArea.Width * 0.66), Math.Min(860, workArea.Width - 60), Math.Min(1180, workArea.Width - 80));
                    int dlgH = Math.Clamp((int)(workArea.Height * 0.78), Math.Min(680, workArea.Height - 60), Math.Min(940, workArea.Height - 80));

                    using var dlg = new Form
                    {
                        Text = "Add New Carwash Branch & Team",
                        AutoScaleMode = AutoScaleMode.None,
                        Size = new Size(dlgW, dlgH),
                        MinimumSize = new Size(Math.Min(780, workArea.Width - 60), Math.Min(600, workArea.Height - 60)),
                        StartPosition = FormStartPosition.CenterParent,
                        FormBorderStyle = FormBorderStyle.Sizable,
                        BackColor = UITheme.SurfaceBg
                    };

                    var pnlScroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true, Padding = new Padding(22, 16, 22, 16), BackColor = UITheme.CardBg };

                    var lblSec1 = new Label { Text = "1. Branch Details", AutoSize = true, Font = UITheme.SubHeaderFont, ForeColor = UITheme.PrimaryBurgundy, UseMnemonic = false };
                    var lblBName = new Label { Text = "Branch Name *", AutoSize = true, Font = UITheme.BoldSmallFont, UseMnemonic = false };
                    var lblBAddr = new Label { Text = "Location / Address *", AutoSize = true, Font = UITheme.BoldSmallFont, UseMnemonic = false };
                    var txtBName = new TextBox { Font = UITheme.BodyFont, PlaceholderText = "e.g. Toril South Branch" };
                    var txtBAddr = new TextBox { Font = UITheme.BodyFont, PlaceholderText = "e.g. McArthur Hwy, Toril, Davao City" };

                    var lblSec2 = new Label { Text = "2. Branch Manager (Optional)", AutoSize = true, Font = UITheme.SubHeaderFont, ForeColor = UITheme.PrimaryBurgundy, UseMnemonic = false };
                    var lblMName = new Label { Text = "Manager Full Name", AutoSize = true, Font = UITheme.BoldSmallFont, UseMnemonic = false };
                    var lblMPhone = new Label { Text = "Manager Contact #", AutoSize = true, Font = UITheme.BoldSmallFont, UseMnemonic = false };
                    var txtMName = new TextBox { Font = UITheme.BodyFont, PlaceholderText = "e.g. Carlo Mendoza" };
                    var txtMPhone = new TextBox { Font = UITheme.BodyFont, PlaceholderText = "e.g. 0917-555-0192" };
                    var lblMEmail = new Label { Text = "Manager Login Email (optional)", AutoSize = true, Font = UITheme.BoldSmallFont, UseMnemonic = false };
                    var lblMPwd = new Label { Text = "Manager Password (optional)", AutoSize = true, Font = UITheme.BoldSmallFont, UseMnemonic = false };
                    var txtMEmail = new TextBox { Font = UITheme.BodyFont, PlaceholderText = "e.g. manager.toril@tenant3carwash.com" };
                    var txtMPwd = new TextBox { Font = UITheme.BodyFont, UseSystemPasswordChar = true, PlaceholderText = "Min 8 chars (e.g. Tenant3Mgr1!)" };

                    var lblSec3 = new Label { Text = "3. Branch Staff (Add as many staff as needed)", AutoSize = true, Font = UITheme.SubHeaderFont, ForeColor = UITheme.PrimaryBurgundy, UseMnemonic = false };
                    var lblSName = new Label { Text = "Staff Name", AutoSize = true, Font = UITheme.BoldSmallFont, UseMnemonic = false };
                    var lblSPos = new Label { Text = "Position", AutoSize = true, Font = UITheme.BoldSmallFont, UseMnemonic = false };
                    var lblSPhone = new Label { Text = "Contact #", AutoSize = true, Font = UITheme.BoldSmallFont, UseMnemonic = false };
                    var txtSName = new TextBox { Font = UITheme.BodyFont, PlaceholderText = "Staff full name" };
                    var cmbSPos = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Font = UITheme.BodyFont };
                    cmbSPos.Items.AddRange(new object[] { "Carwash Specialist", "Senior Detailer", "Interior Detailing Specialist", "Detailer", "Washer" });
                    cmbSPos.SelectedIndex = 0;
                    var txtSPhone = new TextBox { Font = UITheme.BodyFont, PlaceholderText = "09xx-xxx-xxxx" };

                    var txtSEmail = new TextBox { Font = UITheme.BodyFont, PlaceholderText = "Staff login email (optional)" };
                    var txtSPwd = new TextBox { Font = UITheme.BodyFont, UseSystemPasswordChar = true, PlaceholderText = "Password (optional)" };
                    var btnAddStaffRow = UIComponents.CreateRoundedButton("+ Add Staff to List", UITheme.SuccessGreen, Color.White, 190, 32);

                    var staffGrid = UIComponents.CreateModernGrid("No staff added yet. Use '+ Add Staff to List' above to add as many staff as you want.");
                    staffGrid.Dock = DockStyle.None;
                    staffGrid.Columns.Add("Name", "Staff Name");
                    staffGrid.Columns.Add("Position", "Position");
                    staffGrid.Columns.Add("Phone", "Contact #");
                    staffGrid.Columns.Add("Email", "Login Email");
                    staffGrid.Columns.Add("Pwd", "Pwd");
                    staffGrid.Columns["Pwd"]!.Visible = false;
                    staffGrid.Columns.Add(new DataGridViewButtonColumn { Name = "ColRemoveStaff", HeaderText = "Remove", Text = "Remove", UseColumnTextForButtonValue = true, FillWeight = 62 });

                    btnAddStaffRow.Click += (se, ev) =>
                    {
                        if (string.IsNullOrWhiteSpace(txtSName.Text))
                        {
                            MessageBox.Show(dlg, "Please enter a staff name first.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                            return;
                        }
                        staffGrid.Rows.Add(
                            txtSName.Text.Trim(),
                            cmbSPos.SelectedItem?.ToString() ?? "Carwash Specialist",
                            txtSPhone.Text.Trim(),
                            txtSEmail.Text.Trim(),
                            txtSPwd.Text);
                        txtSName.Clear();
                        txtSPhone.Clear();
                        txtSEmail.Clear();
                        txtSPwd.Clear();
                        txtSName.Focus();
                    };

                    staffGrid.CellContentClick += (se, ev) =>
                    {
                        if (ev.RowIndex >= 0 && ev.ColumnIndex == staffGrid.Columns["ColRemoveStaff"]!.Index)
                        {
                            staffGrid.Rows.RemoveAt(ev.RowIndex);
                        }
                    };

                    var btnCreate = UIComponents.CreateRoundedButton("🏢 Create Branch & Team", UITheme.PrimaryBurgundy, Color.White, 225, 40);
                    var btnCancelDlg = UIComponents.CreateRoundedButton("Cancel", UITheme.CardBg, UITheme.PrimaryBurgundy, 110, 40, outline: true);
                    btnCancelDlg.Click += (se, ev) => dlg.Close();

                    bool layoutingBranch = false;
                    void LayoutBranchForm()
                    {
                        if (layoutingBranch || pnlScroll.IsDisposed) return;
                        layoutingBranch = true;
                        try
                        {
                            float scale = pnlScroll.DeviceDpi / 96f;
                            int padX = (int)Math.Ceiling(24 * scale);
                            int gapX = (int)Math.Ceiling(14 * scale);
                            int lblGap = (int)Math.Ceiling(4 * scale);
                            int rowGap = (int)Math.Ceiling(10 * scale);
                            int secGap = (int)Math.Ceiling(16 * scale);
                            int fullW = Math.Max(620, pnlScroll.ClientSize.Width - padX * 2 - 4);
                            int halfW = (fullW - gapX) / 2;
                            int col2X = padX + halfW + gapX;
                            int thirdW = (fullW - gapX * 2) / 3;
                            int c2X = padX + thirdW + gapX;
                            int c3X = padX + (thirdW + gapX) * 2;
                            int y = (int)Math.Ceiling(14 * scale);

                            // Section 1
                            lblSec1.Location = new Point(padX, y);
                            y = lblSec1.Bottom + rowGap;

                            lblBName.Location = new Point(padX, y);
                            lblBAddr.Location = new Point(col2X, y);
                            y = Math.Max(lblBName.Bottom, lblBAddr.Bottom) + lblGap;

                            txtBName.Location = new Point(padX, y);
                            txtBName.Width = halfW;
                            txtBAddr.Location = new Point(col2X, y);
                            txtBAddr.Width = halfW;
                            y = Math.Max(txtBName.Bottom, txtBAddr.Bottom) + secGap;

                            // Section 2
                            lblSec2.Location = new Point(padX, y);
                            y = lblSec2.Bottom + rowGap;

                            lblMName.Location = new Point(padX, y);
                            lblMPhone.Location = new Point(col2X, y);
                            y = Math.Max(lblMName.Bottom, lblMPhone.Bottom) + lblGap;

                            txtMName.Location = new Point(padX, y);
                            txtMName.Width = halfW;
                            txtMPhone.Location = new Point(col2X, y);
                            txtMPhone.Width = halfW;
                            y = Math.Max(txtMName.Bottom, txtMPhone.Bottom) + rowGap;

                            lblMEmail.Location = new Point(padX, y);
                            lblMPwd.Location = new Point(col2X, y);
                            y = Math.Max(lblMEmail.Bottom, lblMPwd.Bottom) + lblGap;

                            txtMEmail.Location = new Point(padX, y);
                            txtMEmail.Width = halfW;
                            txtMPwd.Location = new Point(col2X, y);
                            txtMPwd.Width = halfW;
                            y = Math.Max(txtMEmail.Bottom, txtMPwd.Bottom) + secGap;

                            // Section 3
                            lblSec3.Location = new Point(padX, y);
                            y = lblSec3.Bottom + rowGap;

                            lblSName.Location = new Point(padX, y);
                            lblSPos.Location = new Point(c2X, y);
                            lblSPhone.Location = new Point(c3X, y);
                            y = Math.Max(lblSName.Bottom, Math.Max(lblSPos.Bottom, lblSPhone.Bottom)) + lblGap;

                            txtSName.Location = new Point(padX, y);
                            txtSName.Width = thirdW;
                            cmbSPos.Location = new Point(c2X, y);
                            cmbSPos.Width = thirdW;
                            txtSPhone.Location = new Point(c3X, y);
                            txtSPhone.Width = fullW - (c3X - padX);
                            y = Math.Max(txtSName.Bottom, Math.Max(cmbSPos.Bottom, txtSPhone.Bottom)) + rowGap;

                            int addBtnW = Math.Max(btnAddStaffRow.Width, fullW - (c3X - padX));
                            if (c3X + addBtnW > padX + fullW)
                            {
                                // Give button exact needed width, split remaining space between email & password
                                int remW = Math.Max(220, fullW - addBtnW - gapX * 2);
                                int eW = remW / 2;
                                txtSEmail.Location = new Point(padX, y);
                                txtSEmail.Width = eW;
                                txtSPwd.Location = new Point(padX + eW + gapX, y);
                                txtSPwd.Width = remW - eW;
                                btnAddStaffRow.Location = new Point(padX + fullW - addBtnW, y - 2);
                            }
                            else
                            {
                                txtSEmail.Location = new Point(padX, y);
                                txtSEmail.Width = thirdW;
                                txtSPwd.Location = new Point(c2X, y);
                                txtSPwd.Width = thirdW;
                                btnAddStaffRow.Location = new Point(c3X, y - 2);
                                btnAddStaffRow.Width = fullW - (c3X - padX);
                            }
                            y = Math.Max(btnAddStaffRow.Bottom, Math.Max(txtSEmail.Bottom, txtSPwd.Bottom)) + rowGap;

                            int gridH = Math.Max((int)Math.Ceiling(165 * scale), pnlScroll.ClientSize.Height - y - btnCreate.Height - (int)Math.Ceiling(36 * scale));
                            staffGrid.Location = new Point(padX, y);
                            staffGrid.Size = new Size(fullW, gridH);
                            y = staffGrid.Bottom + (int)Math.Ceiling(14 * scale);

                            btnCreate.Location = new Point(padX, y);
                            btnCancelDlg.Location = new Point(btnCreate.Right + gapX, y);
                        }
                        finally
                        {
                            layoutingBranch = false;
                        }
                    }
                    pnlScroll.HandleCreated += (_, _) => LayoutBranchForm();
                    pnlScroll.Resize += (_, _) => LayoutBranchForm();
                    pnlScroll.DpiChangedAfterParent += (_, _) => LayoutBranchForm();
                    btnAddStaffRow.SizeChanged += (_, _) => LayoutBranchForm();
                    btnCreate.SizeChanged += (_, _) => LayoutBranchForm();

                    btnCreate.Click += async (se, ev) =>
                    {
                        if (string.IsNullOrWhiteSpace(txtBName.Text))
                        {
                            MessageBox.Show(dlg, "Branch name is required.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                            return;
                        }

                        var staffPayload = new List<object>();
                        foreach (DataGridViewRow sr in staffGrid.Rows)
                        {
                            if (sr.IsNewRow) continue;
                            staffPayload.Add(new
                            {
                                staffName = sr.Cells["Name"].Value?.ToString() ?? "",
                                position = sr.Cells["Position"].Value?.ToString() ?? "Carwash Specialist",
                                contactNumber = sr.Cells["Phone"].Value?.ToString() ?? "",
                                email = sr.Cells["Email"].Value?.ToString() ?? "",
                                password = sr.Cells["Pwd"].Value?.ToString() ?? ""
                            });
                        }

                        // Also include any staff currently typed in the input box if user forgot to click "+ Add Staff to List"
                        if (!string.IsNullOrWhiteSpace(txtSName.Text))
                        {
                            staffPayload.Add(new
                            {
                                staffName = txtSName.Text.Trim(),
                                position = cmbSPos.SelectedItem?.ToString() ?? "Carwash Specialist",
                                contactNumber = txtSPhone.Text.Trim(),
                                email = txtSEmail.Text.Trim(),
                                password = txtSPwd.Text
                            });
                        }

                        btnCreate.Enabled = false;
                        btnCreate.Text = "Creating...";
                        var (ok, msg) = await api.CreateTenantBranchAsync(
                            txtBName.Text.Trim(),
                            txtBAddr.Text.Trim(),
                            string.IsNullOrWhiteSpace(txtMName.Text) ? null : txtMName.Text.Trim(),
                            string.IsNullOrWhiteSpace(txtMPhone.Text) ? null : txtMPhone.Text.Trim(),
                            string.IsNullOrWhiteSpace(txtMEmail.Text) ? null : txtMEmail.Text.Trim(),
                            string.IsNullOrWhiteSpace(txtMPwd.Text) ? null : txtMPwd.Text,
                            staffPayload);
                        btnCreate.Enabled = true;
                        btnCreate.Text = "🏢 Create Branch & Team";

                        MessageBox.Show(dlg, msg, ok ? "Branch Created" : "Error", MessageBoxButtons.OK, ok ? MessageBoxIcon.Information : MessageBoxIcon.Error);
                        if (ok)
                        {
                            dlg.Close();
                            await LoadAsync();
                        }
                    };

                    pnlScroll.Controls.AddRange(new Control[]
                    {
                        lblSec1, lblBName, lblBAddr, txtBName, txtBAddr,
                        lblSec2, lblMName, lblMPhone, txtMName, txtMPhone, lblMEmail, lblMPwd, txtMEmail, txtMPwd,
                        lblSec3, lblSName, lblSPos, lblSPhone, txtSName, cmbSPos, txtSPhone, txtSEmail, txtSPwd, btnAddStaffRow,
                        staffGrid, btnCreate, btnCancelDlg
                    });
                    dlg.Controls.Add(pnlScroll);
                    dlg.ShowDialog(owner);
                };
            }

            if (isGoldAdmin)
            {
                grid.CellContentClick += (s, e) =>
                {
                    if (e.RowIndex < 0 || !grid.Columns.Contains("ColBranchActions") || e.ColumnIndex != grid.Columns["ColBranchActions"]!.Index) return;
                    var row = grid.Rows[e.RowIndex];
                    int bId = Convert.ToInt32(row.Cells["RawBranchId"].Value);
                    string curName = row.Cells["BranchName"].Value?.ToString() ?? "";
                    string curAddr = row.Cells["BranchAddress"].Value?.ToString() ?? "";

                    UIComponents.ShowRowActionMenu(
                        grid,
                        e.RowIndex,
                        e.ColumnIndex,
                        ("✏ Edit Branch Details", () =>
                        {
                            using var dlg = new Form
                            {
                                Text = $"Edit Branch (BR-{bId:D3})",
                                Size = new Size(460, 290),
                                StartPosition = FormStartPosition.CenterParent,
                                FormBorderStyle = FormBorderStyle.FixedDialog,
                                MaximizeBox = false,
                                MinimizeBox = false,
                                BackColor = UITheme.CardBg
                            };
                            var lblN = new Label { Text = "Branch Name *", Location = new Point(24, 20), AutoSize = true, Font = UITheme.BoldSmallFont };
                            var txtN = new TextBox { Location = new Point(24, 42), Size = new Size(396, 28), Font = UITheme.BodyFont, Text = curName };
                            var lblA = new Label { Text = "Branch Location / Address", Location = new Point(24, 84), AutoSize = true, Font = UITheme.BoldSmallFont };
                            var txtA = new TextBox { Location = new Point(24, 106), Size = new Size(396, 62), Multiline = true, Font = UITheme.BodyFont, Text = curAddr };
                            var btnSave = UIComponents.CreateRoundedButton("Save Branch Changes", UITheme.PrimaryBurgundy, Color.White, 190, 38);
                            btnSave.Location = new Point(24, 186);
                            btnSave.Click += async (sender, ev) =>
                            {
                                if (string.IsNullOrWhiteSpace(txtN.Text))
                                {
                                    MessageBox.Show(dlg, "Branch name is required.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                                    return;
                                }
                                btnSave.Enabled = false;
                                var (ok, msg) = await api.UpdateTenantBranchAsync(bId, txtN.Text.Trim(), txtA.Text.Trim());
                                btnSave.Enabled = true;
                                if (ok)
                                {
                                    dlg.Close();
                                    await LoadAsync();
                                }
                                else
                                {
                                    MessageBox.Show(dlg, msg, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                                }
                            };
                            dlg.Controls.AddRange(new Control[] { lblN, txtN, lblA, txtA, btnSave });
                            UIComponents.ShowScaledDialog(dlg, owner);
                        }, UITheme.PrimaryBurgundy));
                };
            }

            btnRefresh.Click += async (s, e) => await LoadAsync();
            btnExport.Click += (s, e) => PdfExportHelper.ExportGridToPdf(owner, grid, "Multi-Branch Directory Report", "Tenant3_Branches");
            await LoadAsync();
        }

        public static bool MatchesBookingDateFilter(DateTime? bookingDate, string preset, DateTime calendarDate)
        {
            if (string.IsNullOrWhiteSpace(preset) || preset == "All Dates")
                return true;
            if (!bookingDate.HasValue)
                return false;

            DateTime localDate = bookingDate.Value.ToLocalTime().Date;
            DateTime today = DateTime.Today;
            return preset switch
            {
                "Today" => localDate == today,
                "Tomorrow" => localDate == today.AddDays(1),
                "Yesterday" => localDate == today.AddDays(-1),
                "Past 7 Days" => localDate >= today.AddDays(-6) && localDate <= today,
                "This Month" => localDate.Year == today.Year && localDate.Month == today.Month,
                "Calendar Date" => localDate == calendarDate.Date,
                _ => true
            };
        }
    }
}
