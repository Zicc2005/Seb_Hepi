using System;
using System.Drawing;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using SebFull.Core;

namespace SebFull.AI
{
    public sealed class GeminiWindow : Form
    {
        private const string GeminiUrl = "https://gemini.google.com/app?hl=vi";
        private const string AutoPrompt =
            "Cau hoi trong anh. Neu la trac nghiem CHI GHI CHU CAI DAP AN (A/B/C/D hoac Dung/Sai). Neu la dien khuyet CHI GHI CUM TU CAN DIEN. Khong giai thich.";

        private readonly WebView2 _webView;
        private readonly Action<string> _answerCallback;
        private readonly Label _titleLabel;
        private bool _isInitialized;
        private bool _loadStarted;
        private bool _excludeFromCapture = true;

        public GeminiWindow(Action<string> answerCallback)
        {
            _answerCallback = answerCallback;

            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            Size = new Size(540, 660);

            Rectangle area = Screen.PrimaryScreen.WorkingArea;
            Location = new Point(area.Width - 560, 30);
            TopMost = true;
            ShowInTaskbar = false;
            BackColor = Color.FromArgb(24, 24, 32);

            var titleBar = new Panel
            {
                Dock = DockStyle.Top,
                Height = 34,
                BackColor = Color.FromArgb(30, 32, 42)
            };
            titleBar.MouseDown += TitleBar_MouseDown;

            _titleLabel = new Label
            {
                Text = "  GEMINI ASSISTANT  •  Kéo để di chuyển  •  Shift+O ẩn",
                ForeColor = Color.FromArgb(226, 232, 240),
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft
            };
            _titleLabel.MouseDown += TitleBar_MouseDown;
            titleBar.Controls.Add(_titleLabel);

            _webView = new WebView2 { Dock = DockStyle.Fill };
            Controls.Add(_webView);
            Controls.Add(titleBar);
            _webView.BringToFront();

            Load += GeminiWindow_Load;
            FormClosing += GeminiWindow_FormClosing;
        }

        protected override bool ShowWithoutActivation => true;

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= StealthWin32.WS_EX_TOOLWINDOW | StealthWin32.WS_EX_NOACTIVATE;
                return cp;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            StealthWin32.ApplyDisplayAffinity(Handle, _excludeFromCapture);
        }

