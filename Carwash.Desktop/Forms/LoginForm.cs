using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Threading.Tasks;
using System.Windows.Forms;
using Carwash.Desktop.Services;
using Carwash.Desktop.UI;

namespace Carwash.Desktop.Forms
{
    [System.ComponentModel.DesignerCategory("Code")]
    public class LoginForm : Form
    {
        private readonly ApiClient _api;

        // Split-Screen Layout Panels
        private Panel _pnlLeft = null!;
        private Panel _pnlRight = null!;
        private Panel _pnlLeftContent = null!;
        private Panel _pnlFormContainer = null!;

        // Form Controls
        private TextBox _txtEmail = null!;
        private TextBox _txtPassword = null!;
        private Panel _pnlEmailBox = null!;
        private Panel _pnlPasswordBox = null!;
        private CheckBox _chkShowPassword = null!;
        private CheckBox _chkRememberMe = null!;
        private Button _btnSignIn = null!;
        private LinkLabel _lnkForgotPassword = null!;
        private Label _lblStatus = null!;
        private Label _lblCopyright = null!;
        private bool _isAuthenticating = false;

        // Colors per specification
        private static readonly Color DarkBurgundyBg = Color.FromArgb(64, 12, 22);
        private static readonly Color LeftSubtextColor = Color.FromArgb(235, 215, 222);
        private static readonly Color RightOffWhiteBg = Color.FromArgb(250, 248, 245);
        private static readonly Color InputBorderColor = Color.FromArgb(226, 232, 240);
        private static readonly Color InputBorderFocusColor = Color.FromArgb(107, 23, 36);

        public LoginForm(ApiClient api)
        {
            _api = api;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
            InitializeLayout();
        }

