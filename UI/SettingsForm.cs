using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Windows.Forms;
using SebFull.AI;
using SebFull.Core;
using SebFull.Infra;
using SebFull.Models;

namespace SebFull.UI
{
    public sealed class SettingsForm : Form
    {
        private readonly AppSettings _settings;
        private readonly Action _onSettingsApplied;
        private readonly Action _onPreviewHud;
        private readonly Action _onRepositionHud;
        private readonly Action _onToggleGemini;
        private readonly Action _onStartSnip;
        private readonly Action _onRunAutoBypassNow;
        private readonly Action _onExitApp;

        private readonly Panel _contentHost;
        private readonly List<Button> _navButtons = new List<Button>();
        private readonly Panel[] _pages = new Panel[5];
        private readonly NotifyIcon _trayIcon;

        // Controls - HUD tab
        private ModernToggle _tgClickThrough;
        private ModernToggle _tgExcludeCapture;
        private ModernToggle _tgCustomPos;
        private ModernSlider _slOpacity;
        private ModernSlider _slFontSize;
        private ModernSlider _slDuration;
        private Label _lblOpacityVal;
        private Label _lblFontVal;
        private Label _lblDurationVal;
        private NumericUpDown _numX;
        private NumericUpDown _numY;

        // Controls - AI & OCR tab
        private ComboBox _cmbAiMode;
        private TextBox _txtEndpoint;
        private TextBox _txtModel;
        private TextBox _txtApiKey;
        private ModernToggle _tgWinOcr;
        private ModernToggle _tgPreferUia;
        private Label _lblAiTestStatus;

        // Controls - Hotkeys tab
        private TextBox _txtHotkeyGemini;
        private TextBox _txtHotkeyPanic;
        private TextBox _txtHotkeyGrab;
        private ModernToggle _tgMinToTray;

        // Controls - SEB Bypass tab
        private ModernToggle _tgAutoBypass;
        private ModernToggle _tgAutoSwitchDesktop;
        private NumericUpDown _numSebPid;
        private TextBox _txtBypassLog;

        // Controls - Update & SEB tab
        private TextBox _txtManifestUrl;
        private ModernToggle _tgStartupUpdate;
        private Label _lblUpdateStatus;
        private TextBox _txtSebInspectOutput;

        public SettingsForm(
            AppSettings settings,
            Action onSettingsApplied,
            Action onPreviewHud,
            Action onRepositionHud,
            Action onToggleGemini,
            Action onStartSnip,
            Action onRunAutoBypassNow,
            Action onExitApp)
        {
            _settings = settings;
            _onSettingsApplied = onSettingsApplied;
            _onPreviewHud = onPreviewHud;
            _onRepositionHud = onRepositionHud;
            _onToggleGemini = onToggleGemini;
            _onStartSnip = onStartSnip;
            _onRunAutoBypassNow = onRunAutoBypassNow;
            _onExitApp = onExitApp;

            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterScreen;
            Size = new Size(900, 590);
            BackColor = Theme.Bg;
            ForeColor = Theme.TextPrimary;
            DoubleBuffered = true;

            BuildTitleBar();
            Panel sidebar = BuildSidebar();
            _contentHost = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Bg, Padding = new Padding(22, 18, 22, 18) };
            Controls.Add(_contentHost);
            Controls.Add(sidebar);
            _contentHost.BringToFront();

            _pages[0] = BuildHudPage();
            _pages[1] = BuildAiPage();
            _pages[2] = BuildHotkeyPage();
            _pages[3] = BuildBypassPage();
            _pages[4] = BuildUpdateSebPage();
            foreach (Panel p in _pages) { p.Dock = DockStyle.Fill; p.Visible = false; _contentHost.Controls.Add(p); }

            LoadValuesFromSettings();
            SwitchTab(0);

            _trayIcon = BuildTrayIcon();
            FormClosing += (s, e) =>
            {
                if (e.CloseReason == CloseReason.UserClosing && _settings.MinimizeToTrayOnClose)
                {
                    e.Cancel = true;
                    Hide();
                }
            };
        }

