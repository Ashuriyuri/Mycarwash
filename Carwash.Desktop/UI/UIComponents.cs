using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Reflection;
using System.Windows.Forms;
using Carwash.Desktop.Services;

namespace Carwash.Desktop.UI
{
    /// <summary>
    /// Shared modern WinForms GDI+ UI primitives for Carwash CRM Desktop.
    /// Ensures cohesive rounded surfaces, pill badges, equal-width KPI rows, and crisp empty states.
    /// </summary>
    public static class UIComponents
    {
        private static readonly HashSet<string> PillColumns = new(StringComparer.OrdinalIgnoreCase)
        {
            "Status", "BookingStatus", "FollowUpStatus", "AccountStatus", "SubStatus", "PaymentStatus", "Segment",
            "Stage", "Result", "Direction", "Channel", "Type", "Priority"
        };

        public static GraphicsPath GetRoundedRect(Rectangle rect, int radius)
        {
            var path = new GraphicsPath();
            int r = Math.Max(1, Math.Min(radius, Math.Min(rect.Width, rect.Height) / 2));
            int d = r * 2;
            path.AddArc(rect.X, rect.Y, d, d, 180, 90);
            path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
            path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        public static void EnableDoubleBuffering(Control ctrl)
        {
            try
            {
                typeof(Control).GetProperty("DoubleBuffered", BindingFlags.Instance | BindingFlags.NonPublic)
                    ?.SetValue(ctrl, true, null);
            }
            catch { }
        }

        private static Color ResolveOpaqueParentBg(Control? c)
        {
            while (c != null)
            {
                if (c.BackColor != Color.Transparent && c.BackColor.A == 255)
                    return c.BackColor;
                c = c.Parent;
            }
            return UITheme.CardBg;
        }

        private static float GetDpiScale(Control? ctrl)
        {
            if (ctrl != null && ctrl.IsHandleCreated && ctrl.DeviceDpi > 0)
                return Math.Max(1f, ctrl.DeviceDpi / 96f);
            return 1f;
        }

        public static void ConfigureResponsiveWindow(Form form)
        {
            var wa = Screen.FromControl(form).WorkingArea;
            int minW = Math.Min(1024, Math.Max(800, wa.Width - 40));
            int minH = Math.Min(660, Math.Max(560, wa.Height - 40));
            form.MinimumSize = new Size(minW, minH);
            form.Size = new Size(
                Math.Clamp((int)(wa.Width * 0.92), minW, wa.Width),
                Math.Clamp((int)(wa.Height * 0.92), minH, wa.Height));
            form.WindowState = FormWindowState.Maximized;
            form.StartPosition = FormStartPosition.CenterScreen;
            form.DpiChanged += (_, _) =>
            {
                if (!form.IsDisposed) form.PerformLayout();
            };
        }

        public static string FormatDisplayDateTime(string? raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return "-";
            if (DateTime.TryParse(raw, out var dt))
            {
                var local = dt.Kind == DateTimeKind.Utc ? dt.ToLocalTime() : dt;
                return local.ToString("MMM dd, yyyy hh:mm tt");
            }
            return raw;
        }

        public static Size GetProportionalDialogSize(Control? owner, double widthRatio, double heightRatio, int minW = 680, int minH = 500, int maxW = 1480, int maxH = 1020)
        {
            var wa = owner != null ? Screen.FromControl(owner).WorkingArea : Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(0, 0, 1366, 768);
            int w = Math.Clamp((int)(wa.Width * widthRatio), Math.Min(minW, wa.Width - 60), Math.Min(maxW, wa.Width - 80));
            int h = Math.Clamp((int)(wa.Height * heightRatio), Math.Min(minH, wa.Height - 60), Math.Min(maxH, wa.Height - 80));
            return new Size(w, h);
        }

        public static DialogResult ShowScaledDialog(Form dlg, IWin32Window? owner = null)
        {
            Control? ownerCtrl = owner as Control;
            var screen = ownerCtrl != null ? Screen.FromControl(ownerCtrl) : Screen.FromPoint(Cursor.Position);
            var wa = screen.WorkingArea;
            float scale = ownerCtrl != null && ownerCtrl.DeviceDpi > 0
                ? ownerCtrl.DeviceDpi / 96f
                : (dlg.DeviceDpi > 0 ? dlg.DeviceDpi / 96f : 1f);
            scale = Math.Clamp(scale, 1.0f, 2.25f);

            dlg.AutoScaleMode = AutoScaleMode.None;
            if (dlg.FormBorderStyle == FormBorderStyle.FixedDialog)
            {
                dlg.FormBorderStyle = FormBorderStyle.Sizable;
            }
            dlg.KeyPreview = true;
            dlg.KeyDown += (_, e) => { if (e.KeyCode == Keys.Escape) dlg.Close(); };

            if (scale > 1.05f)
            {
                static void ScaleChildren(Control parent, float s)
                {
                    foreach (Control c in parent.Controls)
                    {
                        if (c is BookingSchedulePicker) continue;
                        if (c.Dock == DockStyle.None)
                        {
                            int nx = (int)Math.Round(c.Left * s);
                            int ny = (int)Math.Round(c.Top * s);
                            c.Location = new Point(nx, ny);
                            if (!(c is Label lbl && lbl.AutoSize) && !(c is CheckBox chk && chk.AutoSize) && !(c is RadioButton rb && rb.AutoSize))
                            {
                                int nw = (int)Math.Round(c.Width * s);
                                int nh = (int)Math.Round(c.Height * s);
                                c.Size = new Size(nw, nh);
                            }
                        }
                        else if (c is Panel p && (c.Dock == DockStyle.Top || c.Dock == DockStyle.Bottom))
                        {
                            p.Height = (int)Math.Round(p.Height * s);
                        }

                        if (c.HasChildren && c is not DataGridView && c is not DateTimePicker && c is not NumericUpDown)
                        {
                            ScaleChildren(c, s);
                        }
                    }
                }

                int chromeW = Math.Max(16, dlg.Width - dlg.ClientSize.Width);
                int chromeH = Math.Max(39, dlg.Height - dlg.ClientSize.Height);
                int targetW = (int)Math.Round(dlg.ClientSize.Width * scale) + chromeW;
                int targetH = (int)Math.Round(dlg.ClientSize.Height * scale) + chromeH;

                ScaleChildren(dlg, scale);

                // Ensure dialog fits all scaled controls cleanly without clipping
                int maxR = 0, maxB = 0;
                Control measureRoot = dlg;
                if (dlg.Controls.Count == 1 && dlg.Controls[0] is Panel singlePanel && singlePanel.Dock == DockStyle.Fill)
                {
                    singlePanel.AutoScroll = true;
                    measureRoot = singlePanel;
                }
                else
                {
                    dlg.AutoScroll = true;
                }
                foreach (Control c in measureRoot.Controls)
                {
                    if (!c.Visible || c.Dock != DockStyle.None) continue;
                    int r = c.Right;
                    int b = c.Bottom;
                    if (r > maxR) maxR = r;
                    if (b > maxB) maxB = b;
                }

                int pad = (int)Math.Ceiling(24 * scale);
                if (maxR > 0) targetW = Math.Max(targetW, maxR + pad + chromeW);
                if (maxB > 0) targetH = Math.Max(targetH, maxB + pad + chromeH);

                int finalW = Math.Min(targetW, Math.Max(460, (int)(wa.Width * 0.88)));
                int finalH = Math.Min(targetH, Math.Max(360, (int)(wa.Height * 0.86)));
                dlg.Size = new Size(finalW, finalH);
                dlg.MinimumSize = new Size(Math.Min(finalW, 520), Math.Min(finalH, 380));
            }

            return owner != null ? dlg.ShowDialog(owner) : dlg.ShowDialog();
        }

        public static Form CreateModalDialog(Form? owner, string title, int width, int height)
        {
            var wa = owner != null ? Screen.FromControl(owner).WorkingArea : Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(0, 0, 1366, 768);
            float scale = owner != null && owner.DeviceDpi > 0 ? owner.DeviceDpi / 96f : 1f;
            int scaledW = (int)Math.Ceiling(width * Math.Min(scale, 1.65f));
            int scaledH = (int)Math.Ceiling(height * Math.Min(scale, 1.65f));
            int clampedW = Math.Min(scaledW, Math.Max(460, (int)(wa.Width * 0.88)));
            int clampedH = Math.Min(scaledH, Math.Max(380, (int)(wa.Height * 0.86)));

            var dlg = new Form
            {
                Text = title,
                AutoScaleMode = AutoScaleMode.None,
                Size = new Size(clampedW, clampedH),
                MinimumSize = new Size(Math.Min(460, clampedW), Math.Min(360, clampedH)),
                StartPosition = owner != null ? FormStartPosition.CenterParent : FormStartPosition.CenterScreen,
                FormBorderStyle = FormBorderStyle.Sizable,
                MaximizeBox = false,
                MinimizeBox = false,
                AutoScroll = true,
                BackColor = UITheme.CardBg,
                KeyPreview = true
            };
            dlg.KeyDown += (_, e) =>
            {
                if (e.KeyCode == Keys.Escape) { dlg.DialogResult = DialogResult.Cancel; dlg.Close(); }
            };
            return dlg;
        }

        public sealed record PosCheckoutResult(
            bool Confirmed,
            string PaymentMethod,
            string? ReferenceNumber,
            decimal? CashTendered,
            bool CompleteBooking,
            bool PrintReceipt);

        public static PosCheckoutResult ShowPosCheckoutDialog(
            Form owner,
            string bookingCode,
            string customerName,
            string serviceSummary,
            decimal totalAmount,
            string currentBookingStatus)
        {
            using var dlg = CreateModalDialog(owner, $"POS Checkout - {bookingCode}", 490, 495);

            var hdr = new Panel { Dock = DockStyle.Top, Height = 64, BackColor = UITheme.PrimaryBurgundy, Padding = new Padding(18, 12, 18, 10) };
            hdr.Controls.Add(new Label
            {
                Text = $"Checkout & Payment  ({bookingCode})",
                Font = UITheme.SubHeaderFont,
                ForeColor = Color.White,
                Location = new Point(18, 10),
                AutoSize = true
            });
            hdr.Controls.Add(new Label
            {
                Text = $"{customerName}  •  {serviceSummary}",
                Font = UITheme.SmallFont,
                ForeColor = UITheme.GoldSoft,
                Location = new Point(18, 36),
                Size = new Size(430, 20),
                AutoEllipsis = true
            });

            var pnlTotal = new Panel
            {
                Location = new Point(22, 80),
                Size = new Size(428, 60),
                BackColor = UITheme.GoldSoft
            };
            pnlTotal.Controls.Add(new Label
            {
                Text = "TOTAL AMOUNT DUE",
                Font = UITheme.BadgeFont,
                ForeColor = UITheme.TextMuted,
                Location = new Point(14, 8),
                AutoSize = true
            });
            pnlTotal.Controls.Add(new Label
            {
                Text = $"₱{totalAmount:N2}",
                Font = new Font("Segoe UI", 18, FontStyle.Bold),
                ForeColor = UITheme.PrimaryBurgundy,
                Location = new Point(14, 24),
                AutoSize = true
            });

            var lblMethod = new Label { Text = "Payment Method:", Font = UITheme.BoldSmallFont, ForeColor = UITheme.TextDark, Location = new Point(22, 154), AutoSize = true };
            var cmbMethod = new ComboBox
            {
                Location = new Point(22, 176),
                Size = new Size(428, 30),
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = UITheme.BodyFont
            };
            cmbMethod.Items.AddRange(new object[] { "Cash", "GCash", "Maya", "Bank Transfer", "Credit / Debit Card" });
            cmbMethod.SelectedIndex = 0;

            var lblRef = new Label { Text = "Reference Number (GCash / Maya / Bank / Card):", Font = UITheme.BoldSmallFont, ForeColor = UITheme.TextDark, Location = new Point(22, 214), AutoSize = true };
            var txtRef = new TextBox
            {
                Location = new Point(22, 236),
                Size = new Size(428, 28),
                Font = UITheme.BodyFont,
                PlaceholderText = "Optional for Cash; enter Ref # for e-wallet or bank",
                Enabled = false
            };

            var lblTendered = new Label { Text = "Cash Tendered (₱):", Font = UITheme.BoldSmallFont, ForeColor = UITheme.TextDark, Location = new Point(22, 274), AutoSize = true };
            var numTendered = new NumericUpDown
            {
                Location = new Point(22, 296),
                Size = new Size(205, 28),
                Font = UITheme.BoldBodyFont,
                DecimalPlaces = 2,
                Maximum = 1000000m,
                Minimum = 0m,
                Value = Math.Max(0m, totalAmount)
            };

            var lblChangeTitle = new Label { Text = "Change Due:", Font = UITheme.BoldSmallFont, ForeColor = UITheme.TextDark, Location = new Point(245, 274), AutoSize = true };
            var lblChangeVal = new Label
            {
                Text = "₱0.00",
                Font = new Font("Segoe UI", 14, FontStyle.Bold),
                ForeColor = UITheme.SuccessGreen,
                Location = new Point(245, 294),
                AutoSize = true
            };

            var chkComplete = new CheckBox
            {
                Text = "Also mark wash status as Completed",
                Font = UITheme.BoldSmallFont,
                ForeColor = UITheme.TextDark,
                Location = new Point(22, 340),
                AutoSize = true,
                Checked = !string.Equals(currentBookingStatus, "Completed", StringComparison.OrdinalIgnoreCase),
                Visible = !string.Equals(currentBookingStatus, "Completed", StringComparison.OrdinalIgnoreCase)
            };

            var chkPrint = new CheckBox
            {
                Text = "Print / Export Official Receipt PDF right after payment",
                Font = UITheme.SmallFont,
                ForeColor = UITheme.TextMuted,
                Location = new Point(22, chkComplete.Visible ? 368 : 340),
                AutoSize = true,
                Checked = true
            };

            void SyncMethodUi()
            {
                bool isCash = cmbMethod.SelectedItem?.ToString() == "Cash";
                txtRef.Enabled = !isCash;
                numTendered.Enabled = isCash;
                if (!isCash)
                {
                    lblChangeVal.Text = "Exact (Digital)";
                    lblChangeVal.ForeColor = UITheme.InfoBlue;
                }
                else
                {
                    decimal diff = numTendered.Value - totalAmount;
                    lblChangeVal.Text = diff >= 0m ? $"₱{diff:N2}" : $"Short ₱{Math.Abs(diff):N2}";
                    lblChangeVal.ForeColor = diff >= 0m ? UITheme.SuccessGreen : UITheme.DangerRed;
                }
            }
            cmbMethod.SelectedIndexChanged += (_, _) => SyncMethodUi();
            numTendered.ValueChanged += (_, _) => SyncMethodUi();
            SyncMethodUi();

            var btnCancel = CreateRoundedButton("Cancel", UITheme.BorderColor, UITheme.TextDark, 110, 38, outline: true);
            btnCancel.Click += (_, _) => { dlg.DialogResult = DialogResult.Cancel; dlg.Close(); };

            var btnConfirm = CreateRoundedButton("Confirm Payment", UITheme.SuccessGreen, Color.White, 155, 38);
            void PositionPosButtons()
            {
                if (dlg.IsDisposed) return;
                int yBtn = Math.Max(btnCancel.Top, btnConfirm.Top);
                if (yBtn < 200) yBtn = 405;
                int rightX = dlg.ClientSize.Width - 22;
                btnConfirm.Location = new Point(Math.Max(140, rightX - btnConfirm.Width), yBtn);
                btnCancel.Location = new Point(Math.Max(22, btnConfirm.Left - btnCancel.Width - 10), yBtn);
            }
            dlg.HandleCreated += (_, _) => PositionPosButtons();
            btnConfirm.SizeChanged += (_, _) => PositionPosButtons();
            btnCancel.SizeChanged += (_, _) => PositionPosButtons();
            PositionPosButtons();
            btnConfirm.Click += (_, _) =>
            {
                bool isCash = cmbMethod.SelectedItem?.ToString() == "Cash";
                if (isCash && numTendered.Value < totalAmount)
                {
                    MessageBox.Show(dlg, $"Cash tendered (₱{numTendered.Value:N2}) is less than the total due (₱{totalAmount:N2}).", "Insufficient Cash", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                if (!isCash && string.IsNullOrWhiteSpace(txtRef.Text))
                {
                    MessageBox.Show(dlg, "Please enter the Reference Number for digital/bank payment.", "Reference Required", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    txtRef.Focus();
                    return;
                }
                dlg.DialogResult = DialogResult.OK;
                dlg.Close();
            };

            dlg.AcceptButton = btnConfirm;
            dlg.CancelButton = btnCancel;
            dlg.Controls.AddRange(new Control[]
            {
                hdr, pnlTotal, lblMethod, cmbMethod, lblRef, txtRef,
                lblTendered, numTendered, lblChangeTitle, lblChangeVal,
                chkComplete, chkPrint, btnCancel, btnConfirm
            });

            if (ShowScaledDialog(dlg, owner) == DialogResult.OK)
            {
                string method = cmbMethod.SelectedItem?.ToString() ?? "Cash";
                bool isCash = method == "Cash";
                return new PosCheckoutResult(
                    true,
                    method,
                    isCash ? null : txtRef.Text.Trim(),
                    isCash ? numTendered.Value : null,
                    chkComplete.Visible && chkComplete.Checked,
                    chkPrint.Checked);
            }

            return new PosCheckoutResult(false, "Cash", null, null, false, false);
        }

        private static Size MeasureTextDpi(Control? ctrl, string? text, Font font)
        {
            if (string.IsNullOrEmpty(text)) return Size.Empty;
            const TextFormatFlags flags = TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
            if (ctrl != null && ctrl.IsHandleCreated)
            {
                using var g = ctrl.CreateGraphics();
                return TextRenderer.MeasureText(g, text, font, new Size(int.MaxValue, int.MaxValue), flags);
            }
            return TextRenderer.MeasureText(text, font, new Size(int.MaxValue, int.MaxValue), flags);
        }

        public static Button CreateRoundedButton(string text, Color backColor, Color foreColor, int width, int height = 36, bool outline = false)
        {
            if (outline && foreColor.ToArgb() == Color.White.ToArgb())
            {
                foreColor = backColor.ToArgb() == UITheme.CardBg.ToArgb() ? UITheme.PrimaryBurgundy : backColor;
            }
            int baseWidth = width;
            int baseHeight = height;
            int measuredWidth = TextRenderer.MeasureText(text, UITheme.BoldSmallFont).Width + 32;
            int finalWidth = Math.Max(width, measuredWidth);
            var btn = new Button
            {
                Text = text,
                Size = new Size(finalWidth, height),
                BackColor = outline ? UITheme.CardBg : backColor,
                ForeColor = foreColor,
                FlatStyle = FlatStyle.Flat,
                Font = UITheme.BoldSmallFont,
                Cursor = Cursors.Hand,
                UseMnemonic = false
            };
            btn.FlatAppearance.BorderSize = 0;

            void SyncButtonSize()
            {
                if (btn.IsDisposed) return;
                float scale = GetDpiScale(btn);
                var sz = MeasureTextDpi(btn, btn.Text, btn.Font);
                int targetW = Math.Max((int)Math.Ceiling(baseWidth * scale), sz.Width + (int)Math.Ceiling(32 * scale));
                int targetH = Math.Max((int)Math.Ceiling(baseHeight * scale), sz.Height + (int)Math.Ceiling(14 * scale));
                if (btn.Width < targetW || btn.Height < targetH)
                {
                    btn.Size = new Size(Math.Max(btn.Width, targetW), Math.Max(btn.Height, targetH));
                }
            }

            btn.HandleCreated += (_, _) => SyncButtonSize();
            btn.DpiChangedAfterParent += (_, _) => SyncButtonSize();
            btn.TextChanged += (_, _) => SyncButtonSize();

            bool hovered = false;

            btn.MouseEnter += (s, e) => { hovered = true; btn.Invalidate(); };
            btn.MouseLeave += (s, e) => { hovered = false; btn.Invalidate(); };

            btn.Paint += (s, e) =>
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                var parentBg = ResolveOpaqueParentBg(btn.Parent);
                g.Clear(parentBg);

                var rect = new Rectangle(0, 0, btn.Width - 1, btn.Height - 1);
                using var path = GetRoundedRect(rect, 7);
                Color curBg = btn.BackColor;
                bool isLightFill = curBg.GetBrightness() > 0.85f;
                Color curHover = isLightFill ? UITheme.CardHoverBg : ControlPaint.Dark(curBg, 0.08f);
                Color fill = !btn.Enabled
                    ? Color.FromArgb(203, 213, 225)
                    : (hovered ? curHover : curBg);

                using (var br = new SolidBrush(fill))
                {
                    g.FillPath(br, path);
                }

                if (outline && isLightFill)
                {
                    Color borderCol = backColor.ToArgb() == UITheme.CardBg.ToArgb() ? UITheme.PrimaryBurgundy : backColor;
                    using var pen = new Pen(borderCol, 1.3f);
                    g.DrawPath(pen, path);
                }

                Color txtCol = !btn.Enabled ? Color.FromArgb(100, 116, 139) : btn.ForeColor;
                if (fill.GetBrightness() > 0.85f && txtCol.GetBrightness() > 0.85f)
                {
                    txtCol = UITheme.PrimaryBurgundy;
                }
                TextRenderer.DrawText(
                    g,
                    btn.Text,
                    btn.Font,
                    rect,
                    txtCol,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            };

            return btn;
        }

        public static Panel CreatePageHeader(
            string title,
            string subtitle,
            string? iconGlyph = null,
            Control? rightAction = null,
            string? planBadgeText = null,
            bool isGoldBadge = false)
        {
            var topPanel = new Panel
            {
                Dock = DockStyle.Top,
                Height = 86,
                BackColor = UITheme.CardBg
            };
            EnableDoubleBuffering(topPanel);

            var goldBar = new Panel { Dock = DockStyle.Bottom, Height = 2, BackColor = UITheme.GoldAccent };
            topPanel.Controls.Add(goldBar);

            Panel? badge = null;
            int textX = 22;
            if (!string.IsNullOrWhiteSpace(iconGlyph))
            {
                badge = new Panel
                {
                    Size = new Size(42, 42),
                    Location = new Point(20, 16),
                    BackColor = Color.Transparent
                };
                badge.Paint += (s, e) =>
                {
                    e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                    var r = new Rectangle(0, 0, badge.Width - 1, badge.Height - 1);
                    using var p = GetRoundedRect(r, 10);
                    using var br = new SolidBrush(isGoldBadge ? UITheme.GoldPillBg : UITheme.MutedRose);
                    e.Graphics.FillPath(br, p);
                    using var pen = new Pen(isGoldBadge ? UITheme.GoldAccent : UITheme.BorderColor, 1f);
                    e.Graphics.DrawPath(pen, p);
                    TextRenderer.DrawText(
                        e.Graphics,
                        iconGlyph,
                        new Font("Segoe UI", 14, FontStyle.Bold),
                        r,
                        isGoldBadge ? Color.FromArgb(150, 100, 0) : UITheme.PrimaryBurgundy,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                };
                topPanel.Controls.Add(badge);
                textX = 74;
            }

            var lblTitle = new Label
            {
                Text = title,
                Font = UITheme.HeaderFont,
                ForeColor = UITheme.PrimaryBurgundy,
                Location = new Point(textX, 10),
                AutoSize = false,
                Height = 40,
                AutoEllipsis = true,
                UseMnemonic = false
            };

            var lblSub = new Label
            {
                Text = subtitle,
                Font = UITheme.SmallFont,
                ForeColor = UITheme.TextMuted,
                Location = new Point(textX + 1, 52),
                AutoSize = false,
                Height = 24,
                AutoEllipsis = true,
                UseMnemonic = false
            };

            topPanel.Controls.Add(lblTitle);
            topPanel.Controls.Add(lblSub);

            Label? lblBadge = null;
            if (!string.IsNullOrWhiteSpace(planBadgeText))
            {
                lblBadge = new Label
                {
                    Text = planBadgeText,
                    Font = UITheme.BadgeFont,
                    ForeColor = isGoldBadge ? Color.FromArgb(145, 95, 0) : UITheme.PrimaryBurgundy,
                    BackColor = isGoldBadge ? UITheme.GoldPillBg : UITheme.MutedRose,
                    AutoSize = true,
                    Padding = new Padding(10, 5, 10, 5),
                    UseMnemonic = false
                };
                topPanel.Controls.Add(lblBadge);
            }

            if (rightAction != null)
            {
                if (rightAction is FlowLayoutPanel flp)
                {
                    flp.AutoSize = true;
                    flp.AutoSizeMode = AutoSizeMode.GrowAndShrink;
                    flp.WrapContents = false;
                    flp.Padding = Padding.Empty;
                    flp.Margin = Padding.Empty;
                    flp.BackColor = UITheme.CardBg;
                }
                topPanel.Controls.Add(rightAction);
            }

            bool layoutingHeader = false;
            void LayoutHeader()
            {
                if (layoutingHeader || topPanel.IsDisposed) return;
                layoutingHeader = true;
                try
                {
                    float scale = GetDpiScale(topPanel);
                    int padX = (int)Math.Ceiling(20 * scale);
                    int padTop = (int)Math.Ceiling(10 * scale);
                    int curTextX = padX;

                    if (badge != null)
                    {
                        int badgeSize = (int)Math.Ceiling(42 * scale);
                        badge.Size = new Size(badgeSize, badgeSize);
                        curTextX = padX + badgeSize + (int)Math.Ceiling(14 * scale);
                    }

                    int titleH = Math.Max((int)Math.Ceiling(34 * scale), MeasureTextDpi(topPanel, lblTitle.Text, lblTitle.Font).Height + (int)Math.Ceiling(8 * scale));
                    int subH = Math.Max((int)Math.Ceiling(20 * scale), MeasureTextDpi(topPanel, lblSub.Text, lblSub.Font).Height + (int)Math.Ceiling(6 * scale));

                    lblTitle.Location = new Point(curTextX, padTop);
                    lblTitle.Height = titleH;
                    lblSub.Location = new Point(curTextX + 1, lblTitle.Bottom + (int)Math.Ceiling(2 * scale));
                    lblSub.Height = subH;

                    int neededH = Math.Max((int)Math.Ceiling(86 * scale), lblSub.Bottom + (int)Math.Ceiling(14 * scale));
                    if (rightAction != null)
                    {
                        int rhCheck = rightAction.AutoSize ? Math.Max(rightAction.Height, rightAction.PreferredSize.Height) : rightAction.Height;
                        neededH = Math.Max(neededH, rhCheck + (int)Math.Ceiling(24 * scale));
                    }
                    if (topPanel.Height != neededH) topPanel.Height = neededH;

                    int contentH = topPanel.Height - 2;
                    if (badge != null)
                    {
                        badge.Location = new Point(padX, Math.Max(8, (contentH - badge.Height) / 2));
                    }

                    int rightEdge = topPanel.ClientSize.Width - padX;
                    if (rightAction != null && rightAction.Visible)
                    {
                        if (rightAction is Button rb)
                        {
                            rb.UseMnemonic = false;
                            var bsz = MeasureTextDpi(topPanel, rb.Text, rb.Font);
                            int minW = bsz.Width + (int)Math.Ceiling(32 * scale);
                            int minH = bsz.Height + (int)Math.Ceiling(14 * scale);
                            if (rb.Width < minW) rb.Width = minW;
                            if (rb.Height < minH) rb.Height = minH;
                        }
                        int rw = rightAction.AutoSize ? Math.Max(rightAction.Width, rightAction.PreferredSize.Width) : rightAction.Width;
                        int rh = rightAction.AutoSize ? Math.Min(contentH - 12, Math.Max(30, rightAction.PreferredSize.Height)) : rightAction.Height;
                        if (rightAction is FlowLayoutPanel)
                        {
                            rightAction.Size = new Size(rw, rh);
                        }
                        int actionY = Math.Max(6, (contentH - rh) / 2);
                        rightAction.Location = new Point(Math.Max(curTextX + 180, rightEdge - rw), actionY);
                        rightEdge = rightAction.Left - (int)Math.Ceiling(12 * scale);
                    }
                    if (lblBadge != null)
                    {
                        int badgeY = Math.Max(6, (contentH - lblBadge.Height) / 2);
                        lblBadge.Location = new Point(Math.Max(curTextX + 140, rightEdge - lblBadge.Width), badgeY);
                        rightEdge = lblBadge.Left - (int)Math.Ceiling(14 * scale);
                    }
                    int availW = Math.Max(160, rightEdge - curTextX);
                    lblTitle.Width = availW;
                    lblSub.Width = availW;
                }
                finally
                {
                    layoutingHeader = false;
                }
            }

            if (rightAction != null)
            {
                rightAction.SizeChanged += (s, e) => LayoutHeader();
            }
            topPanel.HandleCreated += (s, e) => LayoutHeader();
            topPanel.DpiChangedAfterParent += (s, e) => LayoutHeader();
            topPanel.Layout += (s, e) => LayoutHeader();
            topPanel.Resize += (s, e) => LayoutHeader();
            LayoutHeader();
            return topPanel;
        }

        public static Panel CreateCardSurface(Padding? padding = null)
        {
            var outer = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = UITheme.SurfaceBg,
                Padding = new Padding(0, 12, 0, 0)
            };

            var card = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = UITheme.CardBg,
                Padding = padding ?? new Padding(14)
            };
            EnableDoubleBuffering(card);
            card.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                var r = new Rectangle(0, 0, card.Width - 1, card.Height - 1);
                using var pen = new Pen(UITheme.SoftBorder, 1f);
                e.Graphics.DrawRectangle(pen, r);
            };
            outer.Controls.Add(card);
            return outer;
        }

        /// <summary>
        /// Unwraps the inner white padded surface created by CreateCardSurface.
        /// </summary>
        public static Panel GetCardInner(Panel cardSurface)
        {
            return cardSurface.Controls.Count > 0 && cardSurface.Controls[0] is Panel inner ? inner : cardSurface;
        }

        public static Panel CreateSectionCard(string title, string? subtitle, Control innerControl, Color? accentColor = null)
        {
            Color accent = accentColor ?? UITheme.PrimaryBurgundy;
            var card = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = UITheme.CardBg,
                Padding = new Padding(14, 8, 14, 14),
                Margin = new Padding(6)
            };
            EnableDoubleBuffering(card);
            card.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                var rect = new Rectangle(0, 0, card.Width - 1, card.Height - 1);
                using var pen = new Pen(UITheme.SoftBorder, 1f);
                e.Graphics.DrawRectangle(pen, rect);
                using var accBr = new SolidBrush(accent);
                e.Graphics.FillRectangle(accBr, 0, 0, card.Width, 3);
            };

            var lblT = new Label
            {
                Text = title,
                Font = UITheme.SectionFont,
                ForeColor = accent,
                Location = new Point(2, 6),
                AutoSize = true,
                UseMnemonic = false
            };

            int titleH = lblT.PreferredSize.Height;
            int hdrHeight = Math.Max(36, 6 + titleH + 8);
            var hdr = new Panel { Dock = DockStyle.Top, Height = hdrHeight, BackColor = UITheme.CardBg };
            hdr.Controls.Add(lblT);

            if (!string.IsNullOrWhiteSpace(subtitle))
            {
                int subTop = 6 + titleH + 2;
                var lblS = new Label
                {
                    Text = subtitle,
                    Font = UITheme.SmallFont,
                    ForeColor = UITheme.TextMuted,
                    Location = new Point(3, subTop),
                    AutoSize = true,
                    UseMnemonic = false
                };
                hdr.Height = Math.Max(52, subTop + lblS.PreferredSize.Height + 6);
                hdr.Controls.Add(lblS);
            }

            innerControl.Dock = DockStyle.Fill;
            card.Controls.Add(innerControl);
            card.Controls.Add(hdr);
            card.Controls.SetChildIndex(innerControl, 0);
            card.Controls.SetChildIndex(hdr, 1);
            return card;
        }

