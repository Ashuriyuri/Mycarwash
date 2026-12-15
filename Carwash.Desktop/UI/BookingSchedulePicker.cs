using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows.Forms;
using Carwash.Desktop.Services;

namespace Carwash.Desktop.UI
{
    /// <summary>
    /// Interactive month calendar + 15-minute slot picker (8:00 AM – 6:00 PM) backed by
    /// GET /api/tenant/bookings/availability. Marks past dates/times disabled and
    /// unavailable slots & fully booked dates in red.
    /// </summary>
    [System.ComponentModel.DesignerCategory("Code")]
    public class BookingSchedulePicker : UserControl
    {
        private sealed class DayInfo
        {
            public DateTime Date { get; set; }
            public bool IsPast { get; set; }
            public bool IsFullyBooked { get; set; }
            public int AvailableSlotCount { get; set; }
        }

        private sealed class SlotInfo
        {
            public int Index { get; set; }
            public TimeSpan StartTime { get; set; }
            public string Label { get; set; } = string.Empty;
            public bool IsPast { get; set; }
            public bool IsBeyondClosing { get; set; }
            public bool IsAvailable { get; set; }
            public int AvailableStaffCount { get; set; }
            public List<int> AvailableStaffIds { get; set; } = new();
            public bool IsSingleSlotFree { get; set; }
            public List<int> SingleSlotFreeStaffIds { get; set; } = new();
        }

        private static readonly Font _calHeaderFont = new("Segoe UI", 9f, FontStyle.Bold);
        private static readonly Font _dayFont = new("Segoe UI", 8.5f, FontStyle.Regular);
        private static readonly Font _dayBoldFont = new("Segoe UI", 8.5f, FontStyle.Bold);
        private static readonly Font _slotFont = new("Segoe UI", 8.5f, FontStyle.Bold);
        private static readonly Font _legendFont = new("Segoe UI", 8f, FontStyle.Bold);

        private readonly ApiClient _api;
        private readonly ToolTip _tip = new();

        private readonly Label _lblMonth;
        private readonly Button _btnPrevMonth;
        private readonly Button _btnNextMonth;
        private readonly Button[] _dayButtons = new Button[42];

        private readonly ComboBox _cmbStartTime;
        private readonly ComboBox _cmbEndTime;
        private readonly Button _btnModeFixed;
        private readonly Button _btnModeCustom;
        private readonly Panel _pnlCustomTime;
        private readonly DateTimePicker _dtpCustomStart;
        private readonly DateTimePicker _dtpCustomEnd;
        private readonly Label _lblCustomHint;
        private readonly Label _lblStartTitle;
        private readonly Label _lblEndTitle;
        private readonly Label _lblSummary;
        private readonly Panel _pnlSlots;
        private readonly List<Button> _slotButtons = new();
        private bool _isCustomTimeMode;
        private bool _suppressCustomTimeEvents;
        private readonly List<int> _allActiveStaffIds = new();

        private DateTime _todayLocal = DateTime.Today;
        private DateTime _selectedDate = DateTime.Today;
        private DateTime _displayMonth = new(DateTime.Today.Year, DateTime.Today.Month, 1);

        private int _minDurationMinutes = 30;
        private int _selectedDurationMinutes = 30;
        private const int MaxExtraBufferMinutes = 30;
        private int? _staffFilterEmployeeId;
        private int? _excludeBookingId;
        private int _selectedStartSlotIndex = -1;
        private bool _isLoading;
        private bool _suppressTimeDropdownEvents;
        private int _fetchVersion;

        private readonly Dictionary<DateTime, DayInfo> _monthDays = new();
        private readonly List<SlotInfo> _slots = new();

        public event Action? SelectionChanged;

        public DateTime? SelectedStartLocal
        {
            get
            {
                if (_isCustomTimeMode)
                {
                    DateTime start = DateTime.SpecifyKind(_selectedDate.Date.Add(_dtpCustomStart.Value.TimeOfDay), DateTimeKind.Local);
                    DateTime end = DateTime.SpecifyKind(_selectedDate.Date.Add(_dtpCustomEnd.Value.TimeOfDay), DateTimeKind.Local);
                    if (end <= start) return null;
                    if (start < DateTime.Now.AddMinutes(-1)) return null;
                    if (start.TimeOfDay < TimeSpan.FromHours(6) || end.TimeOfDay > TimeSpan.FromHours(23)) return null;
                    return start;
                }
                if (_selectedStartSlotIndex < 0 || _selectedStartSlotIndex >= _slots.Count) return null;
                var slot = _slots[_selectedStartSlotIndex];
                if (!IsCurrentSpanValid()) return null;
                return DateTime.SpecifyKind(_selectedDate.Date.Add(slot.StartTime), DateTimeKind.Local);
            }
        }

        public int SelectedDurationMinutes
        {
            get
            {
                if (_isCustomTimeMode)
                {
                    int mins = (int)Math.Round((_dtpCustomEnd.Value.TimeOfDay - _dtpCustomStart.Value.TimeOfDay).TotalMinutes);
                    return Math.Clamp(mins, 5, 480);
                }
                return _selectedDurationMinutes;
            }
        }

        public IReadOnlyList<int> AvailableStaffIds
        {
            get
            {
                if (_isCustomTimeMode)
                {
                    if (_staffFilterEmployeeId.HasValue && _staffFilterEmployeeId.Value > 0)
                        return new[] { _staffFilterEmployeeId.Value };
                    if (_allActiveStaffIds.Count > 0) return _allActiveStaffIds;
                    return new[] { 1 };
                }
                if (_selectedStartSlotIndex < 0 || _selectedStartSlotIndex >= _slots.Count)
                    return Array.Empty<int>();
                return ComputeContinuousFreeStaff(_selectedStartSlotIndex, SlotCountNeeded);
            }
        }