        private void InitializeLayout()
        {
            Text = "Mycarwash – Carwash Services CRM";
            AutoScaleMode = AutoScaleMode.None;
            var workArea = Screen.FromPoint(Cursor.Position).WorkingArea;
            int initW = Math.Min(1180, Math.Max(900, workArea.Width - 60));
            int initH = Math.Min(740, Math.Max(580, workArea.Height - 60));
            Size = new Size(initW, initH);
            MinimumSize = new Size(Math.Min(900, workArea.Width - 40), Math.Min(580, workArea.Height - 40));
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.Sizable;
            BackColor = RightOffWhiteBg;

            // ====================================================================
            // 1. LEFT PANEL (~52% width, Dark Burgundy with decorative elements)
            // ====================================================================
            _pnlLeft = new Panel
            {
                BackColor = DarkBurgundyBg,
                Dock = DockStyle.None,
                AutoScroll = true
            };
            _pnlLeft.Paint += PaintLeftPanelBackground;

            _pnlLeftContent = new Panel
            {
                BackColor = Color.Transparent,
                Size = new Size(440, 440)
            };

            // White car icon inside rounded square
            var pnlCarIcon = new Panel
            {
                Size = new Size(54, 54),
                Location = new Point(0, 0),
                BackColor = Color.Transparent
            };
            pnlCarIcon.Paint += PaintCarIcon;
            _pnlLeftContent.Controls.Add(pnlCarIcon);

            // Mycarwash Brand Title
            var lblBrand = new Label
            {
                Text = "Mycarwash",
                Font = new Font("Segoe UI", 21, FontStyle.Bold),
                ForeColor = Color.White,
                Location = new Point(66, 8),
                AutoSize = true,
                BackColor = Color.Transparent,
                UseMnemonic = false
            };
            _pnlLeftContent.Controls.Add(lblBrand);

            // Subtle gold accent divider below brand
            var goldRule = new Panel
            {
                Location = new Point(0, 68),
                Size = new Size(72, 3),
                BackColor = UITheme.GoldAccent
            };
            _pnlLeftContent.Controls.Add(goldRule);

            // Left Heading: "Book a clean car in minutes."
            var lblHeading = new Label
            {
                Text = "Book a clean car\nin minutes.",
                Font = new Font("Segoe UI", 25, FontStyle.Bold),
                ForeColor = Color.White,
                Location = new Point(0, 86),
                AutoSize = true,
                MaximumSize = new Size(430, 0),
                BackColor = Color.Transparent,
                UseMnemonic = false
            };
            _pnlLeftContent.Controls.Add(lblHeading);

            int headingBottom = lblHeading.Top + lblHeading.PreferredSize.Height;

            // Left Description
            var lblDesc = new Label
            {
                Text = "Manage bookings, wash packages and customers for your carwash in one place.",
                Font = new Font("Segoe UI", 11f, FontStyle.Regular),
                ForeColor = LeftSubtextColor,
                Location = new Point(0, headingBottom + 14),
                AutoSize = true,
                MaximumSize = new Size(420, 0),
                BackColor = Color.Transparent,
                UseMnemonic = false
            };
            _pnlLeftContent.Controls.Add(lblDesc);

            // Translucent highlight pills
            string[] highlights =
            {
                "Multi-Tenant Cloud Isolation",
                "VIP Loyalty & CRM Automation",
                "Real-Time Wash Bay Queue"
            };
            int pillY = lblDesc.Top + lblDesc.PreferredSize.Height + 24;
            foreach (var item in highlights)
            {
                var pill = new Panel
                {
                    Location = new Point(0, pillY),
                    Size = new Size(340, 34),
                    BackColor = Color.Transparent
                };
                pill.Paint += (s, e) =>
                {
                    e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                    var r = new Rectangle(0, 0, pill.Width - 1, pill.Height - 1);
                    using var p = GetRoundedRectPath(r, 8);
                    using var br = new SolidBrush(Color.FromArgb(26, 255, 255, 255));
                    using var pen = new Pen(Color.FromArgb(45, 212, 175, 55), 1f);
                    e.Graphics.FillPath(br, p);
                    e.Graphics.DrawPath(pen, p);
                    using var dot = new SolidBrush(UITheme.GoldAccent);
                    e.Graphics.FillEllipse(dot, 14, 13, 8, 8);
                    TextRenderer.DrawText(e.Graphics, item, new Font("Segoe UI", 9.5f, FontStyle.Bold), new Rectangle(32, 0, pill.Width - 40, pill.Height), Color.White, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix);
                };
                _pnlLeftContent.Controls.Add(pill);
                pillY += 42;
            }
            _pnlLeftContent.Height = pillY + 6;

            _pnlLeft.Controls.Add(_pnlLeftContent);

            // Copyright: "© 2026 Mycarwash"
            _lblCopyright = new Label
            {
                Text = "© 2026 Mycarwash",
                Font = new Font("Segoe UI", 9.5f, FontStyle.Regular),
                ForeColor = Color.FromArgb(195, 165, 175),
                Location = new Point(45, 620),
                AutoSize = true,
                BackColor = Color.Transparent,
                UseMnemonic = false
            };
            _pnlLeft.Controls.Add(_lblCopyright);

            // ====================================================================
            // 2. RIGHT PANEL (~48% width, Warm Off-White, Login Controls)
            // ====================================================================
            _pnlRight = new Panel
            {
                BackColor = RightOffWhiteBg,
                Dock = DockStyle.None,
                AutoScroll = true
            };

            _pnlFormContainer = new Panel
            {
                BackColor = Color.Transparent,
                Size = new Size(420, 540)
            };

            int top = 8;

            // Welcome back heading
            var lblWelcome = new Label
            {
                Text = "Welcome back",
                Font = new Font("Segoe UI", 22, FontStyle.Bold),
                ForeColor = UITheme.TextDark,
                Location = new Point(0, top),
                AutoSize = true,
                UseMnemonic = false
            };
            top += lblWelcome.PreferredSize.Height + 6;

            // Subtitle: "Log in to your Mycarwash account."
            var lblSubtitle = new Label
            {
                Text = "Log in to your Mycarwash account.",
                Font = new Font("Segoe UI", 10.5f, FontStyle.Regular),
                ForeColor = UITheme.TextMuted,
                Location = new Point(0, top),
                AutoSize = true,
                UseMnemonic = false
            };
            top += lblSubtitle.PreferredSize.Height + 24;

            // Email Label
            var lblEmail = new Label
            {
                Text = "Email",
                Font = new Font("Segoe UI", 10, FontStyle.Bold),
                ForeColor = Color.FromArgb(51, 65, 85),
                Location = new Point(0, top),
                AutoSize = true,
                UseMnemonic = false
            };
            top += lblEmail.PreferredSize.Height + 6;

            // Email Input Box (Custom Bordered Box)
            _pnlEmailBox = CreateInputPanel();
            _pnlEmailBox.Location = new Point(0, top);
            _pnlEmailBox.Size = new Size(420, 44);

            _txtEmail = new TextBox
            {
                Font = new Font("Segoe UI", 11f, FontStyle.Regular),
                BorderStyle = BorderStyle.None,
                Location = new Point(14, 11),
                Size = new Size(392, 24),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                BackColor = Color.White,
                ForeColor = UITheme.TextDark,
                Text = "admin@carwash.com"
            };
            AttachFocusEvents(_txtEmail, _pnlEmailBox);
            _pnlEmailBox.Controls.Add(_txtEmail);
            top += 56;

            // Password Label
            var lblPassword = new Label
            {
                Text = "Password",
                Font = new Font("Segoe UI", 10, FontStyle.Bold),
                ForeColor = Color.FromArgb(51, 65, 85),
                Location = new Point(0, top),
                AutoSize = true,
                UseMnemonic = false
            };
            top += lblPassword.PreferredSize.Height + 6;

            // Password Input Box
            _pnlPasswordBox = CreateInputPanel();
            _pnlPasswordBox.Location = new Point(0, top);
            _pnlPasswordBox.Size = new Size(420, 44);

            _txtPassword = new TextBox
            {
                Font = new Font("Segoe UI", 11f, FontStyle.Regular),
                BorderStyle = BorderStyle.None,
                PasswordChar = '•',
                Location = new Point(14, 11),
                Size = new Size(392, 24),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                BackColor = Color.White,
                ForeColor = UITheme.TextDark,
                Text = ""
            };
            AttachFocusEvents(_txtPassword, _pnlPasswordBox);
            _pnlPasswordBox.Controls.Add(_txtPassword);
            top += 54;

            // Controls row: Show Password & Keep me logged in & Forgot password
            _chkShowPassword = new CheckBox
            {
                Text = "Show Password",
                Font = new Font("Segoe UI", 9f, FontStyle.Regular),
                ForeColor = Color.FromArgb(71, 85, 105),
                Location = new Point(0, top),
                AutoSize = true,
                Cursor = Cursors.Hand,
                UseMnemonic = false
            };
            _chkShowPassword.CheckedChanged += (s, e) =>
            {
                _txtPassword.PasswordChar = _chkShowPassword.Checked ? '\0' : '•';
            };

            _chkRememberMe = new CheckBox
            {
                Text = "Keep me logged in",
                Font = new Font("Segoe UI", 9f, FontStyle.Regular),
                ForeColor = Color.FromArgb(71, 85, 105),
                AutoSize = true,
                Cursor = Cursors.Hand,
                Checked = true,
                UseMnemonic = false
            };

            _lnkForgotPassword = new LinkLabel
            {
                Text = "Forgot password?",
                Font = new Font("Segoe UI", 9f, FontStyle.Regular),
                LinkColor = UITheme.PrimaryBurgundy,
                ActiveLinkColor = UITheme.AccentRed,
                AutoSize = true,
                Cursor = Cursors.Hand,
                UseMnemonic = false
            };
            _lnkForgotPassword.LinkClicked += (s, e) => ShowForgotPasswordDialog();

            int chkShowW = _chkShowPassword.PreferredSize.Width;
            int chkRemW = _chkRememberMe.PreferredSize.Width;
            int lnkForgotW = _lnkForgotPassword.PreferredSize.Width;
            int formWidth = Math.Max(420, chkShowW + chkRemW + lnkForgotW + 32);

            _pnlFormContainer.Width = formWidth;
            _pnlEmailBox.Width = formWidth;
            _pnlPasswordBox.Width = formWidth;
            _txtEmail.Width = formWidth - 28;
            _txtPassword.Width = formWidth - 28;

            _chkRememberMe.Location = new Point(chkShowW + 14, top);
            _lnkForgotPassword.Location = new Point(formWidth - lnkForgotW, top + 1);
            top += Math.Max(_chkShowPassword.PreferredSize.Height, _lnkForgotPassword.PreferredSize.Height) + 16;

            // Status feedback message
            _lblStatus = new Label
            {
                Text = "",
                Font = new Font("Segoe UI", 9.5f, FontStyle.Regular),
                ForeColor = UITheme.TextMuted,
                Location = new Point(0, top),
                Size = new Size(formWidth, 38),
                TextAlign = ContentAlignment.MiddleCenter,
                UseMnemonic = false
            };
            top += 44;

            // Full-width Burgundy Log in Button
            _btnSignIn = new Button
            {
                Text = "Log in",
                Font = new Font("Segoe UI", 11.5f, FontStyle.Bold),
                BackColor = UITheme.PrimaryBurgundy,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Location = new Point(0, top),
                Size = new Size(formWidth, 48),
                Cursor = Cursors.Hand,
                UseMnemonic = false
            };
            _pnlFormContainer.Height = top + 56;
            _btnSignIn.FlatAppearance.BorderSize = 0;
            _btnSignIn.MouseEnter += (s, e) =>
            {
                if (!_isAuthenticating) _btnSignIn.BackColor = UITheme.AccentRed;
            };
            _btnSignIn.MouseLeave += (s, e) =>
            {
                if (!_isAuthenticating) _btnSignIn.BackColor = UITheme.PrimaryBurgundy;
            };
            _btnSignIn.Click += async (s, e) => await HandleSignInAsync();

            _pnlFormContainer.Controls.AddRange(new Control[]
            {
                lblWelcome,
                lblSubtitle,
                lblEmail,
                _pnlEmailBox,
                lblPassword,
                _pnlPasswordBox,
                _chkShowPassword,
                _chkRememberMe,
                _lnkForgotPassword,
                _lblStatus,
                _btnSignIn
            });

            _pnlRight.Controls.Add(_pnlFormContainer);

            Controls.Add(_pnlLeft);
            Controls.Add(_pnlRight);
            AcceptButton = _btnSignIn;

            Resize += (s, e) => PerformSplitLayout();
            Load += async (s, e) =>
            {
                PerformSplitLayout();
                await CheckApiStatusAsync();
            };
        }