        public static Panel CreateKpiCard(string title, string value, string subtitle, Color accentColor, string? iconGlyph = null, Action? onClick = null)
        {
            bool hovered = false;
            var pnl = new Panel
            {
                Dock = DockStyle.Fill,
                MinimumSize = new Size(165, 98),
                BackColor = UITheme.CardBg,
                Margin = new Padding(5, 4, 5, 4),
                Cursor = onClick != null ? Cursors.Hand : Cursors.Default
            };
            EnableDoubleBuffering(pnl);

            pnl.Paint += (s, e) =>
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                var rect = new Rectangle(0, 0, pnl.Width - 1, pnl.Height - 1);
                using var path = GetRoundedRect(rect, 9);
                using (var bg = new SolidBrush(hovered && onClick != null ? UITheme.CardHoverBg : UITheme.CardBg))
                    g.FillPath(bg, path);

                using (var pen = new Pen(hovered && onClick != null ? accentColor : UITheme.SoftBorder, hovered && onClick != null ? 1.4f : 1f))
                    g.DrawPath(pen, path);

                // Crisp left accent pill
                using (var barPath = GetRoundedRect(new Rectangle(6, 12, 4, Math.Max(20, pnl.Height - 24)), 2))
                using (var accBr = new SolidBrush(accentColor))
                    g.FillPath(accBr, barPath);

                // Optional top-right circular icon badge
                if (!string.IsNullOrWhiteSpace(iconGlyph))
                {
                    var badgeRect = new Rectangle(pnl.Width - 38, 10, 26, 26);
                    using var tint = new SolidBrush(Color.FromArgb(26, accentColor));
                    g.FillEllipse(tint, badgeRect);
                    TextRenderer.DrawText(
                        g,
                        iconGlyph,
                        new Font("Segoe UI", 10.5f, FontStyle.Bold),
                        badgeRect,
                        accentColor,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                }
            };

            var titleFont = new Font("Segoe UI", 8f, FontStyle.Bold);
            int titleH = Math.Max(20, TextRenderer.MeasureText("Ag", titleFont).Height + 2);
            int valH = Math.Max(40, TextRenderer.MeasureText("₱0,123.45%", UITheme.KpiNumeralFont).Height + 4);
            int footH = Math.Max(22, TextRenderer.MeasureText("Ag", UITheme.SmallFont).Height + 2);

            int titleY = 10;
            int valY = titleY + titleH + 2;
            int footY = valY + valH + 2;
            int minCardH = Math.Max(114, footY + footH + 10);

            pnl.MinimumSize = new Size(165, minCardH);

            var lblTitle = new Label
            {
                Text = title.ToUpperInvariant(),
                Font = titleFont,
                ForeColor = UITheme.TextMuted,
                Location = new Point(18, titleY),
                AutoSize = false,
                Height = titleH,
                Width = 140,
                AutoEllipsis = true,
                BackColor = Color.Transparent,
                UseMnemonic = false
            };

            var lblVal = new Label
            {
                Text = value,
                Font = UITheme.KpiNumeralFont,
                ForeColor = UITheme.TextDark,
                Location = new Point(16, valY),
                AutoSize = false,
                Height = valH,
                Width = 180,
                AutoEllipsis = true,
                BackColor = Color.Transparent,
                UseMnemonic = false
            };

            var lblFooter = new Label
            {
                Text = subtitle,
                Font = UITheme.SmallFont,
                ForeColor = accentColor,
                Location = new Point(18, footY),
                AutoSize = false,
                Height = footH,
                Width = 180,
                AutoEllipsis = true,
                BackColor = Color.Transparent,
                UseMnemonic = false
            };

            pnl.Resize += (s, e) =>
            {
                int w = Math.Max(80, pnl.Width - 28);
                lblTitle.Width = Math.Max(60, w - 34);
                lblVal.Width = w;
                lblFooter.Width = w;
            };

            pnl.Controls.AddRange(new Control[] { lblTitle, lblVal, lblFooter });

            if (onClick != null)
            {
                void Enter(object? s, EventArgs e) { hovered = true; pnl.Invalidate(); }
                void Leave(object? s, EventArgs e) { hovered = false; pnl.Invalidate(); }
                void ClickHandler(object? s, EventArgs e) => onClick();

                pnl.MouseEnter += Enter;
                pnl.MouseLeave += Leave;
                pnl.Click += ClickHandler;
                foreach (Control c in pnl.Controls)
                {
                    c.Cursor = Cursors.Hand;
                    c.MouseEnter += Enter;
                    c.MouseLeave += Leave;
                    c.Click += ClickHandler;
                }
            }

            return pnl;
        }