        public bool HasValidSelection => SelectedStartLocal.HasValue && (_isCustomTimeMode || AvailableStaffIds.Count > 0);

        private int SlotCountNeeded => Math.Max(1, _selectedDurationMinutes / 15);

        public BookingSchedulePicker(ApiClient api, int initialMinDurationMinutes = 30, int? excludeBookingId = null, int width = 540)
        {
            _api = api;
            _minDurationMinutes = NormalizeMinutes(initialMinDurationMinutes);
            _selectedDurationMinutes = _minDurationMinutes;
            _excludeBookingId = excludeBookingId;

            AutoScaleMode = AutoScaleMode.None;
            width = Math.Max(460, width);
            int innerW = width - 16;

            Size = new Size(width, 584);
            BackColor = Color.FromArgb(250, 248, 248);
            BorderStyle = BorderStyle.FixedSingle;

            // --- TOP: FULL-WIDTH MONTH CALENDAR ---
            var pnlCal = new Panel
            {
                Location = new Point(8, 8),
                Size = new Size(innerW, 238),
                BackColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle
            };

            _btnPrevMonth = new Button
            {
                Text = "◀",
                Location = new Point(6, 5),
                Size = new Size(34, 26),
                FlatStyle = FlatStyle.Flat,
                Font = _calHeaderFont,
                BackColor = Color.White,
                ForeColor = UITheme.PrimaryBurgundy,
                Cursor = Cursors.Hand
            };
            _btnPrevMonth.FlatAppearance.BorderColor = UITheme.BorderColor;
            _btnPrevMonth.Click += async (s, e) => await ChangeMonthAsync(-1);

            _lblMonth = new Label
            {
                Text = _displayMonth.ToString("MMMM yyyy"),
                Location = new Point(44, 6),
                Size = new Size(innerW - 88, 24),
                TextAlign = ContentAlignment.MiddleCenter,
                Font = _calHeaderFont,
                ForeColor = UITheme.PrimaryBurgundy
            };

            _btnNextMonth = new Button
            {
                Text = "▶",
                Location = new Point(innerW - 42, 5),
                Size = new Size(34, 26),
                FlatStyle = FlatStyle.Flat,
                Font = _calHeaderFont,
                BackColor = Color.White,
                ForeColor = UITheme.PrimaryBurgundy,
                Cursor = Cursors.Hand
            };
            _btnNextMonth.FlatAppearance.BorderColor = UITheme.BorderColor;
            _btnNextMonth.Click += async (s, e) => await ChangeMonthAsync(1);

            pnlCal.Controls.AddRange(new Control[] { _btnPrevMonth, _lblMonth, _btnNextMonth });

            string[] dow = { "Su", "Mo", "Tu", "We", "Th", "Fr", "Sa" };
            int calPad = 6;
            int cellW = (innerW - (calPad * 2)) / 7;
            int gridLeft = (innerW - (cellW * 7)) / 2;
            for (int c = 0; c < 7; c++)
            {
                pnlCal.Controls.Add(new Label
                {
                    Text = dow[c],
                    Location = new Point(gridLeft + c * cellW, 35),
                    Size = new Size(cellW, 18),
                    TextAlign = ContentAlignment.MiddleCenter,
                    Font = _dayBoldFont,
                    ForeColor = UITheme.TextMuted
                });
            }

            int gridTop = 55;
            int cellH = 30;
            for (int i = 0; i < 42; i++)
            {
                int row = i / 7;
                int col = i % 7;
                var btn = new Button
                {
                    Location = new Point(gridLeft + col * cellW + 2, gridTop + row * cellH + 1),
                    Size = new Size(cellW - 4, cellH - 3),
                    FlatStyle = FlatStyle.Flat,
                    Font = _dayFont,
                    TextAlign = ContentAlignment.MiddleCenter,
                    Margin = Padding.Empty,
                    Padding = Padding.Empty,
                    AutoEllipsis = false,
                    Cursor = Cursors.Hand
                };
                btn.FlatAppearance.BorderSize = 1;
                btn.FlatAppearance.BorderColor = UITheme.BorderColor;
                btn.Click += async (s, e) =>
                {
                    if (btn.Tag is DateTime dt && btn.Enabled)
                    {
                        _selectedDate = dt.Date;
                        _selectedStartSlotIndex = -1;
                        await RefreshAvailabilityAsync();
                    }
                };
                _dayButtons[i] = btn;
                pnlCal.Controls.Add(btn);
            }

            // --- MODE SWITCHER: FIXED SLOTS vs CUSTOM TIME ---
            var pnlModeBar = new Panel
            {
                Location = new Point(8, 250),
                Size = new Size(innerW, 30),
                BackColor = Color.Transparent
            };

            int halfModeW = (innerW - 8) / 2;
            _btnModeFixed = new Button
            {
                Text = "📅 Fixed Time Slots (15-min)",
                Location = new Point(0, 0),
                Size = new Size(halfModeW, 28),
                FlatStyle = FlatStyle.Flat,
                Font = _dayBoldFont,
                BackColor = UITheme.PrimaryBurgundy,
                ForeColor = Color.White,
                Cursor = Cursors.Hand,
                UseMnemonic = false
            };
            _btnModeFixed.FlatAppearance.BorderColor = UITheme.PrimaryBurgundy;
            _btnModeFixed.Click += (_, _) => SetTimeMode(false);

            _btnModeCustom = new Button
            {
                Text = "🕒 Custom Time (Any Hour/Min)",
                Location = new Point(halfModeW + 8, 0),
                Size = new Size(innerW - halfModeW - 8, 28),
                FlatStyle = FlatStyle.Flat,
                Font = _dayBoldFont,
                BackColor = Color.White,
                ForeColor = UITheme.PrimaryBurgundy,
                Cursor = Cursors.Hand,
                UseMnemonic = false
            };
            _btnModeCustom.FlatAppearance.BorderColor = UITheme.BorderColor;
            _btnModeCustom.Click += (_, _) => SetTimeMode(true);

            pnlModeBar.Controls.AddRange(new Control[] { _btnModeFixed, _btnModeCustom });

            // --- MIDDLE: FULL-WIDTH START & END TIME SELECTORS (FIXED MODE) ---
            _lblStartTitle = new Label
            {
                Text = "Start:",
                Location = new Point(8, 289),
                AutoSize = true,
                Font = _calHeaderFont,
                ForeColor = UITheme.PrimaryBurgundy
            };

            _cmbStartTime = new ComboBox
            {
                Location = new Point(54, 286),
                Size = new Size(146, 26),
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = _dayFont
            };
            _cmbStartTime.SelectedIndexChanged += (s, e) =>
            {
                if (_suppressTimeDropdownEvents || _isLoading) return;
                if (_cmbStartTime.SelectedItem is StartTimeOption opt)
                {
                    _selectedStartSlotIndex = opt.SlotIndex;
                    _selectedDurationMinutes = _minDurationMinutes;
                    PopulateEndTimeOptions();
                    RenderSlots();
                    UpdateSummaryAndRaise();
                }
            };

            _lblEndTitle = new Label
            {
                Text = "End:",
                Location = new Point(210, 289),
                AutoSize = true,
                Font = _calHeaderFont,
                ForeColor = UITheme.PrimaryBurgundy
            };

            _cmbEndTime = new ComboBox
            {
                Location = new Point(248, 286),
                Size = new Size(Math.Max(180, (8 + innerW) - 248), 26),
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = _dayFont
            };
            _cmbEndTime.SelectedIndexChanged += (s, e) =>
            {
                if (_suppressTimeDropdownEvents || _isLoading) return;
                if (_cmbEndTime.SelectedItem is EndTimeOption opt)
                {
                    _selectedDurationMinutes = opt.DurationMinutes;
                    RenderSlots();
                    UpdateSummaryAndRaise();
                }
            };

            // --- CUSTOM TIME PANEL (SHOWN IN CUSTOM MODE) ---
            _pnlCustomTime = new Panel
            {
                Location = new Point(8, 286),
                Size = new Size(innerW, 224),
                BackColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle,
                Visible = false
            };

            var lblCustTitle = new Label
            {
                Text = "Customize Exact Start & End Time",
                Location = new Point(14, 14),
                AutoSize = true,
                Font = _calHeaderFont,
                ForeColor = UITheme.PrimaryBurgundy,
                UseMnemonic = false
            };
            var lblCustStart = new Label
            {
                Text = "Start Time:",
                Location = new Point(14, 52),
                AutoSize = true,
                Font = _dayBoldFont,
                ForeColor = UITheme.TextDark
            };
            DateTime initStart = DateTime.Today.AddHours(9);
            _dtpCustomStart = new DateTimePicker
            {
                Location = new Point(102, 48),
                Size = new Size(140, 26),
                Format = DateTimePickerFormat.Custom,
                CustomFormat = "hh:mm tt",
                ShowUpDown = true,
                Font = _dayBoldFont,
                Value = initStart
            };
            var lblCustEnd = new Label
            {
                Text = "End Time:",
                Location = new Point(260, 52),
                AutoSize = true,
                Font = _dayBoldFont,
                ForeColor = UITheme.TextDark
            };
            _dtpCustomEnd = new DateTimePicker
            {
                Location = new Point(338, 48),
                Size = new Size(Math.Max(130, innerW - 354), 26),
                Format = DateTimePickerFormat.Custom,
                CustomFormat = "hh:mm tt",
                ShowUpDown = true,
                Font = _dayBoldFont,
                Value = initStart.AddMinutes(_minDurationMinutes)
            };

            _dtpCustomStart.ValueChanged += (_, _) =>
            {
                if (_suppressCustomTimeEvents) return;
                _suppressCustomTimeEvents = true;
                try
                {
                    DateTime newEnd = _dtpCustomStart.Value.AddMinutes(_minDurationMinutes);
                    if (newEnd.Date > _dtpCustomStart.Value.Date || newEnd.TimeOfDay > TimeSpan.FromHours(23))
                        newEnd = _dtpCustomStart.Value.Date.AddHours(23);
                    _dtpCustomEnd.Value = newEnd;
                }
                finally { _suppressCustomTimeEvents = false; }
                UpdateSummaryAndRaise();
            };
            _dtpCustomEnd.ValueChanged += (_, _) =>
            {
                if (_suppressCustomTimeEvents) return;
                UpdateSummaryAndRaise();
            };

            _lblCustomHint = new Label
            {
                Text = "You can pick any exact hour and minute between 6:00 AM and 11:00 PM.\nUse the up/down arrows or type digits directly (e.g., 08:10 AM to 09:25 AM, or 07:30 PM to 08:30 PM).",
                Location = new Point(14, 92),
                Size = new Size(innerW - 28, 52),
                Font = _dayFont,
                ForeColor = UITheme.TextMuted,
                UseMnemonic = false
            };

            var btnUseNow = new Button
            {
                Text = "⏱ Set to Next 10 Mins",
                Location = new Point(14, 156),
                Size = new Size(175, 30),
                FlatStyle = FlatStyle.Flat,
                Font = _dayBoldFont,
                BackColor = UITheme.MutedRose,
                ForeColor = UITheme.PrimaryBurgundy,
                Cursor = Cursors.Hand,
                UseMnemonic = false
            };
            btnUseNow.FlatAppearance.BorderColor = UITheme.BorderColor;
            btnUseNow.Click += (_, _) =>
            {
                DateTime now = DateTime.Now.AddMinutes(10);
                if (now.TimeOfDay < TimeSpan.FromHours(6)) now = DateTime.Today.AddHours(8);
                if (now.TimeOfDay > TimeSpan.FromHours(22)) now = DateTime.Today.AddHours(22);
                _selectedDate = DateTime.Today;
                _suppressCustomTimeEvents = true;
                _dtpCustomStart.Value = DateTime.Today.Add(new TimeSpan(now.Hour, now.Minute, 0));
                DateTime end = _dtpCustomStart.Value.AddMinutes(_minDurationMinutes);
                if (end.TimeOfDay > TimeSpan.FromHours(23)) end = DateTime.Today.AddHours(23);
                _dtpCustomEnd.Value = end;
                _suppressCustomTimeEvents = false;
                RenderCalendar();
                UpdateSummaryAndRaise();
            };

            _pnlCustomTime.Controls.AddRange(new Control[] { lblCustTitle, lblCustStart, _dtpCustomStart, lblCustEnd, _dtpCustomEnd, _lblCustomHint, btnUseNow });

            // --- LOWER: FULL-WIDTH 4-COLUMN 15-MINUTE TIME SLOTS ---
            _pnlSlots = new Panel
            {
                Location = new Point(8, 320),
                Size = new Size(innerW, 188),
                BackColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle,
                AutoScroll = true,
                AutoScrollMargin = new Size(0, 6),
                Padding = Padding.Empty
            };

            // --- BOTTOM: FLOW-LAYOUT LEGEND + MULTI-LINE SUMMARY ---
            var pnlLegend = new FlowLayoutPanel
            {
                Location = new Point(8, 514),
                Size = new Size(innerW, 24),
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                BackColor = Color.Transparent,
                Margin = Padding.Empty,
                Padding = Padding.Empty
            };

            void AddLegend(string text, Color bg, Color fg)
            {
                var box = new Label
                {
                    Size = new Size(11, 11),
                    BackColor = bg,
                    BorderStyle = BorderStyle.FixedSingle,
                    Margin = new Padding(0, 5, 4, 0)
                };
                var lbl = new Label
                {
                    Text = text,
                    AutoSize = true,
                    Font = _legendFont,
                    ForeColor = fg,
                    Margin = new Padding(0, 2, 14, 0)
                };
                pnlLegend.Controls.AddRange(new Control[] { box, lbl });
            }
            AddLegend("Available", Color.FromArgb(240, 253, 244), Color.FromArgb(22, 101, 52));
            AddLegend("Selected", UITheme.PrimaryBurgundy, UITheme.PrimaryBurgundy);
            AddLegend("Full / Booked", Color.FromArgb(254, 226, 226), Color.FromArgb(185, 28, 28));
            AddLegend("Past", Color.FromArgb(241, 245, 249), UITheme.TextMuted);

            _lblSummary = new Label
            {
                Location = new Point(8, 540),
                Size = new Size(innerW, 38),
                Font = _dayBoldFont,
                ForeColor = UITheme.PrimaryBurgundy,
                Text = "Loading real-time staff schedule...",
                AutoEllipsis = false,
                UseMnemonic = false
            };
            _lblSummary.Click += async (s, e) =>
            {
                if (_lblSummary.Cursor == Cursors.Hand && !_isLoading)
                    await RefreshAvailabilityAsync();
            };

            Controls.AddRange(new Control[] { pnlCal, pnlModeBar, _lblStartTitle, _cmbStartTime, _lblEndTitle, _cmbEndTime, _pnlCustomTime, _pnlSlots, pnlLegend, _lblSummary });

            PopulateStartAndEndDropdowns();
        }

