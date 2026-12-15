using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Carwash.Desktop.Models;
using Carwash.Desktop.Services;
using Carwash.Desktop.UI;

namespace Carwash.Desktop.Forms.Subscriptions
{
    public class PlanConfigForm : Form
    {
        private readonly ApiClient _api;
        private readonly SubscriptionPlanDto? _existingPlan;

        private TextBox _txtName = null!;
        private TextBox _txtCode = null!;
        private TextBox _txtDescription = null!;
        private NumericUpDown _numPriceMonthly = null!;
        private NumericUpDown _numPriceYearly = null!;
        private ComboBox _cmbDuration = null!;
        private NumericUpDown _numMaxBranches = null!;
        private CheckBox _chkAllowsBranches = null!;
        private CheckedListBox _clbModules = null!;
        private CheckedListBox _clbEntitlements = null!;
        private CheckBox _chkIsActive = null!;
        private Button _btnSave = null!;
        private Button _btnCancel = null!;

        private static readonly string[] StandardModules = new[]
        {
            "Dashboard",
            "Bookings & Wash Queue",
            "Service Packages",
            "Customer Records",
            "Customer Feedback",
            "Team & Staff",
            "Manage Leads",
            "Activities & Follow-ups",
            "Promotion Offers",
            "Customer Referrals",
            "Business Intelligence"
        };

        private static readonly string[] StandardEntitlements = new[]
        {
            "1 Branch Maximum",
            "Up to 3 Operational Branches",
            "Single Terminal Station",
            "Multi-Terminal Stations",
            "Standard Email Support",
            "Priority Support",
            "24/7 Dedicated Support",
            "Automated Daily Backups",
            "Enterprise Audit Retention"
        };

        public PlanConfigForm(ApiClient api, SubscriptionPlanDto? existingPlan = null)
        {
            _api = api;
            _existingPlan = existingPlan;
            InitializeComponent();
        }

        private void InitializeComponent()
        {
            Text = _existingPlan == null ? "Create Subscription Plan" : $"Edit Plan – {_existingPlan.Name}";
            Size = new Size(680, 700);
            MinimumSize = new Size(640, 520);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.Sizable;
            MaximizeBox = true;
            MinimizeBox = false;
            BackColor = UITheme.CardBg;

            var pnlTop = new Panel { Dock = DockStyle.Top, Height = 64, BackColor = UITheme.PrimaryBurgundy, Padding = new Padding(20, 12, 20, 12) };
            pnlTop.Controls.Add(new Panel { Dock = DockStyle.Bottom, Height = 2, BackColor = UITheme.GoldAccent });
            var lblTitle = new Label
            {
                Text = _existingPlan == null ? "New Subscription Plan Configuration" : "Edit Plan & Entitlements",
                Font = UITheme.HeaderFont,
                ForeColor = Color.White,
                AutoSize = true,
                Location = new Point(20, 14)
            };
            pnlTop.Controls.Add(lblTitle);

            var pnlBottom = new Panel { Dock = DockStyle.Bottom, Height = 58, BackColor = Color.White, Padding = new Padding(20, 10, 20, 10) };
            pnlBottom.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 1, BackColor = UITheme.SoftBorder });