        private Panel CreateInputPanel()
        {
            var pnl = new Panel
            {
                BackColor = Color.White
            };
            pnl.Paint += (s, e) =>
            {
                var borderCol = pnl.Tag as Color? ?? InputBorderColor;
                using var pen = new Pen(borderCol, 1.5f);
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                var rect = new Rectangle(0, 0, pnl.Width - 1, pnl.Height - 1);
                using var path = GetRoundedRectPath(rect, 6);
                e.Graphics.DrawPath(pen, path);
            };
            return pnl;
        }

        private void AttachFocusEvents(TextBox txt, Panel parentPanel)
        {
            txt.GotFocus += (s, e) =>
            {
                parentPanel.Tag = InputBorderFocusColor;
                parentPanel.Invalidate();
            };
            txt.LostFocus += (s, e) =>
            {
                parentPanel.Tag = InputBorderColor;
                parentPanel.Invalidate();
            };
        }

        private static GraphicsPath GetRoundedRectPath(Rectangle rect, int radius)
        {
            var path = new GraphicsPath();
            int diameter = radius * 2;
            path.AddArc(rect.X, rect.Y, diameter, diameter, 180, 90);
            path.AddArc(rect.Right - diameter, rect.Y, diameter, diameter, 270, 90);
            path.AddArc(rect.Right - diameter, rect.Bottom - diameter, diameter, diameter, 0, 90);
            path.AddArc(rect.X, rect.Bottom - diameter, diameter, diameter, 90, 90);
            path.CloseFigure();
            return path;
        }