        private void SetTimeMode(bool customMode)
        {
            _isCustomTimeMode = customMode;
            _btnModeFixed.BackColor = customMode ? Color.White : UITheme.PrimaryBurgundy;
            _btnModeFixed.ForeColor = customMode ? UITheme.PrimaryBurgundy : Color.White;
            _btnModeFixed.FlatAppearance.BorderColor = customMode ? UITheme.BorderColor : UITheme.PrimaryBurgundy;

            _btnModeCustom.BackColor = customMode ? UITheme.PrimaryBurgundy : Color.White;
            _btnModeCustom.ForeColor = customMode ? Color.White : UITheme.PrimaryBurgundy;
            _btnModeCustom.FlatAppearance.BorderColor = customMode ? UITheme.PrimaryBurgundy : UITheme.BorderColor;

            _lblStartTitle.Visible = !customMode;
            _cmbStartTime.Visible = !customMode;
            _lblEndTitle.Visible = !customMode;
            _cmbEndTime.Visible = !customMode;
            _pnlSlots.Visible = !customMode;
            _pnlCustomTime.Visible = customMode;

            if (customMode)
            {
                _suppressCustomTimeEvents = true;
                try
                {
                    DateTime baseStart;
                    if (_selectedStartSlotIndex >= 0 && _selectedStartSlotIndex < _slots.Count)
                    {
                        baseStart = DateTime.Today.Add(_slots[_selectedStartSlotIndex].StartTime);
                    }
                    else
                    {
                        DateTime now = DateTime.Now.AddMinutes(10);
                        if (_selectedDate.Date == DateTime.Today && now.TimeOfDay >= TimeSpan.FromHours(6) && now.TimeOfDay <= TimeSpan.FromHours(22))
                            baseStart = DateTime.Today.Add(new TimeSpan(now.Hour, now.Minute, 0));
                        else
                            baseStart = DateTime.Today.AddHours(9);
                    }
                    _dtpCustomStart.Value = baseStart;
                    DateTime end = baseStart.AddMinutes(_minDurationMinutes);
                    if (end.Date > baseStart.Date || end.TimeOfDay > TimeSpan.FromHours(23))
                        end = DateTime.Today.AddHours(23);
                    _dtpCustomEnd.Value = end;
                }
                finally { _suppressCustomTimeEvents = false; }
            }

            RenderCalendar();
            UpdateSummaryAndRaise();
        }