        private void BuildTitleBar()
        {
            var bar = new Panel { Dock = DockStyle.Top, Height = 42, BackColor = Theme.Sidebar };
            bar.MouseDown += DragForm;

            var lbl = new Label
            {
                Text = "  SEB FULL  •  Control Center",
                ForeColor = Theme.TextPrimary,
                Font = new Font("Segoe UI", 10f, FontStyle.Bold),
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft
            };
            lbl.MouseDown += DragForm;

            var btnClose = new Button
            {
                Text = "✕",
                Dock = DockStyle.Right,
                Width = 44,
                FlatStyle = FlatStyle.Flat,
                ForeColor = Theme.TextMuted,
                BackColor = Theme.Sidebar,
                Cursor = Cursors.Hand
            };
            btnClose.FlatAppearance.BorderSize = 0;
            btnClose.Click += (s, e) => Close();

            var btnMin = new Button
            {
                Text = "—",
                Dock = DockStyle.Right,
                Width = 44,
                FlatStyle = FlatStyle.Flat,
                ForeColor = Theme.TextMuted,
                BackColor = Theme.Sidebar,
                Cursor = Cursors.Hand
            };
            btnMin.FlatAppearance.BorderSize = 0;
            btnMin.Click += (s, e) => Hide();

            bar.Controls.Add(lbl);
            bar.Controls.Add(btnMin);
            bar.Controls.Add(btnClose);
            Controls.Add(bar);
        }

        private Panel BuildSidebar()
        {
            var side = new Panel { Dock = DockStyle.Left, Width = 215, BackColor = Theme.Sidebar, Padding = new Padding(12, 16, 12, 16) };

            string[] tabs = { "HUD & Ghost Mode", "AI & OCR", "Phím tắt & Khay", "SEB Bypass", "Cập nhật & .seb" };
            for (int i = 0; i < tabs.Length; i++)
            {
                int idx = i;
                var btn = new Button
                {
                    Text = "  " + tabs[i],
                    Height = 40,
                    Dock = DockStyle.Top,
                    FlatStyle = FlatStyle.Flat,
                    TextAlign = ContentAlignment.MiddleLeft,
                    Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                    ForeColor = Theme.TextMuted,
                    BackColor = Theme.Sidebar,
                    Cursor = Cursors.Hand,
                    Margin = new Padding(0, 0, 0, 6)
                };
                btn.FlatAppearance.BorderSize = 0;
                btn.Click += (s, e) => SwitchTab(idx);
                _navButtons.Add(btn);
            }
            for (int i = _navButtons.Count - 1; i >= 0; i--) side.Controls.Add(_navButtons[i]);

            var btnSave = new ModernButton { Text = "Lưu cấu hình", Dock = DockStyle.Bottom, Height = 38 };
            btnSave.Click += (s, e) => SaveAndApply();
            side.Controls.Add(btnSave);

            var btnGemini = new ModernButton { Text = "Mở / Ẩn Gemini", Dock = DockStyle.Bottom, Height = 34, IsPrimary = false };
            btnGemini.Click += (s, e) => _onToggleGemini?.Invoke();
            side.Controls.Add(btnGemini);

            var btnSnip = new ModernButton { Text = "Snip màn hình", Dock = DockStyle.Bottom, Height = 34, IsPrimary = false };
            btnSnip.Click += (s, e) => _onStartSnip?.Invoke();
            side.Controls.Add(btnSnip);

            var verLbl = new Label
            {
                Text = "v" + GetAppVersion(),
                Dock = DockStyle.Bottom,
                Height = 26,
                ForeColor = Theme.TextMuted,
                Font = new Font("Segoe UI", 8.5f),
                TextAlign = ContentAlignment.MiddleCenter
            };
            side.Controls.Add(verLbl);
            return side;
        }

        private void SwitchTab(int idx)
        {
            for (int i = 0; i < _pages.Length; i++)
            {
                _pages[i].Visible = (i == idx);
                _navButtons[i].BackColor = (i == idx) ? Color.FromArgb(35, 42, 62) : Theme.Sidebar;
                _navButtons[i].ForeColor = (i == idx) ? Theme.TextPrimary : Theme.TextMuted;
            }
        }