        private void PaintLeftPanelBackground(object? sender, PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            int w = _pnlLeft.Width;
            int h = _pnlLeft.Height;

            // Subtle decorative circles with low opacity
            using (var brush1 = new SolidBrush(Color.FromArgb(8, 255, 255, 255)))
            {
                g.FillEllipse(brush1, w - 160, -80, 360, 360);
            }

            using (var pen1 = new Pen(Color.FromArgb(14, 255, 255, 255), 1.5f))
            {
                g.DrawEllipse(pen1, w - 160, -80, 360, 360);
                g.DrawEllipse(pen1, w - 240, -140, 520, 520);
                g.DrawEllipse(pen1, -120, h - 340, 480, 480);
            }

            using (var brush2 = new SolidBrush(Color.FromArgb(10, 212, 175, 55))) // soft gold glow
            {
                g.FillEllipse(brush2, w - 180, h - 260, 320, 320);
            }

            using (var pen2 = new Pen(Color.FromArgb(18, 212, 175, 55), 1.2f))
            {
                g.DrawEllipse(pen2, w - 180, h - 260, 320, 320);
            }
        }

        private void PaintCarIcon(object? sender, PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            // Rounded Square Container
            var rect = new Rectangle(0, 0, 53, 53);
            using var path = GetRoundedRectPath(rect, 12);
            using var fillBrush = new SolidBrush(Color.FromArgb(45, 255, 255, 255));
            using var borderPen = new Pen(Color.FromArgb(70, 255, 255, 255), 1.2f);
            g.FillPath(fillBrush, path);
            g.DrawPath(borderPen, path);

            // Crisp White Vector Car Glyph
            using var carPen = new Pen(Color.White, 2f)
            {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round,
                LineJoin = LineJoin.Round
            };
            using var carBrush = new SolidBrush(Color.White);

            // Car Cabin Roof & Windshield
            var cabin = new GraphicsPath();
            cabin.AddLine(16, 26, 20, 18);
            cabin.AddLine(20, 18, 33, 18);
            cabin.AddLine(33, 18, 38, 26);
            g.DrawPath(carPen, cabin);

            // Car Body Lower Shell
            var body = new GraphicsPath();
            body.AddArc(11, 26, 6, 6, 180, 90);
            body.AddLine(14, 26, 40, 26);
            body.AddArc(38, 26, 6, 6, 270, 90);
            body.AddLine(44, 32, 11, 32);
            body.CloseFigure();
            g.FillPath(carBrush, body);

            // Wheels
            g.FillEllipse(carBrush, 16, 30, 7, 7);
            g.FillEllipse(carBrush, 32, 30, 7, 7);

            // Hubcaps
            using var darkDot = new SolidBrush(DarkBurgundyBg);
            g.FillEllipse(darkDot, 18, 32, 3, 3);
            g.FillEllipse(darkDot, 34, 32, 3, 3);
        }