        private sealed record StartTimeOption(int SlotIndex, string Label)
        {
            public override string ToString() => Label;
        }

        private sealed record EndTimeOption(int DurationMinutes, string Label)
        {
            public override string ToString() => Label;
        }

        private static int NormalizeMinutes(int mins)
        {
            if (mins <= 0) return 30;
            int rounded = ((mins + 14) / 15) * 15;
            return Math.Clamp(rounded, 15, 480);
        }

        private bool CanStartServiceAt(int startIdx)
        {
            if (startIdx < 0 || startIdx >= _slots.Count) return false;
            if (_slots[startIdx].IsPast) return false;
            int minSlots = Math.Max(1, _minDurationMinutes / 15);
            return ComputeContinuousFreeStaff(startIdx, minSlots).Count > 0;
        }

        private void PopulateStartAndEndDropdowns()
        {
            _suppressTimeDropdownEvents = true;
            _cmbStartTime.Items.Clear();

            int selectIdx = -1;
            for (int i = 0; i < _slots.Count; i++)
            {
                if (!CanStartServiceAt(i)) continue;
                int itemIdx = _cmbStartTime.Items.Add(new StartTimeOption(i, _slots[i].Label));
                if (i == _selectedStartSlotIndex) selectIdx = itemIdx;
            }

            if (_cmbStartTime.Items.Count == 0)
            {
                _cmbStartTime.Items.Add("No open slots");
                _cmbStartTime.SelectedIndex = 0;
                _cmbStartTime.Enabled = false;
                _selectedStartSlotIndex = -1;
            }
            else
            {
                _cmbStartTime.Enabled = true;
                if (selectIdx < 0) selectIdx = 0;
                _cmbStartTime.SelectedIndex = selectIdx;
                if (_cmbStartTime.SelectedItem is StartTimeOption opt)
                    _selectedStartSlotIndex = opt.SlotIndex;
            }

            _suppressTimeDropdownEvents = false;
            PopulateEndTimeOptions();
        }