        private Panel BuildHudPage()
        {
            var page = new Panel { AutoScroll = true };
            page.Controls.Add(MakeHeader("HUD & Ghost Mode", "Tùy chỉnh đáp án nổi tự co giãn và chế độ click xuyên."));

            var card1 = new ModernCard { Location = new Point(0, 58), Size = new Size(630, 130) };
            _tgClickThrough = AddToggleRow(card1, "Click-Through (Ghost Mode)", "Bấm chuột xuyên qua HUD xuống cửa sổ thi bên dưới", 16);
            _tgExcludeCapture = AddToggleRow(card1, "Ẩn khỏi chụp/quay màn hình", "Bật SetWindowDisplayAffinity cho HUD, Overlay và Gemini", 70);
            page.Controls.Add(card1);

            var card2 = new ModernCard { Location = new Point(0, 200), Size = new Size(630, 250) };
            _slOpacity = AddSliderRow(card2, "Độ mờ HUD", 25, 100, 16, out _lblOpacityVal, v => v + "%");
            _slFontSize = AddSliderRow(card2, "Kích thước chữ", 9, 24, 64, out _lblFontVal, v => v + " px");
            _slDuration = AddSliderRow(card2, "Thời gian hiển thị", 10, 100, 112, out _lblDurationVal, v => (v / 10.0).ToString("0.0") + " s");
            _tgCustomPos = AddToggleRow(card2, "Dùng tọa độ cố định", "Tắt để tự căn góc dưới bên phải", 162);

            _numX = MakeNumeric(18, 210, 0, 5000);
            _numY = MakeNumeric(120, 210, 0, 5000);
            var btnDrag = new ModernButton { Text = "Kéo đặt vị trí", Location = new Point(230, 205), Width = 140, Height = 32, IsPrimary = false };
            btnDrag.Click += (s, e) => { SaveAndApply(false); _onRepositionHud?.Invoke(); };
            var btnPreview = new ModernButton { Text = "Xem thử HUD", Location = new Point(382, 205), Width = 135, Height = 32 };
            btnPreview.Click += (s, e) => { SaveAndApply(false); _onPreviewHud?.Invoke(); };

            card2.Controls.AddRange(new Control[] { _numX, _numY, btnDrag, btnPreview });
            page.Controls.Add(card2);
            return page;
        }

        private Panel BuildAiPage()
        {
            var page = new Panel { AutoScroll = true };
            page.Controls.Add(MakeHeader("AI & Windows OCR", "Chọn Gemini Web hoặc API / AI Local (Ollama, llama-server) kết hợp WinRT OCR."));

            var card = new ModernCard { Location = new Point(0, 58), Size = new Size(630, 390) };
            card.Controls.Add(MakeLabel("Chế độ xử lý AI", 18, 16, true));
            _cmbAiMode = new ComboBox
            {
                Location = new Point(18, 40),
                Width = 590,
                DropDownStyle = ComboBoxStyle.DropDownList,
                BackColor = Theme.InputBg,
                ForeColor = Theme.TextPrimary,
                FlatStyle = FlatStyle.Flat
            };
            _cmbAiMode.Items.AddRange(new object[] { "Gemini Web (WebView2 tự dán ảnh)", "Local AI / OpenAI-Compatible API (kèm WinRT OCR)" });
            card.Controls.Add(_cmbAiMode);

            card.Controls.Add(MakeLabel("Endpoint URL (Ollama / llama-server / API)", 18, 78, true));
            _txtEndpoint = MakeInput(18, 100, 590);
            card.Controls.Add(_txtEndpoint);

            card.Controls.Add(MakeLabel("Tên Model", 18, 138, true));
            _txtModel = MakeInput(18, 160, 280);
            card.Controls.Add(_txtModel);

            card.Controls.Add(MakeLabel("API Key (để trống nếu dùng AI Local)", 318, 138, true));
            _txtApiKey = MakeInput(318, 160, 290, true);
            card.Controls.Add(_txtApiKey);

            _tgWinOcr = AddToggleRow(card, "Bật Windows.Media.Ocr khi snip", "Chuyển ảnh chụp thành chữ ngay trên Windows trước khi gửi AI", 215);
            _tgPreferUia = AddToggleRow(card, "Ưu tiên đọc chữ UI Automation", "Lấy trực tiếp text câu hỏi dưới con trỏ chuột (Alt+Q)", 275);

            var btnTestAi = new ModernButton { Text = "Test kết nối AI", Location = new Point(18, 336), Width = 150, Height = 34, IsPrimary = false };
            btnTestAi.Click += async (s, e) => await TestAiConnectionAsync();
            _lblAiTestStatus = MakeLabel("Chưa kiểm tra", 180, 344, false);
            card.Controls.Add(btnTestAi);
            card.Controls.Add(_lblAiTestStatus);

            page.Controls.Add(card);
            return page;
        }