        private void PerformSplitLayout()
        {
            int totalWidth = ClientSize.Width;
            int totalHeight = ClientSize.Height;
            if (totalWidth <= 0 || totalHeight <= 0) return;

            // 50%–52% Left, rest Right
            int leftWidth = (int)(totalWidth * 0.50);
            int rightWidth = totalWidth - leftWidth;

            _pnlLeft.SetBounds(0, 0, leftWidth, totalHeight);
            _pnlRight.SetBounds(leftWidth, 0, rightWidth, totalHeight);

            // Center Left Content vertically & horizontally within available width
            int leftPad = Math.Max(24, (leftWidth - _pnlLeftContent.Width) / 2);
            int leftContentTop = Math.Max(24, (totalHeight - _pnlLeftContent.Height - 40) / 2);
            _pnlLeftContent.Location = new Point(leftPad, leftContentTop);

            // Copyright pinned at bottom of left panel
            _lblCopyright.Location = new Point(leftPad, Math.Max(_pnlLeftContent.Bottom + 16, totalHeight - 40));

            // Fit form width smoothly to available right panel width
            int minControlsW = _chkShowPassword.Width + _chkRememberMe.Width + _lnkForgotPassword.Width + 28;
            int targetFormW = Math.Max(340, Math.Min(Math.Max(420, minControlsW), rightWidth - 48));
            if (_pnlFormContainer.Width != targetFormW)
            {
                _pnlFormContainer.Width = targetFormW;
                _pnlEmailBox.Width = targetFormW;
                _pnlPasswordBox.Width = targetFormW;
                _lblStatus.Width = targetFormW;
                _btnSignIn.Width = targetFormW;
            }
            _chkRememberMe.Location = new Point(_chkShowPassword.Width + 12, _chkShowPassword.Top);
            _lnkForgotPassword.Location = new Point(Math.Max(_chkRememberMe.Right + 10, targetFormW - _lnkForgotPassword.Width), _chkShowPassword.Top + 1);

            // Center Right Form container vertically & horizontally
            int formTop = Math.Max(20, (totalHeight - _pnlFormContainer.Height) / 2);
            int formLeft = Math.Max(20, (rightWidth - _pnlFormContainer.Width) / 2);
            _pnlFormContainer.Location = new Point(formLeft, formTop);
        }