        private void PopulateEndTimeOptions()
        {
            _suppressTimeDropdownEvents = true;
            _cmbEndTime.Items.Clear();

            if (_selectedStartSlotIndex < 0 || _selectedStartSlotIndex >= _slots.Count || !CanStartServiceAt(_selectedStartSlotIndex))
            {
                _cmbEndTime.Items.Add("—");
                _cmbEndTime.SelectedIndex = 0;
                _cmbEndTime.Enabled = false;
                _suppressTimeDropdownEvents = false;
                return;
            }

            DateTime startLocal = _selectedDate.Date.Add(_slots[_selectedStartSlotIndex].StartTime);
            int selectIdx = 0;
            int matchedDur = _minDurationMinutes;

            for (int extra = 0; extra <= MaxExtraBufferMinutes; extra += 15)
            {
                int dur = _minDurationMinutes + extra;
                int slotsNeeded = Math.Max(1, dur / 15);
                if (ComputeContinuousFreeStaff(_selectedStartSlotIndex, slotsNeeded).Count == 0) break;

                DateTime endLocal = startLocal.AddMinutes(dur);
                string endText = endLocal.ToString("h:mm tt", CultureInfo.InvariantCulture);
                string tag = extra == 0
                    ? $"{endText} ({dur} mins • Exact Service)"
                    : $"{endText} ({dur} mins • +{extra}m buffer)";
                int itemIdx = _cmbEndTime.Items.Add(new EndTimeOption(dur, tag));
                if (dur == _selectedDurationMinutes)
                {
                    selectIdx = itemIdx;
                    matchedDur = dur;
                }
            }

            if (_cmbEndTime.Items.Count == 0)
            {
                _cmbEndTime.Items.Add("—");
                _cmbEndTime.SelectedIndex = 0;
                _cmbEndTime.Enabled = false;
            }
            else
            {
                _cmbEndTime.Enabled = true;
                _selectedDurationMinutes = matchedDur;
                _cmbEndTime.SelectedIndex = selectIdx;
            }

            _suppressTimeDropdownEvents = false;
        }

        public void SetServiceDuration(int totalServiceMinutes)
        {
            int newMin = NormalizeMinutes(totalServiceMinutes);
            if (newMin == _minDurationMinutes && _selectedDurationMinutes == newMin) return;
            _minDurationMinutes = newMin;
            _selectedDurationMinutes = newMin;
            if (IsHandleCreated) _ = RefreshAvailabilityAsync();
        }

        public void SetSelectedStaffFilter(int? employeeId)
        {
            int? norm = employeeId.HasValue && employeeId.Value > 0 ? employeeId.Value : null;
            if (norm == _staffFilterEmployeeId) return;
            _staffFilterEmployeeId = norm;
            _selectedStartSlotIndex = -1;
            if (IsHandleCreated) _ = RefreshAvailabilityAsync();
        }

        private async Task ChangeMonthAsync(int deltaMonths)
        {
            DateTime candidate = _displayMonth.AddMonths(deltaMonths);
            DateTime minMonth = new(_todayLocal.Year, _todayLocal.Month, 1);
            if (candidate < minMonth) return;

            _displayMonth = candidate;
            if (_selectedDate.Year != _displayMonth.Year || _selectedDate.Month != _displayMonth.Month)
            {
                DateTime firstDay = new(_displayMonth.Year, _displayMonth.Month, 1);
                _selectedDate = firstDay < _todayLocal ? _todayLocal : firstDay;
                _selectedStartSlotIndex = -1;
            }
            await RefreshAvailabilityAsync();
        }