        private Panel BuildHotkeyPage()
        {
            var page = new Panel { AutoScroll = true };
            page.Controls.Add(MakeHeader("Phím tắt & Khay hệ thống", "Thay đổi tổ hợp phím toàn cục và hành vi thu gọn khay hệ thống."));

            var card = new ModernCard { Location = new Point(0, 58), Size = new Size(630, 290) };
            card.Controls.Add(MakeLabel("Hiện / Ẩn cửa sổ Gemini", 18, 18, true));
            _txtHotkeyGemini = MakeInput(18, 42, 260);
            card.Controls.Add(_txtHotkeyGemini);

            card.Controls.Add(MakeLabel("Ẩn khẩn cấp toàn bộ (Panic)", 320, 18, true));
            _txtHotkeyPanic = MakeInput(320, 42, 288);
            card.Controls.Add(_txtHotkeyPanic);

            card.Controls.Add(MakeLabel("Đọc chữ dưới chuột (UI Automation)", 18, 92, true));
            _txtHotkeyGrab = MakeInput(18, 116, 260);
            card.Controls.Add(_txtHotkeyGrab);

            _tgMinToTray = AddToggleRow(card, "Đóng cửa sổ sẽ thu gọn xuống khay hệ thống", "Giữ app chạy nền gọn dưới System Tray", 176);

            var note = MakeLabel("Mẹo snip vùng: Giữ Chuột phải + Kéo Chuột trái (ESC để hủy) hoặc bấm 'Snip màn hình'.", 18, 240, false);
            card.Controls.Add(note);
            page.Controls.Add(card);
            return page;
        }

        private Panel BuildBypassPage()
        {
            var page = new Panel { AutoScroll = true };
            page.Controls.Add(MakeHeader("SEB Bypass Suite", "Tự động theo dõi & bypass SEB như Hepi, hoặc chạy từng module thủ công."));

            bool isAdmin = SebAutoWatcher.IsAdministrator();
            var cardAuto = new ModernCard { Location = new Point(0, 58), Size = new Size(630, 152) };
            var lblAdmin = MakeLabel(
                isAdmin ? "Quyền hiện tại: Administrator (sẵn sàng)" : "Quyền hiện tại: User thường (cần Admin để hook/strip)",
                18, 14, true);
            lblAdmin.ForeColor = isAdmin ? Theme.Success : Color.FromArgb(250, 204, 21);
            cardAuto.Controls.Add(lblAdmin);

            if (!isAdmin)
            {
                var btnElevate = new ModernButton { Text = "Chạy lại với Admin", Location = new Point(458, 8), Width = 150, Height = 28, IsPrimary = false };
                btnElevate.Click += (s, e) => RestartAsAdministrator();
                cardAuto.Controls.Add(btnElevate);
            }

            _tgAutoBypass = AddToggleRow(cardAuto, "Tự động theo dõi & Bypass SEB", "Quét nền SafeExamBrowser và tự hook/strip WDA ngay khi mở", 42);
            _tgAutoSwitchDesktop = AddToggleRow(cardAuto, "Tự chuyển về Default Desktop", "Thoát khỏi Desktop thi ngay sau khi bypass", 96);
            page.Controls.Add(cardAuto);

            var card = new ModernCard { Location = new Point(0, 222), Size = new Size(630, 275) };
            var btnAutoNow = new ModernButton { Text = "Auto Bypass SEB (1-Click)", Location = new Point(18, 12), Width = 210, Height = 32 };
            btnAutoNow.Click += (s, e) => { SaveAndApply(false); _onRunAutoBypassNow?.Invoke(); };

            card.Controls.Add(MakeLabel("PID:", 240, 19, true));
            _numSebPid = MakeNumeric(275, 15, 0, 999999);
            _numSebPid.Width = 85;

            var btnFindPid = new ModernButton { Text = "Tìm SEB PID", Location = new Point(368, 12), Width = 115, Height = 32, IsPrimary = false };
            btnFindPid.Click += (s, e) => FindSebProcess();

            var btnEnumDesk = new ModernButton { Text = "DS Desktop", Location = new Point(490, 12), Width = 118, Height = 32, IsPrimary = false };
            btnEnumDesk.Click += (s, e) => RunBypassAction("EnumerateDesktops", () =>
            {
                var list = KioskBypass.EnumerateDesktops();
                Console.WriteLine("Desktops: " + string.Join(", ", list));
            });

            var btnDefaultDesk = new ModernButton { Text = "Default Desktop", Location = new Point(18, 52), Width = 135, Height = 30, IsPrimary = false };
            btnDefaultDesk.Click += (s, e) => RunBypassAction("ForceSwitchToDefaultDesktop", () => KioskBypass.ForceSwitchToDefaultDesktop());

            var btnAttach = new ModernButton { Text = "Gắn Input", Location = new Point(160, 52), Width = 100, Height = 30, IsPrimary = false };
            btnAttach.Click += (s, e) => RunBypassAction("AttachToInputDesktop", () => KioskBypass.AttachToInputDesktopOnCleanThread());

            var btnHookSwitch = new ModernButton { Text = "Hook Switch", Location = new Point(268, 52), Width = 110, Height = 30, IsPrimary = false };
            btnHookSwitch.Click += (s, e) => RunBypassAction("InstallSwitchDesktopHook", () =>
            {
                int pid = (int)_numSebPid.Value;
                if (pid <= 0) { Console.WriteLine("Hãy nhập hoặc bấm Tìm SEB PID trước."); return; }
                bool ok = KioskBypass.InstallSwitchDesktopHook(pid);
                Console.WriteLine("InstallSwitchDesktopHook(" + pid + ") = " + ok);
            });

            var btnStripWda = new ModernButton { Text = "Strip WDA", Location = new Point(386, 52), Width = 100, Height = 30, IsPrimary = false };
            btnStripWda.Click += (s, e) => RunBypassAction("InjectWdaStripper", () =>
            {
                int pid = (int)_numSebPid.Value;
                if (pid <= 0) { Console.WriteLine("Hãy nhập hoặc bấm Tìm SEB PID trước."); return; }
                int count = WdaBypass.InjectWdaStripper(pid);
                Console.WriteLine("InjectWdaStripper(" + pid + ") stripped=" + count);
            });

            var btnClean = new ModernButton { Text = "Dọn Log & Reg", Location = new Point(494, 52), Width = 114, Height = 30, IsPrimary = false };
            btnClean.Click += (s, e) => RunBypassAction("Cleanup", () =>
            {
                int reg = RegistryDisguise.CleanUserRegistry();
                SebLogCleaner.RunFullCleanup(false);
                Console.WriteLine("Đã dọn HKCU keys=" + reg);
            });

            _txtBypassLog = new TextBox
            {
                Location = new Point(18, 92),
                Size = new Size(590, 168),
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                BackColor = Theme.InputBg,
                ForeColor = Theme.TextMuted,
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Consolas", 9f)
            };

            card.Controls.AddRange(new Control[]
            {
                btnAutoNow, _numSebPid, btnFindPid, btnEnumDesk,
                btnDefaultDesk, btnAttach, btnHookSwitch, btnStripWda, btnClean, _txtBypassLog
            });
            page.Controls.Add(card);
            return page;
        }