            var pnlBody = new Panel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                Padding = new Padding(24, 16, 24, 16)
            };

            int y = 10;

            // Plan Name & Code
            var lblName = new Label { Text = "Plan Name *", Font = UITheme.BoldSmallFont, Location = new Point(20, y), AutoSize = true };
            _txtName = new TextBox { Location = new Point(20, y + 20), Size = new Size(300, 26), Font = UITheme.BodyFont };

            var lblCode = new Label { Text = "Plan Code (BASIC, PLATINUM, GOLD) *", Font = UITheme.BoldSmallFont, Location = new Point(340, y), AutoSize = true };
            _txtCode = new TextBox { Location = new Point(340, y + 20), Size = new Size(270, 26), Font = UITheme.BodyFont, CharacterCasing = CharacterCasing.Upper };
            if (_existingPlan != null) _txtCode.ReadOnly = true;

            pnlBody.Controls.AddRange(new Control[] { lblName, _txtName, lblCode, _txtCode });
            y += 56;

            // Description
            var lblDesc = new Label { Text = "Description *", Font = UITheme.BoldSmallFont, Location = new Point(20, y), AutoSize = true };
            _txtDescription = new TextBox { Location = new Point(20, y + 20), Size = new Size(590, 48), Multiline = true, Font = UITheme.BodyFont };
            pnlBody.Controls.AddRange(new Control[] { lblDesc, _txtDescription });
            y += 76;

            // Monthly & Yearly Prices
            var lblPriceM = new Label { Text = "Price Monthly (PHP ₱) *", Font = UITheme.BoldSmallFont, Location = new Point(20, y), AutoSize = true };
            _numPriceMonthly = new NumericUpDown { Location = new Point(20, y + 20), Size = new Size(185, 26), Minimum = 0, Maximum = 1000000, DecimalPlaces = 2, Font = UITheme.BodyFont };

            var lblPriceY = new Label { Text = "Price Yearly (PHP ₱) *", Font = UITheme.BoldSmallFont, Location = new Point(220, y), AutoSize = true };
            _numPriceYearly = new NumericUpDown { Location = new Point(220, y + 20), Size = new Size(185, 26), Minimum = 0, Maximum = 10000000, DecimalPlaces = 2, Font = UITheme.BodyFont };

            var lblDur = new Label { Text = "Default Duration *", Font = UITheme.BoldSmallFont, Location = new Point(420, y), AutoSize = true };
            _cmbDuration = new ComboBox { Location = new Point(420, y + 20), Size = new Size(190, 26), DropDownStyle = ComboBoxStyle.DropDownList, Font = UITheme.BodyFont };
            _cmbDuration.Items.AddRange(new object[] { "Monthly (30 Days)", "Yearly (365 Days)", "Flexible / Configurable" });
            _cmbDuration.SelectedIndex = 0;

            pnlBody.Controls.AddRange(new Control[] { lblPriceM, _numPriceMonthly, lblPriceY, _numPriceYearly, lblDur, _cmbDuration });
            y += 56;

            // Max Branches & Multi-Branch Check
            var lblBranches = new Label { Text = "Branch Limit (Max Branches) *", Font = UITheme.BoldSmallFont, Location = new Point(20, y), AutoSize = true };
            _numMaxBranches = new NumericUpDown { Location = new Point(20, y + 20), Size = new Size(185, 26), Minimum = 1, Maximum = 50, Value = 1, Font = UITheme.BodyFont };

            _chkAllowsBranches = new CheckBox
            {
                Text = "Allows Multi-Branch Management & Sync",
                Font = UITheme.BoldSmallFont,
                Location = new Point(225, y + 20),
                AutoSize = true,
                UseMnemonic = false
            };

            _chkIsActive = new CheckBox
            {
                Text = "Plan Status: Active",
                Font = UITheme.BoldSmallFont,
                ForeColor = UITheme.SuccessGreen,
                Location = new Point(480, y + 20),
                AutoSize = true,
                Checked = true
            };

            pnlBody.Controls.AddRange(new Control[] { lblBranches, _numMaxBranches, _chkAllowsBranches, _chkIsActive });
            y += 56;

            // Included Modules Checklist
            var lblModules = new Label { Text = "Included Modules (Configurable Entitlements):", Font = UITheme.BoldSmallFont, Location = new Point(20, y), AutoSize = true };
            _clbModules = new CheckedListBox
            {
                Location = new Point(20, y + 20),
                Size = new Size(285, 130),
                CheckOnClick = true,
                Font = UITheme.SmallFont
            };
            foreach (var m in StandardModules) _clbModules.Items.Add(m);

            // Other Configurable Entitlements
            var lblEntitlements = new Label { Text = "Other Configurable Entitlements:", Font = UITheme.BoldSmallFont, Location = new Point(325, y), AutoSize = true };
            _clbEntitlements = new CheckedListBox
            {
                Location = new Point(325, y + 20),
                Size = new Size(285, 130),
                CheckOnClick = true,
                Font = UITheme.SmallFont
            };
            foreach (var ent in StandardEntitlements) _clbEntitlements.Items.Add(ent);

            pnlBody.Controls.AddRange(new Control[] { lblModules, _clbModules, lblEntitlements, _clbEntitlements });
            y += 160;

            // Pinned Bottom Action Buttons
            _btnSave = UIComponents.CreateRoundedButton("Save Plan Configuration", UITheme.PrimaryBurgundy, Color.White, 195, 36);
            _btnSave.Location = new Point(24, 11);
            _btnSave.Click += async (s, e) => await SavePlanAsync();

            _btnCancel = UIComponents.CreateRoundedButton("Cancel", UITheme.TextMuted, Color.White, 100, 36);
            _btnCancel.Location = new Point(229, 11);
            _btnCancel.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };

            pnlBottom.Controls.AddRange(new Control[] { _btnSave, _btnCancel });
            pnlBody.AutoScrollMinSize = new Size(620, y + 20);

            Controls.Add(pnlBody);
            Controls.Add(pnlBottom);
            Controls.Add(pnlTop);
            Controls.SetChildIndex(pnlBody, 0);
            Controls.SetChildIndex(pnlBottom, 1);
            Controls.SetChildIndex(pnlTop, 2);

            // Pre-fill existing
            if (_existingPlan != null)
            {
                _txtName.Text = _existingPlan.Name;
                _txtCode.Text = _existingPlan.Code;
                _txtDescription.Text = _existingPlan.Description;
                _numPriceMonthly.Value = Math.Clamp(_existingPlan.PriceMonthly, _numPriceMonthly.Minimum, _numPriceMonthly.Maximum);
                _numPriceYearly.Value = Math.Clamp(_existingPlan.PriceYearly, _numPriceYearly.Minimum, _numPriceYearly.Maximum);
                _numMaxBranches.Value = Math.Clamp(Math.Max(1, _existingPlan.MaxBranches), _numMaxBranches.Minimum, _numMaxBranches.Maximum);
                _chkAllowsBranches.Checked = _existingPlan.AllowsBranchManagement;
                _chkIsActive.Checked = _existingPlan.IsActive;

                for (int i = 0; i < _clbModules.Items.Count; i++)
                {
                    var item = _clbModules.Items[i]?.ToString() ?? "";
                    if (_existingPlan.IncludedModules.Any(m => m.Equals(item, StringComparison.OrdinalIgnoreCase)))
                    {
                        _clbModules.SetItemChecked(i, true);
                    }
                }

                for (int i = 0; i < _clbEntitlements.Items.Count; i++)
                {
                    var item = _clbEntitlements.Items[i]?.ToString() ?? "";
                    if (_existingPlan.ConfigurableEntitlements.Any(ent => ent.Equals(item, StringComparison.OrdinalIgnoreCase)))
                    {
                        _clbEntitlements.SetItemChecked(i, true);
                    }
                }
            }
        }

        private async System.Threading.Tasks.Task SavePlanAsync()
        {
            var name = _txtName.Text.Trim();
            var code = _txtCode.Text.Trim().ToUpper();
            var desc = _txtDescription.Text.Trim();

            if (string.IsNullOrWhiteSpace(name))
            {
                MessageBox.Show(this, "Plan name is required.", "Validation Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (string.IsNullOrWhiteSpace(code))
            {
                MessageBox.Show(this, "Plan code is required.", "Validation Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            var selectedModules = new List<string>();
            foreach (var item in _clbModules.CheckedItems)
            {
                if (item != null) selectedModules.Add(item.ToString()!);
            }

            var selectedEntitlements = new List<string>();
            foreach (var item in _clbEntitlements.CheckedItems)
            {
                if (item != null) selectedEntitlements.Add(item.ToString()!);
            }

            _btnSave.Enabled = false;
            try
            {
                if (_existingPlan == null)
                {
                    var dto = new
                    {
                        name,
                        code,
                        description = desc,
                        priceMonthly = _numPriceMonthly.Value,
                        priceYearly = _numPriceYearly.Value,
                        duration = _cmbDuration.SelectedItem?.ToString() ?? "Monthly",
                        maxBranches = (int)_numMaxBranches.Value,
                        allowsBranchManagement = _chkAllowsBranches.Checked,
                        includedModules = selectedModules,
                        configurableEntitlements = selectedEntitlements,
                        isActive = _chkIsActive.Checked
                    };

                    var (success, msg) = await _api.CreateSubscriptionPlanAsync(dto);
                    if (!success)
                    {
                        MessageBox.Show(this, $"Failed to create plan: {msg}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                        return;
                    }
                }
                else
                {
                    var dto = new
                    {
                        name,
                        description = desc,
                        priceMonthly = _numPriceMonthly.Value,
                        priceYearly = _numPriceYearly.Value,
                        duration = _cmbDuration.SelectedItem?.ToString() ?? "Monthly",
                        maxBranches = (int)_numMaxBranches.Value,
                        allowsBranchManagement = _chkAllowsBranches.Checked,
                        includedModules = selectedModules,
                        configurableEntitlements = selectedEntitlements,
                        isActive = _chkIsActive.Checked
                    };

                    var (success, msg) = await _api.UpdateSubscriptionPlanAsync(_existingPlan.Id, dto);
                    if (!success)
                    {
                        MessageBox.Show(this, $"Failed to update plan: {msg}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                        return;
                    }
                }

                DialogResult = DialogResult.OK;
                Close();
            }
            finally
            {
                _btnSave.Enabled = true;
            }
        }
    }
}