        private async Task CheckApiStatusAsync()
        {
            SetStateReady();
            SetStatusMessage("Starting integrated API & connecting to server...", UITheme.TextMuted);
            var running = await _api.EnsureApiRunningAsync();
            if (_isAuthenticating) return;
            if (running)
            {
                SetStatusMessage("● System Online — API & Database Server Connected", UITheme.SuccessGreen);
            }
            else
            {
                SetStateServerUnavailable();
            }
        }

        private async Task HandleSignInAsync()
        {
            if (_isAuthenticating) return;

            var email = _txtEmail.Text.Trim();
            var password = _txtPassword.Text;

            if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
            {
                SetStatusMessage("Please enter both your email address and password.", UITheme.DangerRed);
                return;
            }

            SetStateAuthenticating();

            var (success, message, role, mustChangePassword) = await _api.LoginAsync(email, password);

            if (!success)
            {
                if (message.Contains("temporarily locked", StringComparison.OrdinalIgnoreCase))
                {
                    SetStateAccountLocked();
                }
                else if (message.Contains("disabled", StringComparison.OrdinalIgnoreCase) ||
                         message.Contains("restricted", StringComparison.OrdinalIgnoreCase))
                {
                    SetStateAccountDisabled();
                }
                else if (message.Contains("unavailable", StringComparison.OrdinalIgnoreCase) ||
                         message.Contains("connection", StringComparison.OrdinalIgnoreCase))
                {
                    SetStateServerUnavailable();
                }
                else
                {
                    SetStateInvalidCredentials();
                }
                return;
            }

            SetStateLoginSuccessful();
            await Task.Delay(350);

            // Automatic Role-Based Routing
            if (role.Equals("SuperAdmin", StringComparison.OrdinalIgnoreCase))
            {
                if (mustChangePassword)
                {
                    bool changed = await PromptPasswordChangeOnFirstLoginAsync(password);
                    if (!changed)
                    {
                        await _api.LogoutAsync();
                        SetStateReady();
                        SetStatusMessage("Initial password change is required to access Super Admin.", UITheme.WarningAmber);
                        return;
                    }
                }

                Hide();
                var superAdminDashboard = new SuperAdminDashboardForm(_api);
                superAdminDashboard.FormClosed += (s, e) =>
                {
                    _txtPassword.Clear();
                    SetStateReady();
                    Show();
                };
                superAdminDashboard.Show();
            }
            else if (role.Equals("TenantAdmin", StringComparison.OrdinalIgnoreCase) || role.Equals("Admin", StringComparison.OrdinalIgnoreCase))
            {
                Hide();
                var tenantAdminDashboard = new TenantAdminDashboardForm(_api);
                tenantAdminDashboard.FormClosed += (s, e) =>
                {
                    _txtPassword.Clear();
                    SetStateReady();
                    Show();
                };
                tenantAdminDashboard.Show();
            }
            else if (role.Equals("Manager", StringComparison.OrdinalIgnoreCase))
            {
                Hide();
                var managerDashboard = new ManagerDashboardForm(_api);
                managerDashboard.FormClosed += (s, e) =>
                {
                    _txtPassword.Clear();
                    SetStateReady();
                    Show();
                };
                managerDashboard.Show();
            }
            else if (role.Equals("Staff", StringComparison.OrdinalIgnoreCase))
            {
                Hide();
                var staffDashboard = new StaffDashboardForm(_api);
                staffDashboard.FormClosed += (s, e) =>
                {
                    _txtPassword.Clear();
                    SetStateReady();
                    Show();
                };
                staffDashboard.Show();
            }
            else
            {
                MessageBox.Show(
                    this,
                    $"Authentication verified for role: {role}.",
                    "Access Verified",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);

                SetStateReady();
            }
        }