        private Panel BuildUpdateSebPage()
        {
            var page = new Panel { AutoScroll = true };
            page.Controls.Add(MakeHeader("Cập nhật Online (R2) & Kiểm tra file .seb", "Kiểm tra phiên bản mới từ latest.json và đọc trước chính sách file .seb."));

            var card1 = new ModernCard { Location = new Point(0, 58), Size = new Size(630, 155) };
            card1.Controls.Add(MakeLabel("URL manifest (latest.json trên GitHub Releases)", 18, 14, true));
            _txtManifestUrl = MakeInput(18, 38, 430);
            var btnCheckUpdate = new ModernButton { Text = "Kiểm tra", Location = new Point(460, 34), Width = 148, Height = 32 };
            btnCheckUpdate.Click += async (s, e) => await CheckUpdateUiAsync();
            _tgStartupUpdate = AddToggleRow(card1, "Tự kiểm tra khi khởi động", "Kiểm tra bản mới âm thầm khi mở app", 82);
            _lblUpdateStatus = MakeLabel("Phiên bản hiện tại: v" + GetAppVersion(), 18, 128, false);
            card1.Controls.AddRange(new Control[] { _txtManifestUrl, btnCheckUpdate, _lblUpdateStatus });
            page.Controls.Add(card1);

            var card2 = new ModernCard { Location = new Point(0, 225), Size = new Size(630, 225) };
            var btnOpenSeb = new ModernButton { Text = "Chọn file .seb để đọc cấu hình", Location = new Point(18, 14), Width = 240, Height = 32, IsPrimary = false };
            btnOpenSeb.Click += (s, e) => InspectSebFile();
            _txtSebInspectOutput = new TextBox
            {
                Location = new Point(18, 56),
                Size = new Size(590, 152),
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                BackColor = Theme.InputBg,
                ForeColor = Theme.TextMuted,
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Consolas", 9f)
            };
            card2.Controls.AddRange(new Control[] { btnOpenSeb, _txtSebInspectOutput });
            page.Controls.Add(card2);
            return page;
        }