        public void SetExcludeFromCapture(bool enabled)
        {
            _excludeFromCapture = enabled;
            if (IsHandleCreated) StealthWin32.ApplyDisplayAffinity(Handle, enabled);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == StealthWin32.WM_MOUSEACTIVATE)
            {
                m.Result = (IntPtr)StealthWin32.MA_NOACTIVATE;
                return;
            }
            base.WndProc(ref m);
        }

        private void TitleBar_MouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                StealthWin32.ReleaseCapture();
                StealthWin32.SendMessage(Handle, StealthWin32.WM_NCLBUTTONDOWN, StealthWin32.HTCAPTION, 0);
            }
        }

        public void Prewarm()
        {
            if (InvokeRequired) { Invoke(new Action(Prewarm)); return; }
            _ = Handle;
            _ = InitializeWebViewAsync();
        }

        private async void GeminiWindow_Load(object sender, EventArgs e)
        {
            await InitializeWebViewAsync();
        }

        private async Task InitializeWebViewAsync()
        {
            if (_loadStarted) return;
            _loadStarted = true;

            try
            {
                string profileDir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "SebFull",
                    "GeminiProfile");
                Directory.CreateDirectory(profileDir);

                CoreWebView2Environment env = await CoreWebView2Environment.CreateAsync(null, profileDir);
                await _webView.EnsureCoreWebView2Async(env);
                _webView.CoreWebView2.WebMessageReceived += CoreWebView2_WebMessageReceived;
                _webView.CoreWebView2.Settings.AreBrowserAcceleratorKeysEnabled = true;
                _webView.CoreWebView2.Settings.AreDefaultContextMenusEnabled = true;
                _webView.CoreWebView2.Navigate(GeminiUrl);
                _isInitialized = true;
            }
            catch (Exception ex)
            {
                _titleLabel.Text = "  Lỗi WebView2: " + ex.Message;
            }
        }

        private void CoreWebView2_WebMessageReceived(object sender, CoreWebView2WebMessageReceivedEventArgs e)
        {
            try
            {
                string raw = e.TryGetWebMessageAsString();
                if (string.IsNullOrWhiteSpace(raw)) return;
                string answer = LocalAiClient.ExtractShortAnswer(raw);
                if (!string.IsNullOrEmpty(answer))
                {
                    _titleLabel.Text = "  ĐÁP ÁN: " + answer + "  •  Shift+O ẩn";
                    _answerCallback?.Invoke(answer);
                }
            }
            catch
            {
            }
        }

        public void ToggleVisibility()
        {
            if (InvokeRequired) { Invoke(new Action(ToggleVisibility)); return; }
            if (Visible)
            {
                Hide();
            }
            else
            {
                Show();
                StealthWin32.SetWindowPos(
                    Handle, StealthWin32.HWND_TOPMOST, 0, 0, 0, 0,
                    StealthWin32.SWP_NOMOVE | StealthWin32.SWP_NOSIZE | StealthWin32.SWP_NOACTIVATE);
                BringToFront();
            }
        }

        public void HideWindow()
        {
            if (InvokeRequired) { Invoke(new Action(HideWindow)); return; }
            Hide();
        }

        public void TriggerAutoPasteQuery()
        {
            if (!_isInitialized || _webView.CoreWebView2 == null)
            {
                if (!Visible) ToggleVisibility();
                _titleLabel.Text = "  WebView2 đang khởi tạo — vui lòng đợi hoặc đăng nhập Gemini";
                _answerCallback?.Invoke("Gemini Web chưa sẵn sàng, hãy đợi tải xong");
                return;
            }

            BeginInvoke(new Action(async () =>
            {
                try
                {
                    _titleLabel.Text = "  Đang dán ảnh lên Gemini...";
                    await _webView.CoreWebView2.ExecuteScriptAsync(@"
                        (function() {
                            let ed = document.querySelector('rich-textarea div[contenteditable=""true""]') || document.querySelector('div[contenteditable=""true""]');
                            if (ed) {
                                ed.focus();
                                let p = ed.querySelector('p') || ed;
                                p.focus();
                                let range = document.createRange();
                                range.selectNodeContents(p);
                                range.collapse(false);
                                let sel = window.getSelection();
                                sel.removeAllRanges();
                                sel.addRange(range);
                            }
                        })();
                    ");

                    await Task.Delay(200);
                    await _webView.CoreWebView2.CallDevToolsProtocolMethodAsync(
                        "Input.dispatchKeyEvent", "{\"type\":\"rawKeyDown\",\"windowsVirtualKeyCode\":86,\"modifiers\":2}");
                    await _webView.CoreWebView2.CallDevToolsProtocolMethodAsync(
                        "Input.dispatchKeyEvent", "{\"type\":\"keyUp\",\"windowsVirtualKeyCode\":86,\"modifiers\":2}");

                    await Task.Delay(1500);
                    await _webView.CoreWebView2.CallDevToolsProtocolMethodAsync(
                        "Input.insertText", "{\"text\":\" " + AutoPrompt + "\"}");
                    await Task.Delay(350);

                    await _webView.CoreWebView2.ExecuteScriptAsync(@"
                        (function() {
                            const sendBtn = document.querySelector('button[aria-label*=""Send""], button[aria-label*=""Gửi""], button.send-button');
                            if (sendBtn) sendBtn.click();
                        })();
                    ");

                    _titleLabel.Text = "  Đang chờ Gemini trả lời...";
                    await _webView.CoreWebView2.ExecuteScriptAsync(@"
                        (function() {
                            if (window.__geminiPoller) clearInterval(window.__geminiPoller);
                            const prevCount = document.querySelectorAll('message-content, model-response, .model-response-text').length;
                            let tries = 0;
                            window.__geminiPoller = setInterval(() => {
                                tries++;
                                const curNodes = document.querySelectorAll('message-content, model-response, .model-response-text');
                                const isGenerating = document.querySelector('button[aria-label*=""Stop""], button[aria-label*=""Dừng""]');
                                if (curNodes.length > prevCount && !isGenerating) {
                                    const lastNode = curNodes[curNodes.length - 1];
                                    const fullText = (lastNode.innerText || lastNode.textContent || '').trim();
                                    if (fullText.length > 0) {
                                        clearInterval(window.__geminiPoller);
                                        window.chrome.webview.postMessage(fullText);
                                    }
                                }
                                if (tries > 125) clearInterval(window.__geminiPoller);
                            }, 400);
                        })();
                    ");
                }
                catch
                {
                }
            }));
        }

        private void GeminiWindow_FormClosing(object sender, FormClosingEventArgs e)
        {
            if (e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                Hide();
            }
        }
    }
}