        private async Task<bool> PromptPasswordChangeOnFirstLoginAsync(string currentPassword)
        {
            var tcs = new TaskCompletionSource<bool>();

            using var dlg = new Form
            {
                Text = "Security Update Required - Initial Super Admin Login",
                Size = new Size(500, 420),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = UITheme.LightBg
            };

            var pnl = new Panel
            {
                Size = new Size(440, 350),
                Location = new Point(22, 15),
                BackColor = UITheme.CardBg
            };
            pnl.Paint += (s, e) => ControlPaint.DrawBorder(e.Graphics, pnl.ClientRectangle, UITheme.BorderColor, ButtonBorderStyle.Solid);

            var lblHeader = new Label
            {
                Text = "First-Time Login Security Setup",
                Font = UITheme.SubHeaderFont,
                ForeColor = UITheme.PrimaryBurgundy,
                Location = new Point(20, 15),
                AutoSize = true
            };

            var lblNotice = new Label
            {
                Text = "You have signed in using your temporary password.\nFor system security, you must set your permanent password before accessing the Super Admin Dashboard.",
                Font = UITheme.SmallFont,
                ForeColor = UITheme.TextMuted,
                Location = new Point(20, 45),
                Size = new Size(400, 40)
            };

            var lblNew = new Label
            {
                Text = "New Password (min 8 chars, uppercase, lowercase, digit, symbol):",
                Font = UITheme.BoldSmallFont,
                Location = new Point(20, 95),
                AutoSize = true
            };

            var txtNew = new TextBox
            {
                Location = new Point(20, 120),
                Size = new Size(400, 26),
                Font = UITheme.BodyFont,
                PasswordChar = '•'
            };

            var lblConfirm = new Label
            {
                Text = "Confirm New Password:",
                Font = UITheme.BoldSmallFont,
                Location = new Point(20, 160),
                AutoSize = true
            };

            var txtConfirm = new TextBox
            {
                Location = new Point(20, 185),
                Size = new Size(400, 26),
                Font = UITheme.BodyFont,
                PasswordChar = '•'
            };

            var lblError = new Label
            {
                Text = "",
                Font = UITheme.SmallFont,
                ForeColor = UITheme.DangerRed,
                Location = new Point(20, 220),
                Size = new Size(400, 30)
            };

            var btnSubmit = new Button
            {
                Text = "Set Permanent Password & Continue",
                Location = new Point(20, 260),
                Size = new Size(400, 44),
                BackColor = UITheme.PrimaryBurgundy,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = UITheme.BoldBodyFont,
                Cursor = Cursors.Hand
            };
            btnSubmit.FlatAppearance.BorderSize = 0;

            btnSubmit.Click += async (s, e) =>
            {
                var newPass = txtNew.Text;
                var confPass = txtConfirm.Text;

                if (string.IsNullOrWhiteSpace(newPass) || newPass.Length < 8)
                {
                    lblError.Text = "New password must be at least 8 characters long.";
                    return;
                }

                if (newPass != confPass)
                {
                    lblError.Text = "New password and confirmation do not match.";
                    return;
                }

                btnSubmit.Enabled = false;
                btnSubmit.Text = "Updating Security Password...";

                var (ok, errMsg) = await _api.ChangePasswordAsync(currentPassword, newPass);
                if (ok)
                {
                    MessageBox.Show(dlg, "Your permanent password has been successfully established!", "Password Updated", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    dlg.DialogResult = DialogResult.OK;
                    dlg.Close();
                    tcs.TrySetResult(true);
                }
                else
                {
                    btnSubmit.Enabled = true;
                    btnSubmit.Text = "Set Permanent Password & Continue";
                    lblError.Text = errMsg.Length > 120 ? errMsg.Substring(0, 120) : errMsg;
                }
            };

            dlg.FormClosed += (s, e) =>
            {
                if (!tcs.Task.IsCompleted)
                {
                    tcs.TrySetResult(false);
                }
            };

            pnl.Controls.AddRange(new Control[]
            {
                lblHeader, lblNotice,
                lblNew, txtNew,
                lblConfirm, txtConfirm,
                lblError, btnSubmit
            });
            dlg.Controls.Add(pnl);

            UIComponents.ShowScaledDialog(dlg, this);
            return await tcs.Task;
        }

        // ==========================================
        // Visual Login State Handlers
        // ==========================================

        private void SetStateReady()
        {
            _isAuthenticating = false;
            _btnSignIn.Enabled = true;
            _btnSignIn.Text = "Log in";
            _btnSignIn.BackColor = UITheme.PrimaryBurgundy;
            _txtEmail.Enabled = true;
            _txtPassword.Enabled = true;
            _lblStatus.Text = "";
        }

        private void SetStateAuthenticating()
        {
            _isAuthenticating = true;
            _btnSignIn.Enabled = false;
            _btnSignIn.Text = "Logging in...";
            _btnSignIn.BackColor = UITheme.DarkBurgundy;
            _txtEmail.Enabled = false;
            _txtPassword.Enabled = false;
            SetStatusMessage("Verifying platform credentials with secure server...", UITheme.TextMuted);
        }

        private void SetStateLoginSuccessful()
        {
            _btnSignIn.BackColor = UITheme.SuccessGreen;
            _btnSignIn.Text = "Login Verified";
            SetStatusMessage("Authentication successful. Opening dashboard...", UITheme.SuccessGreen);
        }

        private void SetStateInvalidCredentials()
        {
            SetStateReady();
            SetStatusMessage("Invalid email address or password.", UITheme.DangerRed);
            _txtPassword.SelectAll();
            _txtPassword.Focus();
        }

        private void SetStateAccountDisabled()
        {
            SetStateReady();
            SetStatusMessage("Account is disabled. Please contact system administrator.", UITheme.DangerRed);
        }

        private void SetStateAccountLocked()
        {
            SetStateReady();
            SetStatusMessage("Account is temporarily locked due to failed attempts. Please try again later.", UITheme.DangerRed);
        }

        private void SetStateServerUnavailable()
        {
            SetStateReady();
            SetStatusMessage("Server is currently connecting. Please ensure the backend API is running.", UITheme.WarningAmber);
        }

        private void SetStatusMessage(string message, Color color)
        {
            _lblStatus.Text = message;
            _lblStatus.ForeColor = color;
        }

        private void ShowForgotPasswordDialog()
        {
            MessageBox.Show(
                this,
                "For platform security, Super Admin and Tenant password resets must be authorized through the secure system administrator procedure or by submitting a ticket to support@carwashcrm.com.",
                "Password Recovery Information",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
        }
    }
}