        private NotifyIcon BuildTrayIcon()
        {
            var menu = new ContextMenuStrip();
            menu.Items.Add("Mở Cài đặt", null, (s, e) => ShowSettingsWindow());
            menu.Items.Add("Snip màn hình", null, (s, e) => _onStartSnip?.Invoke());
            menu.Items.Add("Hiện / Ẩn Gemini", null, (s, e) => _onToggleGemini?.Invoke());
            menu.Items.Add("Xem thử HUD", null, (s, e) => _onPreviewHud?.Invoke());
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Thoát hẳn", null, (s, e) => _onExitApp?.Invoke());

            var icon = new NotifyIcon
            {
                Icon = SystemIcons.Application,
                Text = "SebFull Assistant",
                ContextMenuStrip = menu,
                Visible = true
            };
            icon.DoubleClick += (s, e) => ShowSettingsWindow();
            return icon;
        }

        public void ShowSettingsWindow()
        {
            if (InvokeRequired) { Invoke(new Action(ShowSettingsWindow)); return; }
            Show();
            WindowState = FormWindowState.Normal;
            BringToFront();
            Activate();
        }

        public void UpdateHudCoordinates(Point pt)
        {
            if (InvokeRequired) { Invoke(new Action<Point>(UpdateHudCoordinates), pt); return; }
            _tgCustomPos.Checked = true;
            _numX.Value = Math.Max(_numX.Minimum, Math.Min(_numX.Maximum, pt.X));
            _numY.Value = Math.Max(_numY.Minimum, Math.Min(_numY.Maximum, pt.Y));
            SaveAndApply(false);
        }

        private void LoadValuesFromSettings()
        {
            _tgClickThrough.Checked = _settings.ClickThroughHud;
            _tgExcludeCapture.Checked = _settings.EnableExcludeFromCapture;
            _tgCustomPos.Checked = _settings.UseCustomHudPosition;
            _slOpacity.Value = (int)Math.Round(_settings.HudOpacity * 100);
            _slFontSize.Value = (int)Math.Round(_settings.HudFontSize);
            _slDuration.Value = Math.Max(10, Math.Min(100, _settings.HudDurationMs / 100));
            _numX.Value = Math.Max(0, Math.Min(5000, _settings.HudX));
            _numY.Value = Math.Max(0, Math.Min(5000, _settings.HudY));

            _cmbAiMode.SelectedIndex = (int)_settings.Mode;
            _txtEndpoint.Text = _settings.ApiEndpoint;
            _txtModel.Text = _settings.ModelName;
            _txtApiKey.Text = _settings.ApiKey;
            _tgWinOcr.Checked = _settings.UseWinOcrOnSnip;
            _tgPreferUia.Checked = _settings.PreferUiAutomation;

            _txtHotkeyGemini.Text = _settings.ToggleGeminiHotkey;
            _txtHotkeyPanic.Text = _settings.PanicHideHotkey;
            _txtHotkeyGrab.Text = _settings.GrabTextHotkey;
            _tgMinToTray.Checked = _settings.MinimizeToTrayOnClose;

            _txtManifestUrl.Text = _settings.UpdateManifestUrl;
            _tgStartupUpdate.Checked = _settings.CheckUpdatesOnStartup;
            _tgAutoBypass.Checked = _settings.AutoBypassSeb;
            _tgAutoSwitchDesktop.Checked = _settings.AutoSwitchDefaultDesktop;
        }

        private void SaveAndApply(bool showToast = true)
        {
            _settings.ClickThroughHud = _tgClickThrough.Checked;
            _settings.EnableExcludeFromCapture = _tgExcludeCapture.Checked;
            _settings.UseCustomHudPosition = _tgCustomPos.Checked;
            _settings.HudOpacity = _slOpacity.Value / 100.0;
            _settings.HudFontSize = _slFontSize.Value;
            _settings.HudDurationMs = _slDuration.Value * 100;
            _settings.HudX = (int)_numX.Value;
            _settings.HudY = (int)_numY.Value;

            _settings.Mode = _cmbAiMode.SelectedIndex == 0 ? AiMode.GeminiWeb : AiMode.LocalOrApi;
            _settings.ApiEndpoint = _txtEndpoint.Text.Trim();
            _settings.ModelName = _txtModel.Text.Trim();
            _settings.ApiKey = _txtApiKey.Text.Trim();
            _settings.UseWinOcrOnSnip = _tgWinOcr.Checked;
            _settings.PreferUiAutomation = _tgPreferUia.Checked;

            _settings.ToggleGeminiHotkey = _txtHotkeyGemini.Text.Trim();
            _settings.PanicHideHotkey = _txtHotkeyPanic.Text.Trim();
            _settings.GrabTextHotkey = _txtHotkeyGrab.Text.Trim();
            _settings.MinimizeToTrayOnClose = _tgMinToTray.Checked;

            _settings.UpdateManifestUrl = _txtManifestUrl.Text.Trim();
            _settings.CheckUpdatesOnStartup = _tgStartupUpdate.Checked;
            _settings.AutoBypassSeb = _tgAutoBypass.Checked;
            _settings.AutoSwitchDefaultDesktop = _tgAutoSwitchDesktop.Checked;

            _settings.Save();
            _onSettingsApplied?.Invoke();
            if (showToast)
                _trayIcon.ShowBalloonTip(1500, "SebFull", "Đã lưu và áp dụng cấu hình.", ToolTipIcon.Info);
        }