        public async Task RefreshAvailabilityAsync()
        {
            if (IsDisposed) return;
            int ver = ++_fetchVersion;
            _isLoading = true;
            _lblSummary.Cursor = Cursors.Default;
            _lblSummary.ForeColor = UITheme.TextMuted;
            _lblSummary.Text = "Checking staff availability...";

            var data = await _api.GetBookingAvailabilityAsync(
                _selectedDate,
                _displayMonth,
                _minDurationMinutes,
                _staffFilterEmployeeId,
                _excludeBookingId);

            if (!data.HasValue && !IsDisposed && ver == _fetchVersion)
            {
                await Task.Delay(400);
                if (IsDisposed || ver != _fetchVersion) return;
                data = await _api.GetBookingAvailabilityAsync(
                    _selectedDate,
                    _displayMonth,
                    _minDurationMinutes,
                    _staffFilterEmployeeId,
                    _excludeBookingId);
            }

            if (IsDisposed || ver != _fetchVersion) return;
            _isLoading = false;

            if (!data.HasValue)
            {
                _lblSummary.Cursor = Cursors.Hand;
                _lblSummary.ForeColor = UITheme.DangerRed;
                string detail = string.IsNullOrWhiteSpace(_api.LastAvailabilityError) ? "" : $" ({_api.LastAvailabilityError})";
                _lblSummary.Text = $"Could not load availability from server{detail}. Click here to retry.";
                return;
            }

            var root = data.Value;
            if (root.TryGetProperty("todayLocal", out var tl) &&
                DateTime.TryParseExact(tl.GetString(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var srvToday))
            {
                _todayLocal = srvToday.Date;
            }

            _monthDays.Clear();
            if (root.TryGetProperty("monthDays", out var mdArr) && mdArr.ValueKind == JsonValueKind.Array)
            {
                foreach (var d in mdArr.EnumerateArray())
                {
                    if (d.TryGetProperty("date", out var dp) &&
                        DateTime.TryParseExact(dp.GetString(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt))
                    {
                        _monthDays[dt.Date] = new DayInfo
                        {
                            Date = dt.Date,
                            IsPast = d.TryGetProperty("isPast", out var ip) && ip.GetBoolean(),
                            IsFullyBooked = d.TryGetProperty("isFullyBooked", out var ifb) && ifb.GetBoolean(),
                            AvailableSlotCount = d.TryGetProperty("availableSlotCount", out var asc) ? asc.GetInt32() : 0
                        };
                    }
                }
            }

            // If currently selected day is past or fully booked (in Fixed Slots mode), auto-jump to first open date in month
            if (!_isCustomTimeMode && _monthDays.TryGetValue(_selectedDate.Date, out var curDay) && (curDay.IsPast || curDay.IsFullyBooked))
            {
                var firstOpen = _monthDays.Values
                    .Where(x => !x.IsPast && !x.IsFullyBooked)
                    .OrderBy(x => x.Date)
                    .FirstOrDefault();
                if (firstOpen != null && firstOpen.Date != _selectedDate.Date)
                {
                    _selectedDate = firstOpen.Date;
                    _selectedStartSlotIndex = -1;
                    await RefreshAvailabilityAsync();
                    return;
                }
            }

            _slots.Clear();
            if (root.TryGetProperty("slots", out var sArr) && sArr.ValueKind == JsonValueKind.Array)
            {
                int idx = 0;
                foreach (var s in sArr.EnumerateArray())
                {
                    TimeSpan.TryParseExact(s.GetProperty("time").GetString(), @"hh\:mm", CultureInfo.InvariantCulture, out var st);
                    var info = new SlotInfo
                    {
                        Index = idx++,
                        StartTime = st,
                        Label = s.GetProperty("label").GetString() ?? st.ToString(),
                        IsPast = s.TryGetProperty("isPast", out var ip) && ip.GetBoolean(),
                        IsBeyondClosing = s.TryGetProperty("isBeyondClosing", out var ibc) && ibc.GetBoolean(),
                        IsAvailable = s.TryGetProperty("isAvailable", out var ia) && ia.GetBoolean(),
                        AvailableStaffCount = s.TryGetProperty("availableStaffCount", out var asc) ? asc.GetInt32() : 0,
                        IsSingleSlotFree = s.TryGetProperty("isSingleSlotFree", out var isf) && isf.GetBoolean()
                    };

                    if (s.TryGetProperty("availableStaffIds", out var aIds) && aIds.ValueKind == JsonValueKind.Array)
                        foreach (var id in aIds.EnumerateArray())
                            if (id.ValueKind == JsonValueKind.Number) info.AvailableStaffIds.Add(id.GetInt32());

                    if (s.TryGetProperty("singleSlotFreeStaffIds", out var sIds) && sIds.ValueKind == JsonValueKind.Array)
                        foreach (var id in sIds.EnumerateArray())
                            if (id.ValueKind == JsonValueKind.Number) info.SingleSlotFreeStaffIds.Add(id.GetInt32());

                    _slots.Add(info);
                }
            }

            _allActiveStaffIds.Clear();
            var staffSet = new HashSet<int>();
            foreach (var sl in _slots)
            {
                foreach (var sid in sl.SingleSlotFreeStaffIds) staffSet.Add(sid);
                foreach (var sid in sl.AvailableStaffIds) staffSet.Add(sid);
            }
            _allActiveStaffIds.AddRange(staffSet);

            // Ensure current selection is still valid; otherwise pick the earliest available slot
            if (!CanStartServiceAt(_selectedStartSlotIndex))
            {
                var firstAvail = _slots.FirstOrDefault(sl => CanStartServiceAt(sl.Index));
                _selectedStartSlotIndex = firstAvail?.Index ?? -1;
            }
            if (!IsCurrentSpanValid())
            {
                _selectedDurationMinutes = _minDurationMinutes;
            }

            PopulateStartAndEndDropdowns();
            RenderCalendar();
            RenderSlots();
            UpdateSummaryAndRaise();
        }

        private void RenderCalendar()
        {
            _lblMonth.Text = _displayMonth.ToString("MMMM yyyy");
            DateTime minMonth = new(_todayLocal.Year, _todayLocal.Month, 1);
            _btnPrevMonth.Enabled = _displayMonth > minMonth;

            DateTime firstOfMonth = new(_displayMonth.Year, _displayMonth.Month, 1);
            int startCol = (int)firstOfMonth.DayOfWeek;
            int daysInMonth = DateTime.DaysInMonth(_displayMonth.Year, _displayMonth.Month);

            for (int i = 0; i < 42; i++)
            {
                var btn = _dayButtons[i];
                int dayNum = i - startCol + 1;
                if (dayNum < 1 || dayNum > daysInMonth)
                {
                    btn.Visible = false;
                    btn.Tag = null;
                    continue;
                }

                btn.Visible = true;
                DateTime date = new(_displayMonth.Year, _displayMonth.Month, dayNum);
                btn.Tag = date;
                btn.Text = dayNum.ToString();

                bool isPast = date < _todayLocal;
                bool isFull = false;
                int availCnt = 0;
                if (_monthDays.TryGetValue(date, out var info))
                {
                    isPast = info.IsPast;
                    isFull = !_isCustomTimeMode && info.IsFullyBooked;
                    availCnt = info.AvailableSlotCount;
                }

                bool isSelected = date == _selectedDate.Date && !isPast && !isFull;

                if (isPast)
                {
                    btn.Enabled = false;
                    btn.BackColor = Color.FromArgb(241, 245, 249);
                    btn.ForeColor = Color.FromArgb(148, 163, 184);
                    btn.Font = _dayFont;
                    _tip.SetToolTip(btn, "Past dates cannot be booked");
                }
                else if (isFull)
                {
                    btn.Enabled = false;
                    btn.BackColor = Color.FromArgb(254, 226, 226);
                    btn.ForeColor = Color.FromArgb(185, 28, 28);
                    btn.Font = _dayBoldFont;
                    _tip.SetToolTip(btn, $"{date:MMM dd}: Fully booked (no staff slots remaining)");
                }
                else if (isSelected)
                {
                    btn.Enabled = true;
                    btn.BackColor = UITheme.PrimaryBurgundy;
                    btn.ForeColor = Color.White;
                    btn.Font = _dayBoldFont;
                    _tip.SetToolTip(btn, $"{date:MMM dd}: Selected ({availCnt} open start slots)");
                }
                else
                {
                    btn.Enabled = true;
                    btn.BackColor = Color.FromArgb(240, 253, 244);
                    btn.ForeColor = Color.FromArgb(22, 101, 52);
                    btn.Font = _dayBoldFont;
                    _tip.SetToolTip(btn, $"{date:MMM dd}: {availCnt} available start slot(s)");
                }
            }
        }

        private void EnsureSlotButtonsCreated()
        {
            if (_slotButtons.Count == _slots.Count && _slots.Count > 0) return;

            _pnlSlots.Controls.Clear();
            _slotButtons.Clear();

            int cols = 4;
            int pad = 6;
            int gap = 6;
            int usableW = Math.Max(360, _pnlSlots.ClientSize.Width - SystemInformation.VerticalScrollBarWidth - (pad * 2) - 4);
            int btnW = (usableW - ((cols - 1) * gap)) / cols;
            int btnH = 30;

            for (int i = 0; i < _slots.Count; i++)
            {
                int r = i / cols;
                int c = i % cols;
                int slotIdx = i;
                var btn = new Button
                {
                    Location = new Point(pad + c * (btnW + gap), pad + r * (btnH + gap)),
                    Size = new Size(btnW, btnH),
                    FlatStyle = FlatStyle.Flat,
                    Font = _slotFont,
                    TextAlign = ContentAlignment.MiddleCenter,
                    Margin = Padding.Empty,
                    Padding = Padding.Empty,
                    AutoEllipsis = false,
                    Cursor = Cursors.Hand,
                    Tag = slotIdx
                };
                btn.FlatAppearance.BorderSize = 1;
                btn.Click += async (s, e) => await HandleSlotClickAsync(slotIdx);
                _slotButtons.Add(btn);
                _pnlSlots.Controls.Add(btn);
            }
        }

        private Task HandleSlotClickAsync(int clickedIdx)
        {
            if (_isLoading || clickedIdx < 0 || clickedIdx >= _slots.Count) return Task.CompletedTask;
            if (!CanStartServiceAt(clickedIdx)) return Task.CompletedTask;

            _selectedStartSlotIndex = clickedIdx;
            _selectedDurationMinutes = _minDurationMinutes;
            PopulateStartAndEndDropdowns();
            RenderSlots();
            UpdateSummaryAndRaise();
            return Task.CompletedTask;
        }

        private List<int> ComputeContinuousFreeStaff(int startIdx, int count)
        {
            if (startIdx < 0 || count <= 0 || startIdx + count > _slots.Count)
                return new List<int>();

            HashSet<int>? intersection = null;
            for (int k = 0; k < count; k++)
            {
                var sl = _slots[startIdx + k];
                if (sl.IsPast || !sl.IsSingleSlotFree || sl.SingleSlotFreeStaffIds.Count == 0)
                    return new List<int>();

                if (intersection == null)
                    intersection = new HashSet<int>(sl.SingleSlotFreeStaffIds);
                else
                    intersection.IntersectWith(sl.SingleSlotFreeStaffIds);

                if (intersection.Count == 0) return new List<int>();
            }
            return intersection?.ToList() ?? new List<int>();
        }

        private bool IsCurrentSpanValid()
        {
            if (_selectedStartSlotIndex < 0) return false;
            return ComputeContinuousFreeStaff(_selectedStartSlotIndex, SlotCountNeeded).Count > 0;
        }

        private void RenderSlots()
        {
            EnsureSlotButtonsCreated();
            int needed = SlotCountNeeded;
            int selStart = _selectedStartSlotIndex;
            int selEnd = selStart >= 0 ? selStart + needed - 1 : -1;

            for (int i = 0; i < _slots.Count; i++)
            {
                var sl = _slots[i];
                var btn = _slotButtons[i];
                btn.Text = sl.Label;

                bool canStartHere = CanStartServiceAt(i);
                bool inSelectedSpan = selStart >= 0 && i >= selStart && i <= selEnd && IsCurrentSpanValid();

                if (inSelectedSpan)
                {
                    btn.Enabled = canStartHere;
                    btn.BackColor = UITheme.PrimaryBurgundy;
                    btn.ForeColor = Color.White;
                    btn.FlatAppearance.BorderColor = UITheme.DarkBurgundy;
                    DateTime selStartDt = _selectedDate.Date.Add(_slots[selStart].StartTime);
                    DateTime selEndDt = selStartDt.AddMinutes(_selectedDurationMinutes);
                    _tip.SetToolTip(btn, $"Selected window: {selStartDt:h:mm tt} – {selEndDt:h:mm tt} ({_selectedDurationMinutes} mins)");
                }
                else if (sl.IsPast)
                {
                    btn.Enabled = false;
                    btn.BackColor = Color.FromArgb(241, 245, 249);
                    btn.ForeColor = Color.FromArgb(148, 163, 184);
                    btn.FlatAppearance.BorderColor = UITheme.BorderColor;
                    _tip.SetToolTip(btn, "Past time slot");
                }
                else if (canStartHere)
                {
                    btn.Enabled = true;
                    btn.BackColor = Color.FromArgb(240, 253, 244);
                    btn.ForeColor = Color.FromArgb(22, 101, 52);
                    btn.FlatAppearance.BorderColor = Color.FromArgb(134, 239, 172);
                    int minFreeCount = ComputeContinuousFreeStaff(i, Math.Max(1, _minDurationMinutes / 15)).Count;
                    DateTime slotEnd = _selectedDate.Date.Add(sl.StartTime).AddMinutes(_minDurationMinutes);
                    _tip.SetToolTip(btn, $"Click to start at {sl.Label} → {slotEnd:h:mm tt} ({_minDurationMinutes} mins • {minFreeCount} staff free)");
                }
                else
                {
                    // Unavailable -> Red!
                    btn.Enabled = false;
                    btn.BackColor = Color.FromArgb(254, 226, 226);
                    btn.ForeColor = Color.FromArgb(185, 28, 28);
                    btn.FlatAppearance.BorderColor = Color.FromArgb(252, 165, 165);
                    string reason = sl.IsBeyondClosing
                        ? $"{sl.Label}: Not enough time before 6:00 PM closing ({_minDurationMinutes} mins needed)"
                        : $"{sl.Label}: Unavailable (no staff free for the full {_minDurationMinutes}-min service duration)";
                    _tip.SetToolTip(btn, reason);
                }
            }
        }

        private void UpdateSummaryAndRaise()
        {
            if (_isCustomTimeMode)
            {
                DateTime start = DateTime.SpecifyKind(_selectedDate.Date.Add(_dtpCustomStart.Value.TimeOfDay), DateTimeKind.Local);
                DateTime end = DateTime.SpecifyKind(_selectedDate.Date.Add(_dtpCustomEnd.Value.TimeOfDay), DateTimeKind.Local);
                int mins = (int)Math.Round((end - start).TotalMinutes);

                if (end <= start)
                {
                    _lblSummary.ForeColor = Color.FromArgb(185, 28, 28);
                    _lblSummary.Text = "✖ End time must be after Start time.";
                }
                else if (start < DateTime.Now.AddMinutes(-1))
                {
                    _lblSummary.ForeColor = Color.FromArgb(185, 28, 28);
                    _lblSummary.Text = $"✖ {start:MMM dd, h:mm tt} is in the past. Choose a future time or date.";
                }
                else if (start.TimeOfDay < TimeSpan.FromHours(6) || end.TimeOfDay > TimeSpan.FromHours(23))
                {
                    _lblSummary.ForeColor = Color.FromArgb(185, 28, 28);
                    _lblSummary.Text = "✖ Custom time must be between 6:00 AM and 11:00 PM.";
                }
                else
                {
                    _lblSummary.ForeColor = Color.FromArgb(22, 101, 52);
                    _lblSummary.Text = $"✔ Custom: {start:ddd, MMM dd} • {start:h:mm tt} - {end:h:mm tt} ({mins} mins)";
                }
                SelectionChanged?.Invoke();
                return;
            }

            if (HasValidSelection && SelectedStartLocal.HasValue)
            {
                DateTime start = SelectedStartLocal.Value;
                DateTime end = start.AddMinutes(_selectedDurationMinutes);
                int staffFree = AvailableStaffIds.Count;
                _lblSummary.ForeColor = Color.FromArgb(22, 101, 52);
                _lblSummary.Text = $"✔ {start:ddd, MMM dd} • {start:h:mm tt} - {end:h:mm tt} ({_selectedDurationMinutes} mins / {SlotCountNeeded} slots) • {staffFree} staff free";
            }
            else if (_monthDays.TryGetValue(_selectedDate.Date, out var di) && di.IsFullyBooked)
            {
                _lblSummary.ForeColor = Color.FromArgb(185, 28, 28);
                _lblSummary.Text = $"✖ {_selectedDate:MMM dd} is fully booked. Please select an open green date.";
            }
            else
            {
                _lblSummary.ForeColor = Color.FromArgb(185, 28, 28);
                _lblSummary.Text = $"No available {_selectedDurationMinutes}-min slot on {_selectedDate:MMM dd}. Choose another date or shorten duration.";
            }

            SelectionChanged?.Invoke();
        }
    }
}