        public static TableLayoutPanel CreateKpiGrid(int columns, int height = 132)
        {
            int titleH = Math.Max(20, TextRenderer.MeasureText("Ag", new Font("Segoe UI", 8f, FontStyle.Bold)).Height + 2);
            int valH = Math.Max(40, TextRenderer.MeasureText("₱0,123.45%", UITheme.KpiNumeralFont).Height + 4);
            int footH = Math.Max(22, TextRenderer.MeasureText("Ag", UITheme.SmallFont).Height + 2);
            int minGridH = 10 + titleH + 2 + valH + 2 + footH + 28;
            int finalH = Math.Max(height, minGridH);

            var tlp = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = finalH,
                ColumnCount = columns,
                RowCount = 1,
                BackColor = Color.Transparent,
                Margin = new Padding(0, 6, 0, 8),
                Padding = new Padding(0)
            };
            float pct = 100f / columns;
            for (int i = 0; i < columns; i++)
                tlp.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, pct));
            tlp.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            return tlp;
        }

        public static Panel CreateSegmentedBar(string title, List<(string Label, int Value, Color Color)> segments)
        {
            int total = 0;
            foreach (var seg in segments) total += Math.Max(0, seg.Value);

            int titleH = Math.Max(20, TextRenderer.MeasureText(title, UITheme.BoldSmallFont).Height);
            int legH = Math.Max(20, TextRenderer.MeasureText("Ag", UITheme.SmallFont).Height);
            int trackY = 12 + titleH + 6;
            int legY = trackY + 14 + 10;

            var card = new Panel
            {
                Dock = DockStyle.Top,
                Height = Math.Max(98, legY + legH + 12),
                BackColor = UITheme.CardBg,
                Margin = new Padding(5, 4, 5, 8)
            };
            EnableDoubleBuffering(card);

            card.Paint += (s, e) =>
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;

                var rect = new Rectangle(0, 0, card.Width - 1, card.Height - 1);
                using var borderPath = GetRoundedRect(rect, 9);
                using (var bgBr = new SolidBrush(UITheme.CardBg)) g.FillPath(bgBr, borderPath);
                using (var pen = new Pen(UITheme.SoftBorder, 1f)) g.DrawPath(pen, borderPath);

                // Title & Total
                TextRenderer.DrawText(g, title, UITheme.BoldSmallFont, new Point(16, 10), UITheme.PrimaryBurgundy, TextFormatFlags.NoPrefix);
                string totalTxt = $"Total: {total:N0}";
                var tSize = TextRenderer.MeasureText(totalTxt, UITheme.BoldSmallFont);
                TextRenderer.DrawText(g, totalTxt, UITheme.BoldSmallFont, new Point(Math.Max(220, card.Width - tSize.Width - 16), 10), UITheme.TextMuted, TextFormatFlags.NoPrefix);

                // Segmented Track
                int barX = 16;
                int barY = trackY;
                int barW = Math.Max(100, card.Width - 32);
                int barH = 14;
                var trackRect = new Rectangle(barX, barY, barW, barH);
                using (var trackPath = GetRoundedRect(trackRect, 7))
                using (var trackBr = new SolidBrush(UITheme.NeutralSoft))
                {
                    g.FillPath(trackBr, trackPath);
                    g.SetClip(trackPath);

                    if (total > 0)
                    {
                        float curX = barX;
                        for (int i = 0; i < segments.Count; i++)
                        {
                            var seg = segments[i];
                            if (seg.Value <= 0) continue;
                            float segW = (i == segments.Count - 1)
                                ? (barX + barW - curX)
                                : (barW * (seg.Value / (float)total));
                            if (segW < 2f) segW = 2f;
                            using var sb = new SolidBrush(seg.Color);
                            g.FillRectangle(sb, curX, barY, segW, barH);
                            curX += segW;
                        }
                    }

                    g.ResetClip();
                }

                // Legend Row (wraps if narrow)
                int lx = 16;
                int ly = legY;
                foreach (var seg in segments)
                {
                    string txt = total > 0
                        ? $"{seg.Label}: {seg.Value} ({seg.Value * 100.0 / total:F0}%)"
                        : $"{seg.Label}: 0";
                    var sz = TextRenderer.MeasureText(txt, UITheme.SmallFont);
                    if (lx > 16 && lx + sz.Width + 24 > card.Width - 16)
                    {
                        lx = 16;
                        ly += legH + 4;
                    }
                    using (var dotBr = new SolidBrush(seg.Color))
                        g.FillEllipse(dotBr, lx, ly + Math.Max(2, (legH - 9) / 2), 9, 9);

                    TextRenderer.DrawText(g, txt, UITheme.SmallFont, new Point(lx + 13, ly), UITheme.TextDark, TextFormatFlags.NoPrefix);
                    lx += sz.Width + 26;
                }
            };

            return card;
        }

        public static DataGridView CreateModernGrid(string emptyMessage = "No records found matching the current filter.")
        {
            var g = new DataGridView();
            StyleGrid(g, emptyMessage);
            return g;
        }

        public static void StyleGrid(DataGridView g, string emptyMessage = "No records found.")
        {
            EnableDoubleBuffering(g);
            g.Dock = DockStyle.Fill;
            g.BackgroundColor = UITheme.CardBg;
            g.BorderStyle = BorderStyle.None;
            g.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            g.GridColor = Color.FromArgb(226, 231, 238);
            g.ReadOnly = true;
            g.DataError += (_, e) => { e.ThrowException = false; };
            g.AllowUserToAddRows = false;
            g.AllowUserToDeleteRows = false;
            g.AllowUserToResizeRows = false;
            g.RowHeadersVisible = false;
            g.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            g.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            g.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.None;
            g.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            g.ColumnHeadersHeight = 56;
            g.ScrollBars = ScrollBars.Both;
            g.Font = UITheme.BodyFont;
            g.EnableHeadersVisualStyles = false;
            g.RowTemplate.Height = 76;

            g.DefaultCellStyle.BackColor = Color.White;
            g.DefaultCellStyle.ForeColor = UITheme.TextDark;
            g.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(250, 248, 249);
            g.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
            g.DefaultCellStyle.Padding = new Padding(8, 6, 8, 6);
            g.DefaultCellStyle.SelectionBackColor = UITheme.MutedRose;
            g.DefaultCellStyle.SelectionForeColor = UITheme.PrimaryBurgundy;

            g.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single;
            g.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.True;
            g.ColumnHeadersDefaultCellStyle.Font = UITheme.BoldSmallFont;
            g.ColumnHeadersDefaultCellStyle.BackColor = UITheme.HeaderTintBg;
            g.ColumnHeadersDefaultCellStyle.ForeColor = UITheme.PrimaryBurgundy;
            g.ColumnHeadersDefaultCellStyle.SelectionBackColor = UITheme.HeaderTintBg;
            g.ColumnHeadersDefaultCellStyle.SelectionForeColor = UITheme.PrimaryBurgundy;
            g.ColumnHeadersDefaultCellStyle.Padding = new Padding(8, 4, 8, 4);

            void SyncGridDpiMetrics()
            {
                if (g.IsDisposed) return;
                float scale = GetDpiScale(g);
                int hdrLineH = MeasureTextDpi(g, "Ag", UITheme.BoldSmallFont).Height;
                int cellLineH = MeasureTextDpi(g, "Ag", UITheme.BodyFont).Height;
                int hdrH = Math.Max((int)Math.Ceiling(52 * scale), hdrLineH * 2 + (int)Math.Ceiling(16 * scale));
                int rowH = Math.Max((int)Math.Ceiling(72 * scale), cellLineH * 3 + (int)Math.Ceiling(18 * scale));
                g.ColumnHeadersHeight = hdrH;
                g.RowTemplate.Height = rowH;
                foreach (DataGridViewRow r in g.Rows)
                {
                    if (r.Height != rowH) r.Height = rowH;
                }
            }
            g.HandleCreated += (_, _) => SyncGridDpiMetrics();
            g.DpiChangedAfterParent += (_, _) => SyncGridDpiMetrics();

            g.ColumnAdded += (s, e) =>
            {
                var col = e.Column;
                float scale = GetDpiScale(g);
                int headerW = MeasureTextDpi(g, col.HeaderText ?? "", UITheme.BoldSmallFont).Width + (int)Math.Ceiling(24 * scale);
                if (col is DataGridViewButtonColumn btnCol)
                {
                    int btnW = MeasureTextDpi(g, btnCol.Text ?? "", UITheme.BoldSmallFont).Width + (int)Math.Ceiling(28 * scale);
                    col.MinimumWidth = Math.Max((int)Math.Ceiling(64 * scale), Math.Max(headerW, btnW));
                }
                else
                {
                    string hdr = col.HeaderText ?? "";
                    if (hdr.Contains("Date", StringComparison.OrdinalIgnoreCase) ||
                        hdr.Contains("Time", StringComparison.OrdinalIgnoreCase) ||
                        hdr.Contains("Schedule", StringComparison.OrdinalIgnoreCase))
                    {
                        col.MinimumWidth = Math.Max((int)Math.Ceiling(118 * scale), Math.Clamp(headerW, (int)Math.Ceiling(118 * scale), (int)Math.Ceiling(160 * scale)));
                    }
                    else if (hdr.Contains("Phone", StringComparison.OrdinalIgnoreCase) ||
                             hdr.Contains("Contact", StringComparison.OrdinalIgnoreCase))
                    {
                        col.MinimumWidth = Math.Max((int)Math.Ceiling(108 * scale), headerW);
                    }
                    else if (hdr.Contains("Email", StringComparison.OrdinalIgnoreCase))
                    {
                        col.MinimumWidth = Math.Max((int)Math.Ceiling(148 * scale), headerW);
                    }
                    else if (hdr.Contains("Customer", StringComparison.OrdinalIgnoreCase) ||
                             hdr.Contains("Name", StringComparison.OrdinalIgnoreCase) ||
                             hdr.Contains("Service", StringComparison.OrdinalIgnoreCase) ||
                             hdr.Contains("Vehicle", StringComparison.OrdinalIgnoreCase) ||
                             hdr.Contains("Detailer", StringComparison.OrdinalIgnoreCase) ||
                             hdr.Contains("Staff", StringComparison.OrdinalIgnoreCase) ||
                             hdr.Contains("Source", StringComparison.OrdinalIgnoreCase))
                    {
                        col.MinimumWidth = Math.Max((int)Math.Ceiling(112 * scale), Math.Clamp(headerW, (int)Math.Ceiling(112 * scale), (int)Math.Ceiling(170 * scale)));
                    }
                    else if (hdr.Contains("Amount", StringComparison.OrdinalIgnoreCase) ||
                             hdr.Contains("Price", StringComparison.OrdinalIgnoreCase) ||
                             hdr.Contains("Revenue", StringComparison.OrdinalIgnoreCase) ||
                             hdr.Contains("Code", StringComparison.OrdinalIgnoreCase))
                    {
                        col.MinimumWidth = Math.Max((int)Math.Ceiling(96 * scale), headerW);
                    }
                    else
                    {
                        col.MinimumWidth = Math.Clamp(headerW, (int)Math.Ceiling(82 * scale), (int)Math.Ceiling(155 * scale));
                    }
                }
            };

            g.CellPainting += (s, e) =>
            {
                if (g.IsDisposed || e.RowIndex < 0 || e.ColumnIndex < 0 || e.ColumnIndex >= g.Columns.Count || e.RowIndex >= g.Rows.Count || e.Graphics == null) return;
                var col = g.Columns[e.ColumnIndex];

                // 1. Flat rounded button rendering for DataGridViewButtonColumn
                if (col is DataGridViewButtonColumn)
                {
                    string btnText = e.FormattedValue?.ToString() ?? "";
                    if (string.IsNullOrWhiteSpace(btnText)) return;

                    e.PaintBackground(e.ClipBounds, true);
                    e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;

                    int btnH = Math.Min(Math.Max(26, e.CellBounds.Height - 16), 36);
                    int btnY = e.CellBounds.Y + Math.Max(4, (e.CellBounds.Height - btnH) / 2);
                    var btnRect = new Rectangle(e.CellBounds.X + 6, btnY, Math.Max(24, e.CellBounds.Width - 12), btnH);
                    var (bgCol, fgCol, borderCol) = GetActionButtonPalette(btnText);

                    using var path = GetRoundedRect(btnRect, 6);
                    using (var br = new SolidBrush(bgCol)) e.Graphics.FillPath(br, path);
                    using (var pen = new Pen(borderCol, 1f)) e.Graphics.DrawPath(pen, path);

                    TextRenderer.DrawText(
                        e.Graphics,
                        btnText,
                        UITheme.BoldSmallFont,
                        btnRect,
                        fgCol,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

                    using (var gridPen = new Pen(g.GridColor, 1f))
                        e.Graphics.DrawLine(gridPen, e.CellBounds.Left, e.CellBounds.Bottom - 1, e.CellBounds.Right, e.CellBounds.Bottom - 1);

                    e.Handled = true;
                    return;
                }

                // 2. Clean semantic text rendering for status / segment / stage columns (not button-like pills)
                if (PillColumns.Contains(col.Name))
                {
                    string val = e.FormattedValue?.ToString() ?? "";
                    if (string.IsNullOrWhiteSpace(val)) return;

                    e.PaintBackground(e.ClipBounds, true);

                    var (_, textFg) = GetPillPalette(val);
                    var textRect = new Rectangle(
                        e.CellBounds.X + 8,
                        e.CellBounds.Y,
                        Math.Max(20, e.CellBounds.Width - 14),
                        e.CellBounds.Height);

                    TextRenderer.DrawText(
                        e.Graphics,
                        val,
                        UITheme.BoldSmallFont,
                        textRect,
                        textFg,
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

                    using (var gridPen = new Pen(g.GridColor, 1f))
                        e.Graphics.DrawLine(gridPen, e.CellBounds.Left, e.CellBounds.Bottom - 1, e.CellBounds.Right, e.CellBounds.Bottom - 1);

                    e.Handled = true;
                }
            };

            g.Paint += (s, e) =>
            {
                bool hasVisibleRow = false;
                for (int i = 0; i < g.Rows.Count; i++)
                {
                    if (g.Rows[i].Visible) { hasVisibleRow = true; break; }
                }

                if (!hasVisibleRow && g.Columns.Count > 0)
                {
                    var area = new Rectangle(0, g.ColumnHeadersHeight, g.Width, Math.Max(40, g.Height - g.ColumnHeadersHeight));
                    TextRenderer.DrawText(
                        e.Graphics,
                        emptyMessage,
                        UITheme.BodyFont,
                        area,
                        UITheme.TextMuted,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
                }
            };
        }

        private static (Color Bg, Color Fg, Color Border) GetActionButtonPalette(string text)
        {
            string t = text.ToLowerInvariant();
            if (t.Contains("archive"))
            {
                return (Color.FromArgb(254, 243, 199), Color.FromArgb(146, 64, 14), Color.FromArgb(245, 194, 88));
            }
            if (t.Contains("delete") || t.Contains("deactivate") || t.Contains("cancel") || t.Contains("void"))
                return (UITheme.DangerSoft, UITheme.DangerRed, Color.FromArgb(252, 165, 165));
            if (t.Contains("convert") || t.Contains("activate") || t.Contains("reactivate") || t.Contains("restore") || t.Contains("payment") || t.Contains("bonus") || t.Contains("reward"))
                return (UITheme.SuccessSoft, UITheme.SuccessGreen, Color.FromArgb(134, 239, 172));
            return (UITheme.MutedRose, UITheme.PrimaryBurgundy, Color.FromArgb(225, 195, 202));
        }

        public static DataGridViewButtonColumn CreateRowMenuColumn(string name = "ColActions", string headerText = "Actions")
        {
            return new DataGridViewButtonColumn
            {
                Name = name,
                HeaderText = headerText,
                Text = "•••",
                UseColumnTextForButtonValue = true,
                FillWeight = 52,
                MinimumWidth = 54
            };
        }

        public static void ShowRowActionMenu(
            DataGridView grid,
            int rowIndex,
            int columnIndex,
            params (string Label, Action OnClick, Color? ForeColor)[] items)
        {
            if (grid.IsDisposed || rowIndex < 0 || columnIndex < 0) return;

            var menu = new ContextMenuStrip
            {
                Font = UITheme.BodyFont,
                BackColor = UITheme.CardBg,
                ShowImageMargin = false
            };

            foreach (var (label, onClick, foreColor) in items)
            {
                if (label == "-")
                {
                    menu.Items.Add(new ToolStripSeparator());
                    continue;
                }
                var mi = new ToolStripMenuItem(label)
                {
                    ForeColor = foreColor ?? UITheme.TextDark,
                    Padding = new Padding(6, 4, 12, 4)
                };
                mi.Click += (s, e) => onClick?.Invoke();
                menu.Items.Add(mi);
            }

            var cellRect = grid.GetCellDisplayRectangle(columnIndex, rowIndex, cutOverflow: false);
            var pt = new Point(cellRect.Left, cellRect.Bottom);
            menu.Show(grid, pt);
        }

        private static (Color Bg, Color Fg) GetPillPalette(string value)
        {
            return value.Trim() switch
            {
                "Active" or "Active Duty" or "Completed" or "Closed Won" or "Paid" or "Success" or "Published" or "Rewarded" or "Booked" or "Converted" or "Sent" or "Read"
                    => (UITheme.SuccessSoft, UITheme.SuccessGreen),
                "VIP Champion" or "Premium Plan" or "Platinum Plan" or "Gold Multi-Branch Plan"
                    => (UITheme.GoldPillBg, Color.FromArgb(150, 100, 0)),
                "Loyal Regular" or "Qualified" or "Confirmed" or "Proposal Sent" or "Email" or "Scheduled" or "Incoming" or "Delivered"
                    => (UITheme.InfoSoft, UITheme.InfoBlue),
                "Pending" or "In Queue" or "At-Risk" or "Negotiation" or "Deactivated" or "Suspended" or "Draft" or "Expiring" or "Contacted" or "Unread"
                    => (UITheme.WarningSoft, UITheme.WarningAmber),
                "In Progress" or "New" or "Prospecting" or "SMS / Viber" or "Email + SMS" or "Outgoing" or "Open"
                    => (UITheme.MutedRose, UITheme.PrimaryBurgundy),
                "Dormant" or "Cancelled" or "Expired" or "Inactive" or "Archived" or "Failed" or "Blocked" or "Forbidden" or "Closed Lost"
                    => (UITheme.DangerSoft, UITheme.DangerRed),
                _ => (UITheme.NeutralSoft, UITheme.TextDark)
            };
        }

        public static Label CreateSidebarSectionHeader(string title, int top, bool isGold = false)
        {
            return new Label
            {
                Text = title.ToUpperInvariant(),
                Location = new Point(20, top),
                Size = new Size(220, 22),
                Font = UITheme.SidebarSectionFont,
                ForeColor = isGold ? UITheme.GoldAccent : Color.FromArgb(215, 175, 185),
                TextAlign = ContentAlignment.BottomLeft,
                UseMnemonic = false
            };
        }

        public static Panel BuildSidebarFooter(string email, string roleText, Action onLogout, Color footerBg)
        {
            var pnlBottom = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 122,
                BackColor = footerBg
            };

            var topBorder = new Panel { Dock = DockStyle.Top, Height = 1, BackColor = Color.FromArgb(120, 35, 50) };
            pnlBottom.Controls.Add(topBorder);

            var lblUser = new Label
            {
                Text = $"● {email}",
                Font = UITheme.BoldSmallFont,
                ForeColor = Color.White,
                Location = new Point(18, 12),
                Size = new Size(224, 20),
                AutoEllipsis = true,
                UseMnemonic = false
            };

            var lblRole = new Label
            {
                Text = roleText,
                Font = new Font("Segoe UI", 8.2f, FontStyle.Regular),
                ForeColor = UITheme.GoldAccent,
                Location = new Point(18, 34),
                Size = new Size(224, 18),
                AutoEllipsis = true,
                UseMnemonic = false
            };

            var btnLogout = new Button
            {
                Text = "  ⏻  Sign Out",
                Location = new Point(14, 66),
                Size = new Size(232, 40),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(148, 24, 44),
                ForeColor = Color.White,
                Font = UITheme.BoldBodyFont,
                TextAlign = ContentAlignment.MiddleLeft,
                Cursor = Cursors.Hand,
                Padding = new Padding(12, 0, 0, 0),
                UseMnemonic = false
            };
            btnLogout.FlatAppearance.BorderSize = 0;
            btnLogout.MouseEnter += (s, e) => btnLogout.BackColor = Color.FromArgb(175, 32, 54);
            btnLogout.MouseLeave += (s, e) => btnLogout.BackColor = Color.FromArgb(148, 24, 44);
            btnLogout.Click += (s, e) => onLogout();

            pnlBottom.Controls.AddRange(new Control[] { lblUser, lblRole, btnLogout });

            bool layoutingFooter = false;
            void LayoutFooter()
            {
                if (layoutingFooter || pnlBottom.IsDisposed) return;
                layoutingFooter = true;
                try
                {
                    float scale = GetDpiScale(pnlBottom);
                    int padX = (int)Math.Ceiling(16 * scale);
                    int btnPadX = (int)Math.Ceiling(14 * scale);
                    int w = Math.Max(220, pnlBottom.ClientSize.Width);
                    int innerW = Math.Max(160, w - padX * 2);

                    int userH = Math.Max((int)Math.Ceiling(20 * scale), MeasureTextDpi(pnlBottom, lblUser.Text, lblUser.Font).Height + 4);
                    int roleH = Math.Max((int)Math.Ceiling(18 * scale), MeasureTextDpi(pnlBottom, lblRole.Text, lblRole.Font).Height + 4);
                    int btnH = Math.Max((int)Math.Ceiling(40 * scale), MeasureTextDpi(pnlBottom, btnLogout.Text, btnLogout.Font).Height + (int)Math.Ceiling(16 * scale));

                    lblUser.Location = new Point(padX, (int)Math.Ceiling(12 * scale));
                    lblUser.Size = new Size(innerW, userH);

                    lblRole.Location = new Point(padX, lblUser.Bottom + (int)Math.Ceiling(3 * scale));
                    lblRole.Size = new Size(innerW, roleH);

                    btnLogout.Location = new Point(btnPadX, lblRole.Bottom + (int)Math.Ceiling(12 * scale));
                    btnLogout.Size = new Size(Math.Max(160, w - btnPadX * 2), btnH);

                    int neededH = btnLogout.Bottom + (int)Math.Ceiling(14 * scale);
                    if (pnlBottom.Height != neededH) pnlBottom.Height = neededH;
                }
                finally
                {
                    layoutingFooter = false;
                }
            }

            pnlBottom.HandleCreated += (_, _) => LayoutFooter();
            pnlBottom.DpiChangedAfterParent += (_, _) => LayoutFooter();
            pnlBottom.Resize += (_, _) => LayoutFooter();
            LayoutFooter();
            return pnlBottom;
        }

        public static void SyncSidebarButtonWidths(Panel navContainer)
        {
            // Snapshot original vertical order once so repeated DPI/resize layouts stay deterministic
            var ordered = new List<Control>();
            foreach (Control c in navContainer.Controls)
            {
                if (c is Button || c is Label) ordered.Add(c);
            }
            ordered.Sort((a, b) => a.Top.CompareTo(b.Top));

            bool adjusting = false;
            void Adjust()
            {
                if (adjusting || navContainer.IsDisposed) return;
                adjusting = true;
                try
                {
                    float scale = GetDpiScale(navContainer);
                    int neededW = (int)Math.Ceiling(272 * scale);

                    // 1. Measure all nav buttons and section headers
                    foreach (Control c in ordered)
                    {
                        if (c.IsDisposed || !c.Visible) continue;
                        if (c is Button b)
                        {
                            int txtW = MeasureTextDpi(navContainer, b.Text, b.Font).Width;
                            neededW = Math.Max(neededW, txtW + b.Padding.Left + b.Padding.Right + (int)Math.Ceiling(32 * scale));
                        }
                        else if (c is Label l)
                        {
                            int txtW = MeasureTextDpi(navContainer, l.Text, l.Font).Width;
                            neededW = Math.Max(neededW, txtW + (int)Math.Ceiling(40 * scale));
                        }
                    }

                    // 2. Measure brand header labels in parent sidebar (pnlBrand docked at Top)
                    Panel? sidebar = navContainer.Parent as Panel;
                    Panel? brandPanel = null;
                    if (sidebar != null && !sidebar.IsDisposed)
                    {
                        foreach (Control sc in sidebar.Controls)
                        {
                            if (sc is Panel p && p.Dock == DockStyle.Top)
                            {
                                brandPanel = p;
                                foreach (Control bc in p.Controls)
                                {
                                    if (bc is Label bl)
                                    {
                                        int bw = MeasureTextDpi(p, bl.Text, bl.Font).Width + (int)Math.Ceiling(40 * scale);
                                        neededW = Math.Max(neededW, bw);
                                    }
                                }
                                break;
                            }
                        }

                        // Clamp sidebar width so it never crowds the main workspace on smaller monitors
                        int maxSidebarW = sidebar.FindForm() is Form f && f.ClientSize.Width > 800
                            ? Math.Min((int)Math.Ceiling(440 * scale), (int)(f.ClientSize.Width * 0.28))
                            : (int)Math.Ceiling(420 * scale);
                        int targetSidebarW = Math.Clamp(neededW, (int)Math.Ceiling(260 * scale), Math.Max((int)Math.Ceiling(286 * scale), maxSidebarW));

                        if (sidebar.Width != targetSidebarW)
                        {
                            sidebar.Width = targetSidebarW;
                        }

                        // Re-layout brand header labels to full sidebar width + DPI-scaled heights
                        if (brandPanel != null)
                        {
                            int padX = (int)Math.Ceiling(18 * scale);
                            int yBrand = (int)Math.Ceiling(16 * scale);
                            int brandInnerW = Math.Max(180, targetSidebarW - padX * 2);
                            var brandLabels = new List<Label>();
                            foreach (Control bc in brandPanel.Controls)
                            {
                                if (bc is Label bl) brandLabels.Add(bl);
                            }
                            brandLabels.Sort((a, b) => a.Top.CompareTo(b.Top));
                            foreach (var bl in brandLabels)
                            {
                                int lh = Math.Max((int)Math.Ceiling(20 * scale), MeasureTextDpi(brandPanel, bl.Text, bl.Font).Height + (int)Math.Ceiling(4 * scale));
                                bl.Location = new Point(padX, yBrand);
                                bl.Size = new Size(brandInnerW, lh);
                                yBrand = bl.Bottom + (int)Math.Ceiling(4 * scale);
                            }
                            int neededBrandH = Math.Max((int)Math.Ceiling(88 * scale), yBrand + (int)Math.Ceiling(14 * scale));
                            if (brandPanel.Height != neededBrandH) brandPanel.Height = neededBrandH;
                        }
                    }

                    // 3. Restack nav section headers and buttons cleanly for current DPI
                    int navW = Math.Max(220, navContainer.ClientSize.Width);
                    int y = (int)Math.Ceiling(6 * scale);
                    int secGapTop = (int)Math.Ceiling(8 * scale);
                    int secGapBottom = (int)Math.Ceiling(4 * scale);
                    int btnPadLeft = (int)Math.Ceiling(16 * scale);
                    int btnPadRight = (int)Math.Ceiling(10 * scale);

                    foreach (Control c in ordered)
                    {
                        if (c.IsDisposed || !c.Visible) continue;
                        if (c is Label l)
                        {
                            y += secGapTop;
                            int lh = Math.Max((int)Math.Ceiling(20 * scale), MeasureTextDpi(navContainer, l.Text, l.Font).Height + (int)Math.Ceiling(4 * scale));
                            l.Location = new Point((int)Math.Ceiling(18 * scale), y);
                            l.Size = new Size(Math.Max(160, navW - (int)Math.Ceiling(28 * scale)), lh);
                            y = l.Bottom + secGapBottom;
                        }
                        else if (c is Button b)
                        {
                            int bh = Math.Max((int)Math.Ceiling(38 * scale), MeasureTextDpi(navContainer, b.Text, b.Font).Height + (int)Math.Ceiling(16 * scale));
                            b.Padding = new Padding(btnPadLeft, 0, btnPadRight, 0);
                            b.Location = new Point(0, y);
                            b.Size = new Size(navW, bh);
                            y = b.Bottom;
                        }
                    }
                }
                finally
                {
                    adjusting = false;
                }
            }

            navContainer.HandleCreated += (s, e) => Adjust();
            navContainer.DpiChangedAfterParent += (s, e) => Adjust();
            navContainer.Layout += (s, e) => Adjust();
            navContainer.Resize += (s, e) => Adjust();
            Adjust();
        }

        public static void ApplyDynamicFilterLayout(Panel bar, int leftPad = 20, int gap = 10)
        {
            if (bar.Height < 56) bar.Height = 56;
            bar.AutoScroll = false;
            bar.Padding = Padding.Empty;

            bool arranging = false;
            var hookedControls = new HashSet<Control>();
            void Arrange()
            {
                if (arranging || bar.IsDisposed) return;
                arranging = true;
                try
                {
                    float scale = GetDpiScale(bar);
                    int scaledPad = (int)Math.Ceiling(leftPad * scale);
                    int scaledGap = (int)Math.Ceiling(gap * scale);
                    int vPad = (int)Math.Ceiling(10 * scale);
                    int rowGap = (int)Math.Ceiling(8 * scale);

                    var items = new List<Control>();
                    foreach (Control c in bar.Controls)
                    {
                        if (!c.Visible || c.Dock != DockStyle.None) continue;
                        if (hookedControls.Add(c))
                        {
                            c.SizeChanged += (_, _) => Arrange();
                            c.VisibleChanged += (_, _) => Arrange();
                        }
                        if (c.Anchor != (AnchorStyles.Top | AnchorStyles.Left))
                        {
                            c.Anchor = AnchorStyles.Top | AnchorStyles.Left;
                        }
                        if (c is Button b)
                        {
                            b.UseMnemonic = false;
                            var sz = MeasureTextDpi(bar, b.Text, b.Font);
                            int minW = sz.Width + (int)Math.Ceiling(28 * scale);
                            int minH = Math.Max((int)Math.Ceiling(34 * scale), sz.Height + (int)Math.Ceiling(14 * scale));
                            if (b.Width < minW) b.Width = minW;
                            if (b.Height < minH) b.Height = minH;
                        }
                        else if (c is Label l)
                        {
                            l.UseMnemonic = false;
                        }
                        items.Add(c);
                    }

                    if (items.Count == 0) return;

                    int availW = bar.ClientSize.Width;
                    if (availW < 260 && bar.Parent != null && bar.Parent.ClientSize.Width > 260)
                    {
                        availW = bar.Parent.ClientSize.Width;
                    }
                    if (availW < 260) availW = 1000;
                    int maxRight = Math.Max(scaledPad + 220, availW - scaledPad);

                    var rows = new List<List<Control>>();
                    var currentRow = new List<Control>();
                    int curX = scaledPad;

                    for (int i = 0; i < items.Count; i++)
                    {
                        var c = items[i];
                        int neededW = c.Width;
                        bool pairWithNext = c is Label
                            && i + 1 < items.Count
                            && (items[i + 1] is TextBox || items[i + 1] is ComboBox || items[i + 1] is DateTimePicker || items[i + 1] is NumericUpDown);
                        if (pairWithNext)
                        {
                            neededW += scaledGap + items[i + 1].Width;
                        }

                        if (currentRow.Count > 0 && curX + neededW > maxRight)
                        {
                            rows.Add(currentRow);
                            currentRow = new List<Control>();
                            curX = scaledPad;
                        }

                        currentRow.Add(c);
                        curX += c.Width + scaledGap;
                    }
                    if (currentRow.Count > 0) rows.Add(currentRow);

                    int y = vPad;
                    foreach (var row in rows)
                    {
                        int rowH = 0;
                        foreach (var c in row)
                        {
                            if (c.Height > rowH) rowH = c.Height;
                        }
                        int x = scaledPad;
                        foreach (var c in row)
                        {
                            int cy = y + Math.Max(0, (rowH - c.Height) / 2);
                            c.Location = new Point(x, cy);
                            x += c.Width + scaledGap;
                        }
                        y += rowH + rowGap;
                    }

                    int totalH = Math.Max((int)Math.Ceiling(54 * scale), y - rowGap + vPad + 2);
                    if (bar.Height != totalH)
                    {
                        bar.Height = totalH;
                    }
                }
                finally
                {
                    arranging = false;
                }
            }

            bar.HandleCreated += (_, _) => Arrange();
            bar.DpiChangedAfterParent += (_, _) => Arrange();
            bar.Layout += (_, _) => Arrange();
            bar.Resize += (_, _) => Arrange();
            bar.ControlAdded += (_, _) => Arrange();
            Arrange();
        }

        public static (Label EmailLabel, Label RoleLabel, Label StatusLabel, Label IdLabel) BuildMyAccountView(
            Form owner,
            Panel contentPanel,
            ApiClient api,
            string headerTitle,
            string headerSubtitle,
            string roleTitle,
            string accessScopeSummary,
            bool isSuperAdmin = false)
        {
            contentPanel.Controls.Clear();

            string tenantName = isSuperAdmin ? "Carwash CRM Platform" : (api.CurrentUserCompanyName ?? "Tenant 1");
            string planName = isSuperAdmin ? "Enterprise Master" : (api.CurrentUserPlanName ?? (api.IsPremiumPlan ? "Premium Plan" : "Basic Plan"));
            string dbName = isSuperAdmin ? "Master DB (db80919)" : (api.CurrentUserDatabaseName ?? (api.CurrentUserCompanyCode == "TENANT-002" ? "db82087" : "db81477"));
            string email = api.CurrentUserEmail ?? "user@carwashcrm.com";
            bool isGold = isSuperAdmin || api.IsPremiumPlan;

            var topPanel = CreatePageHeader(
                headerTitle,
                headerSubtitle,
                "👤",
                null,
                isSuperAdmin ? "★ PLATFORM OWNER" : (api.IsGoldPlan ? "★ GOLD PLAN" : (api.IsPlatinumPlan ? "★ PLATINUM PLAN" : "BASIC PLAN")),
                isGold);
            contentPanel.Controls.Add(topPanel);

            var bodyOuter = new Panel { Dock = DockStyle.Fill, BackColor = UITheme.SurfaceBg, Padding = new Padding(0, 14, 0, 0), AutoScroll = true };

            var grid = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 470,
                ColumnCount = 2,
                RowCount = 1,
                BackColor = Color.Transparent
            };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            // Left Card: Identity & Subscription
            var pnlIdentity = new Panel { Dock = DockStyle.Fill, BackColor = UITheme.CardBg, Padding = new Padding(20), AutoScroll = true };
            string initials = email.Length >= 2 ? email.Substring(0, 2).ToUpperInvariant() : "CW";

            var avatar = new Panel { Size = new Size(64, 64), BackColor = Color.Transparent };
            avatar.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                int w = avatar.Width - 1;
                int h = avatar.Height - 1;
                using var br = new SolidBrush(UITheme.PrimaryBurgundy);
                e.Graphics.FillEllipse(br, 0, 0, w, h);
                using var pen = new Pen(UITheme.GoldAccent, 2f);
                e.Graphics.DrawEllipse(pen, 1, 1, w - 2, h - 2);
                TextRenderer.DrawText(e.Graphics, initials, new Font("Segoe UI", 16, FontStyle.Bold), new Rectangle(0, 0, avatar.Width, avatar.Height), Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            };

            var lblCompany = new Label
            {
                Text = tenantName,
                Font = UITheme.HeaderFont,
                ForeColor = UITheme.PrimaryBurgundy,
                AutoSize = true,
                UseMnemonic = false
            };

            var lblPlanPill = new Label
            {
                Text = isGold ? $"★ {planName} • {dbName}" : $"{planName} • {dbName}",
                Font = UITheme.BadgeFont,
                ForeColor = isGold ? Color.FromArgb(145, 95, 0) : UITheme.PrimaryBurgundy,
                BackColor = isGold ? UITheme.GoldPillBg : UITheme.MutedRose,
                AutoSize = true,
                Padding = new Padding(8, 4, 8, 4),
                UseMnemonic = false
            };

            var divider = new Panel { Height = 1, BackColor = UITheme.SoftBorder };

            var lblEmail = new Label { Text = $"Signed-in Email: {email}", Font = UITheme.BoldBodyFont, ForeColor = UITheme.TextDark, AutoSize = true, UseMnemonic = false };
            var lblRole = new Label { Text = $"Role: {roleTitle}", Font = UITheme.BodyFont, ForeColor = UITheme.PrimaryBurgundy, AutoSize = true, UseMnemonic = false };
            var lblStatus = new Label { Text = "Account Status: Active & Verified", Font = UITheme.BoldSmallFont, ForeColor = UITheme.SuccessGreen, AutoSize = true, UseMnemonic = false };
            var lblId = new Label { Text = $"Access Scope: {accessScopeSummary}", Font = UITheme.SmallFont, ForeColor = UITheme.TextMuted, AutoSize = false, UseMnemonic = false };

            pnlIdentity.Controls.AddRange(new Control[] { avatar, lblCompany, lblPlanPill, divider, lblEmail, lblRole, lblStatus, lblId });

            bool layoutingIdentity = false;
            void LayoutIdentity()
            {
                if (layoutingIdentity || pnlIdentity.IsDisposed) return;
                layoutingIdentity = true;
                try
                {
                    float scale = GetDpiScale(pnlIdentity);
                    int padX = (int)Math.Ceiling(12 * scale);
                    int padY = (int)Math.Ceiling(12 * scale);
                    int avSize = (int)Math.Ceiling(64 * scale);
                    int innerW = Math.Max(220, pnlIdentity.ClientSize.Width - padX * 2);

                    avatar.Location = new Point(padX, padY);
                    avatar.Size = new Size(avSize, avSize);

                    int tx = avatar.Right + (int)Math.Ceiling(14 * scale);
                    lblCompany.Location = new Point(tx, padY);
                    lblPlanPill.Location = new Point(tx, lblCompany.Bottom + (int)Math.Ceiling(6 * scale));

                    int y = Math.Max(avatar.Bottom, lblPlanPill.Bottom) + (int)Math.Ceiling(16 * scale);
                    divider.Location = new Point(padX, y);
                    divider.Width = innerW;

                    y = divider.Bottom + (int)Math.Ceiling(16 * scale);
                    int step = (int)Math.Ceiling(10 * scale);
                    lblEmail.Location = new Point(padX, y);
                    y = lblEmail.Bottom + step;
                    lblRole.Location = new Point(padX, y);
                    y = lblRole.Bottom + step;
                    lblStatus.Location = new Point(padX, y);
                    y = lblStatus.Bottom + step + (int)Math.Ceiling(4 * scale);

                    var scopeSz = TextRenderer.MeasureText(lblId.Text, lblId.Font, new Size(innerW, int.MaxValue), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
                    lblId.Location = new Point(padX, y);
                    lblId.Size = new Size(innerW, Math.Max((int)Math.Ceiling(48 * scale), scopeSz.Height + (int)Math.Ceiling(8 * scale)));
                }
                finally
                {
                    layoutingIdentity = false;
                }
            }
            pnlIdentity.HandleCreated += (_, _) => LayoutIdentity();
            pnlIdentity.Resize += (_, _) => LayoutIdentity();
            pnlIdentity.DpiChangedAfterParent += (_, _) => LayoutIdentity();
            LayoutIdentity();

            var leftCard = CreateSectionCard("Account Identity & Tenant Binding", "Workspace credentials and isolation profile", pnlIdentity, UITheme.PrimaryBurgundy);
            leftCard.Margin = new Padding(0, 0, 10, 0);

            // Right Card: Security / Password Change
            var pnlPwd = new Panel { Dock = DockStyle.Fill, BackColor = UITheme.CardBg, Padding = new Padding(20), AutoScroll = true };

            var lblOld = new Label { Text = "Current Password", AutoSize = true, Font = UITheme.BoldSmallFont, ForeColor = UITheme.TextDark, UseMnemonic = false };
            var txtOld = new TextBox { Font = UITheme.BodyFont, UseSystemPasswordChar = true };

            var lblNew = new Label { Text = "New Password (min 8 characters)", AutoSize = true, Font = UITheme.BoldSmallFont, ForeColor = UITheme.TextDark, UseMnemonic = false };
            var txtNew = new TextBox { Font = UITheme.BodyFont, UseSystemPasswordChar = true };

            var lblConfirm = new Label { Text = "Confirm New Password", AutoSize = true, Font = UITheme.BoldSmallFont, ForeColor = UITheme.TextDark, UseMnemonic = false };
            var txtConfirm = new TextBox { Font = UITheme.BodyFont, UseSystemPasswordChar = true };

            var chkShow = new CheckBox { Text = "Show passwords", AutoSize = true, Font = UITheme.SmallFont, ForeColor = UITheme.TextMuted, Cursor = Cursors.Hand };
            chkShow.CheckedChanged += (s, e) =>
            {
                bool show = chkShow.Checked;
                txtOld.UseSystemPasswordChar = !show;
                txtNew.UseSystemPasswordChar = !show;
                txtConfirm.UseSystemPasswordChar = !show;
            };

            var btnSave = CreateRoundedButton("Save & Apply New Password", UITheme.PrimaryBurgundy, Color.White, 230, 40);

            bool layoutingPwd = false;
            void LayoutPwd()
            {
                if (layoutingPwd || pnlPwd.IsDisposed) return;
                layoutingPwd = true;
                try
                {
                    float scale = GetDpiScale(pnlPwd);
                    int padX = (int)Math.Ceiling(12 * scale);
                    int y = (int)Math.Ceiling(12 * scale);
                    int lblGap = (int)Math.Ceiling(4 * scale);
                    int rowGap = (int)Math.Ceiling(12 * scale);
                    int innerW = Math.Max(220, pnlPwd.ClientSize.Width - padX * 2);

                    lblOld.Location = new Point(padX, y);
                    y = lblOld.Bottom + lblGap;
                    txtOld.Location = new Point(padX, y);
                    txtOld.Width = innerW;
                    y = txtOld.Bottom + rowGap;

                    lblNew.Location = new Point(padX, y);
                    y = lblNew.Bottom + lblGap;
                    txtNew.Location = new Point(padX, y);
                    txtNew.Width = innerW;
                    y = txtNew.Bottom + rowGap;

                    lblConfirm.Location = new Point(padX, y);
                    y = lblConfirm.Bottom + lblGap;
                    txtConfirm.Location = new Point(padX, y);
                    txtConfirm.Width = innerW;
                    y = txtConfirm.Bottom + rowGap;

                    chkShow.Location = new Point(padX, y);
                    y = chkShow.Bottom + (int)Math.Ceiling(14 * scale);

                    btnSave.Location = new Point(padX, y);

                    int neededGridH = Math.Max((int)Math.Ceiling(470 * scale), btnSave.Bottom + (int)Math.Ceiling(110 * scale));
                    if (grid.Height < neededGridH) grid.Height = neededGridH;
                }
                finally
                {
                    layoutingPwd = false;
                }
            }
            pnlPwd.HandleCreated += (_, _) => LayoutPwd();
            pnlPwd.Resize += (_, _) => LayoutPwd();
            pnlPwd.DpiChangedAfterParent += (_, _) => LayoutPwd();
            btnSave.SizeChanged += (_, _) => LayoutPwd();
            btnSave.Click += async (s, e) =>
            {
                if (string.IsNullOrWhiteSpace(txtOld.Text) || string.IsNullOrWhiteSpace(txtNew.Text))
                {
                    MessageBox.Show(owner, "Please enter your current and new password.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                if (txtNew.Text.Length < 8)
                {
                    MessageBox.Show(owner, "New password must be at least 8 characters long.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                if (txtNew.Text != txtConfirm.Text)
                {
                    MessageBox.Show(owner, "New password and confirmation do not match.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                btnSave.Enabled = false;
                var (ok, msg) = await api.ChangePasswordAsync(txtOld.Text, txtNew.Text);
                btnSave.Enabled = true;

                var hostForm = contentPanel.FindForm() ?? owner;
                if (ok)
                {
                    MessageBox.Show(hostForm, "Password updated successfully!", "Security Updated", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    txtOld.Clear();
                    txtNew.Clear();
                    txtConfirm.Clear();
                }
                else
                {
                    MessageBox.Show(hostForm, $"Failed to update password: {msg}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            };

            pnlPwd.Controls.AddRange(new Control[] { lblOld, txtOld, lblNew, txtNew, lblConfirm, txtConfirm, chkShow, btnSave });
            var rightCard = CreateSectionCard("Credential & Password Security", "Update your sign-in password", pnlPwd, UITheme.DarkBurgundy);
            rightCard.Margin = new Padding(10, 0, 0, 0);

            grid.Controls.Add(leftCard, 0, 0);
            grid.Controls.Add(rightCard, 1, 0);
            bodyOuter.Controls.Add(grid);

            bool isTenantAdmin = !isSuperAdmin &&
                (string.Equals(api.CurrentUserRole, "TenantAdmin", StringComparison.OrdinalIgnoreCase)
                 || string.Equals(api.CurrentUserRole, "Admin", StringComparison.OrdinalIgnoreCase));

            if (isSuperAdmin || isTenantAdmin)
            {
                var tabs = new TabControl
                {
                    Dock = DockStyle.Fill,
                    Font = UITheme.BoldSmallFont
                };

                var tabProfile = new TabPage("👤 Account & Security") { BackColor = UITheme.SurfaceBg };
                tabProfile.Controls.Add(bodyOuter);

                var tabArchive = new TabPage(isSuperAdmin ? "📦 Archive Center (Super Admin)" : "📦 Archive Center (Admin Only)")
                {
                    BackColor = UITheme.SurfaceBg,
                    Padding = new Padding(12)
                };

                var archFilterBar = new Panel
                {
                    Dock = DockStyle.Top,
                    Height = 54,
                    BackColor = UITheme.CardBg,
                    Padding = new Padding(12, 8, 12, 8)
                };
                archFilterBar.Controls.Add(new Panel { Dock = DockStyle.Bottom, Height = 1, BackColor = UITheme.SoftBorder });

                var lblCat = new Label { Text = "Category:", AutoSize = true, Font = UITheme.BoldSmallFont, UseMnemonic = false };
                var cmbCat = new ComboBox
                {
                    Size = new Size(195, 28),
                    DropDownStyle = ComboBoxStyle.DropDownList,
                    Font = UITheme.BodyFont
                };
                if (isSuperAdmin)
                {
                    cmbCat.Items.AddRange(new object[]
                    {
                        "All Archived",
                        "Tenant Accounts",
                        "Subscription Plans",
                        "Tenant Subscriptions",
                        "Terms & Conditions"
                    });
                }
                else
                {
                    cmbCat.Items.AddRange(new object[]
                    {
                        "All Archived",
                        "Services",
                        "Team & Staff",
                        "Customers",
                        "Leads",
                        "Promotions",
                        "Activities",
                        "Follow-ups",
                        "Customer Feedback",
                        "Cancelled Bookings"
                    });
                }
                cmbCat.SelectedIndex = 0;

                var txtArchSearch = new TextBox
                {
                    Size = new Size(210, 28),
                    Font = UITheme.BodyFont,
                    PlaceholderText = "Search code, name, details..."
                };

                var btnArchRefresh = CreateRoundedButton("↻ Refresh", UITheme.PrimaryBurgundy, Color.White, 110, 32);
                var lblArchCount = new Label
                {
                    Text = "Total Archived: 0",
                    AutoSize = true,
                    Font = UITheme.BoldSmallFont,
                    ForeColor = UITheme.PrimaryBurgundy,
                    UseMnemonic = false
                };

                archFilterBar.Controls.AddRange(new Control[] { lblCat, cmbCat, txtArchSearch, btnArchRefresh, lblArchCount });
                ApplyDynamicFilterLayout(archFilterBar, leftPad: 12, gap: 10);

                var archGrid = CreateModernGrid("No archived records found.");
                archGrid.Columns.Add("CategoryKey", "CategoryKey");
                archGrid.Columns["CategoryKey"]!.Visible = false;
                archGrid.Columns.Add("RecordId", "RecordId");
                archGrid.Columns["RecordId"]!.Visible = false;
                archGrid.Columns.Add("Category", "Module");
                archGrid.Columns.Add("Code", "Code");
                archGrid.Columns.Add("Title", "Name / Summary");
                archGrid.Columns.Add("Details", "Details");
                archGrid.Columns.Add("Date", "Date");
                archGrid.Columns["Category"]!.FillWeight = 90;
                archGrid.Columns["Code"]!.FillWeight = 78;
                archGrid.Columns["Title"]!.FillWeight = 145;
                archGrid.Columns["Details"]!.FillWeight = 165;
                archGrid.Columns["Date"]!.FillWeight = 85;
                archGrid.Columns.Add(new DataGridViewButtonColumn
                {
                    Name = "ColRestoreArchive",
                    HeaderText = "Action",
                    Text = "♻ Restore",
                    UseColumnTextForButtonValue = true,
                    FillWeight = 78
                });

                var archRows = new List<(string CatKey, string CatLabel, int Id, string Code, string Title, string Details, string DateStr)>();

                void RenderArchiveRows()
                {
                    string q = txtArchSearch.Text.Trim();
                    archGrid.Rows.Clear();
                    int shown = 0;
                    foreach (var r in archRows)
                    {
                        if (!string.IsNullOrEmpty(q))
                        {
                            bool match = r.CatLabel.Contains(q, StringComparison.OrdinalIgnoreCase)
                                || r.Code.Contains(q, StringComparison.OrdinalIgnoreCase)
                                || r.Title.Contains(q, StringComparison.OrdinalIgnoreCase)
                                || r.Details.Contains(q, StringComparison.OrdinalIgnoreCase);
                            if (!match) continue;
                        }
                        archGrid.Rows.Add(r.CatKey, r.Id, r.CatLabel, r.Code, r.Title, r.Details, r.DateStr);
                        shown++;
                    }
                    lblArchCount.Text = $"Total Archived: {shown}";
                }

                string MapCategoryFilter(string display) => display switch
                {
                    "Tenant Accounts" => "Tenants",
                    "Subscription Plans" => "Plans",
                    "Tenant Subscriptions" => "Subscriptions",
                    "Terms & Conditions" => "Terms",
                    "Services" => "Services",
                    "Team & Staff" => "TeamStaff",
                    "Customers" => "Customers",
                    "Leads" => "Leads",
                    "Promotions" => "Promotions",
                    "Activities" => "Activities",
                    "Follow-ups" => "FollowUps",
                    "Customer Feedback" => "Feedback",
                    "Cancelled Bookings" => "Bookings",
                    _ => "All"
                };

                async Task LoadArchiveCenterAsync()
                {
                    string catParam = MapCategoryFilter(cmbCat.SelectedItem?.ToString() ?? "All Archived");
                    var data = isSuperAdmin
                        ? await api.GetSuperAdminArchivedItemsAsync(catParam)
                        : await api.GetTenantArchivedItemsAsync(catParam);
                    if (archGrid.IsDisposed) return;

                    archRows.Clear();
                    if (data.HasValue && data.Value.ValueKind == System.Text.Json.JsonValueKind.Array)
                    {
                        foreach (var item in data.Value.EnumerateArray())
                        {
                            string ck = item.TryGetProperty("categoryKey", out var p1) ? p1.GetString() ?? "" : "";
                            string cl = item.TryGetProperty("categoryLabel", out var p2) ? p2.GetString() ?? "" : "";
                            int rid = item.TryGetProperty("recordId", out var p3) && p3.ValueKind == System.Text.Json.JsonValueKind.Number ? p3.GetInt32() : 0;
                            string rc = item.TryGetProperty("recordCode", out var p4) ? p4.GetString() ?? "" : "";
                            string rt = item.TryGetProperty("title", out var p5) ? p5.GetString() ?? "" : "";
                            string rd = item.TryGetProperty("details", out var p6) ? p6.GetString() ?? "" : "";
                            string dtStr = item.TryGetProperty("recordDate", out var p7) && p7.TryGetDateTime(out var dt)
                                ? dt.ToLocalTime().ToString("MMM dd, yyyy")
                                : "-";
                            archRows.Add((ck, cl, rid, rc, rt, rd, dtStr));
                        }
                    }
                    RenderArchiveRows();
                }

                cmbCat.SelectedIndexChanged += async (s, e) => await LoadArchiveCenterAsync();
                txtArchSearch.TextChanged += (s, e) => RenderArchiveRows();
                btnArchRefresh.Click += async (s, e) => await LoadArchiveCenterAsync();

                archGrid.CellContentClick += async (s, e) =>
                {
                    if (e.RowIndex < 0 || e.ColumnIndex != archGrid.Columns["ColRestoreArchive"]!.Index) return;
                    var row = archGrid.Rows[e.RowIndex];
                    string catKey = row.Cells["CategoryKey"].Value?.ToString() ?? "";
                    string catLabel = row.Cells["Category"].Value?.ToString() ?? "";
                    int rid = Convert.ToInt32(row.Cells["RecordId"].Value);
                    string title = row.Cells["Title"].Value?.ToString() ?? "";

                    var hostForm = contentPanel.FindForm() ?? owner;
                    var confirm = MessageBox.Show(
                        hostForm,
                        $"Restore '{title}' ({catLabel}) back to active records?",
                        "Confirm Restore",
                        MessageBoxButtons.YesNo,
                        MessageBoxIcon.Question);
                    if (confirm != DialogResult.Yes) return;

                    var (ok, msg) = isSuperAdmin
                        ? await api.RestoreSuperAdminArchivedItemAsync(catKey, rid)
                        : await api.RestoreTenantArchivedItemAsync(catKey, rid);
                    MessageBox.Show(hostForm, msg, ok ? "Record Restored" : "Restore Error", MessageBoxButtons.OK, ok ? MessageBoxIcon.Information : MessageBoxIcon.Error);
                    if (ok) await LoadArchiveCenterAsync();
                };

                var archGridHost = new Panel { Dock = DockStyle.Fill, Padding = new Padding(0, 8, 0, 0), BackColor = UITheme.SurfaceBg };
                archGridHost.Controls.Add(archGrid);
                tabArchive.Controls.Add(archGridHost);
                tabArchive.Controls.Add(archFilterBar);

                tabs.TabPages.Add(tabProfile);
                tabs.TabPages.Add(tabArchive);

                bool archiveLoadedOnce = false;
                tabs.SelectedIndexChanged += async (s, e) =>
                {
                    if (tabs.SelectedTab == tabArchive && !archiveLoadedOnce)
                    {
                        archiveLoadedOnce = true;
                        await LoadArchiveCenterAsync();
                    }
                };

                contentPanel.Controls.Add(tabs);
                contentPanel.Controls.SetChildIndex(tabs, 0);
                contentPanel.Controls.SetChildIndex(topPanel, 1);
            }
            else
            {
                contentPanel.Controls.Add(bodyOuter);
                contentPanel.Controls.SetChildIndex(bodyOuter, 0);
                contentPanel.Controls.SetChildIndex(topPanel, 1);
            }

            return (lblEmail, lblRole, lblStatus, lblId);
        }
    }
}