        private async System.Threading.Tasks.Task TestAiConnectionAsync()
        {
            SaveAndApply(false);
            if (_settings.Mode == AiMode.GeminiWeb)
            {
                _lblAiTestStatus.Text = "Đang ở chế độ Gemini Web — hãy bấm 'Mở / Ẩn Gemini'.";
                return;
            }
            _lblAiTestStatus.Text = "Đang gửi test tới AI...";
            try
            {
                string ans = await LocalAiClient.AskQuestionTextAsync(
                    _settings.ApiEndpoint, _settings.ModelName, _settings.ApiKey, "Trả lời đúng 1 chữ: A");
                _lblAiTestStatus.Text = "OK: " + (string.IsNullOrWhiteSpace(ans) ? "(rỗng)" : ans);
            }
            catch (Exception ex)
            {
                _lblAiTestStatus.Text = "Lỗi: " + ex.Message;
            }
        }

        private void FindSebProcess()
        {
            var found = new List<string>();
            int firstPid = 0;
            foreach (var p in Process.GetProcesses())
            {
                try
                {
                    if (p.ProcessName.IndexOf("SafeExamBrowser", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        p.ProcessName.Equals("seb", StringComparison.OrdinalIgnoreCase))
                    {
                        if (firstPid == 0) firstPid = p.Id;
                        found.Add($"{p.ProcessName} (PID={p.Id})");
                    }
                }
                catch { }
            }
            if (firstPid > 0) _numSebPid.Value = Math.Min(_numSebPid.Maximum, firstPid);
            AppendBypassLog(found.Count > 0
                ? "Tìm thấy: " + string.Join(", ", found)
                : "Không thấy tiến trình SafeExamBrowser đang chạy.");
        }

        private void RunBypassAction(string name, Action action)
        {
            var sw = new StringWriter();
            TextWriter oldOut = Console.Out;
            try
            {
                Console.SetOut(sw);
                action();
            }
            catch (Exception ex)
            {
                sw.WriteLine("[" + name + "] Exception: " + ex.Message);
            }
            finally
            {
                Console.SetOut(oldOut);
            }
            string output = sw.ToString().Trim();
            AppendBypassLog(string.IsNullOrEmpty(output) ? "[" + name + "] Hoàn tất." : output);
        }

        public void AppendBypassLogThreadSafe(string text)
        {
            if (IsDisposed) return;
            if (InvokeRequired) { BeginInvoke(new Action<string>(AppendBypassLogThreadSafe), text); return; }
            AppendBypassLog(text);
        }

        private void RestartAsAdministrator()
        {
            try
            {
                string exe = Process.GetCurrentProcess().MainModule.FileName;
                Process.Start(new ProcessStartInfo
                {
                    FileName = exe,
                    UseShellExecute = true,
                    Verb = "runas"
                });
                _onExitApp?.Invoke();
            }
            catch (Exception ex)
            {
                AppendBypassLog("Không thể nâng quyền Admin: " + ex.Message);
            }
        }

        private void AppendBypassLog(string text)
        {
            if (_txtBypassLog == null) return;
            if (!string.IsNullOrEmpty(_txtBypassLog.Text)) _txtBypassLog.AppendText(Environment.NewLine);
            _txtBypassLog.AppendText($"[{DateTime.Now:HH:mm:ss}] {text}");
        }

        private async System.Threading.Tasks.Task CheckUpdateUiAsync()
        {
            try
            {
                _lblUpdateStatus.Text = "Đang kiểm tra cập nhật...";
                UpdateManifest m = await AutoUpdater.CheckForUpdateAsync(_txtManifestUrl.Text, GetAppVersion());
                if (m == null)
                {
                    _lblUpdateStatus.Text = "Bạn đang dùng phiên bản mới nhất (v" + GetAppVersion() + ").";
                    return;
                }

                _lblUpdateStatus.Text = "Có bản mới v" + m.Version + " — đang tải...";
                await AutoUpdater.ApplyUpdateAndRestartAsync(m);
                _onExitApp?.Invoke();
            }
            catch (Exception ex)
            {
                _lblUpdateStatus.Text = "Lỗi cập nhật: " + ex.Message;
            }
        }

        private void InspectSebFile()
        {
            using (var dlg = new OpenFileDialog { Filter = "SEB Config (*.seb)|*.seb|All files (*.*)|*.*" })
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    var dict = SebConfigInspector.ParsePlist(dlg.FileName);
                    var lines = new List<string>();
                    foreach (var kv in dict) lines.Add(kv.Key + " = " + kv.Value);
                    _txtSebInspectOutput.Text = string.Join(Environment.NewLine, lines);
                }
                catch (Exception ex)
                {
                    _txtSebInspectOutput.Text = "Lỗi đọc .seb: " + ex.Message;
                }
            }
        }

        private void DragForm(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                StealthWin32.ReleaseCapture();
                StealthWin32.SendMessage(Handle, StealthWin32.WM_NCLBUTTONDOWN, StealthWin32.HTCAPTION, 0);
            }
        }

        private static string GetAppVersion()
        {
            Version v = Assembly.GetExecutingAssembly().GetName().Version;
            return v != null ? $"{v.Major}.{v.Minor}.{v.Build}" : "1.0.0";
        }

        private static Panel MakeHeader(string title, string sub)
        {
            var p = new Panel { Location = new Point(0, 0), Size = new Size(630, 50) };
            p.Controls.Add(new Label { Text = title, Font = new Font("Segoe UI", 14f, FontStyle.Bold), ForeColor = Theme.TextPrimary, Location = new Point(0, 0), AutoSize = true });
            p.Controls.Add(new Label { Text = sub, Font = new Font("Segoe UI", 9f), ForeColor = Theme.TextMuted, Location = new Point(2, 28), AutoSize = true });
            return p;
        }

        private static Label MakeLabel(string text, int x, int y, bool primary) =>
            new Label { Text = text, Location = new Point(x, y), AutoSize = true, ForeColor = primary ? Theme.TextPrimary : Theme.TextMuted, Font = new Font("Segoe UI", 9f, primary ? FontStyle.Bold : FontStyle.Regular) };

        private static TextBox MakeInput(int x, int y, int w, bool password = false) =>
            new TextBox { Location = new Point(x, y), Width = w, BackColor = Theme.InputBg, ForeColor = Theme.TextPrimary, BorderStyle = BorderStyle.FixedSingle, Font = new Font("Segoe UI", 9.5f), UseSystemPasswordChar = password };

        private static NumericUpDown MakeNumeric(int x, int y, int min, int max) =>
            new NumericUpDown { Location = new Point(x, y), Width = 90, Minimum = min, Maximum = max, BackColor = Theme.InputBg, ForeColor = Theme.TextPrimary };

        private static ModernToggle AddToggleRow(Control parent, string title, string desc, int y)
        {
            parent.Controls.Add(MakeLabel(title, 18, y, true));
            parent.Controls.Add(MakeLabel(desc, 18, y + 19, false));
            var tg = new ModernToggle { Location = new Point(564, y + 6) };
            parent.Controls.Add(tg);
            return tg;
        }

        private static ModernSlider AddSliderRow(Control parent, string title, int min, int max, int y, out Label valLabel, Func<int, string> format)
        {
            parent.Controls.Add(MakeLabel(title, 18, y + 4, true));
            var lbl = new Label { Location = new Point(545, y + 4), Width = 65, TextAlign = ContentAlignment.MiddleRight, ForeColor = Theme.Accent, Font = new Font("Segoe UI", 9f, FontStyle.Bold) };
            var sl = new ModernSlider { Location = new Point(260, y), Width = 275, Minimum = min, Maximum = max };
            sl.ValueChanged += (s, e) => lbl.Text = format(sl.Value);
            lbl.Text = format(sl.Value);
            parent.Controls.Add(sl);
            parent.Controls.Add(lbl);
            valLabel = lbl;
            return sl;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _trayIcon != null)
            {
                _trayIcon.Visible = false;
                _trayIcon.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
