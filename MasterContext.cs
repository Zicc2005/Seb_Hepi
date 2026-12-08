using System;
using System.Drawing;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using SebFull.AI;
using SebFull.Capture;
using SebFull.Core;
using SebFull.Infra;
using SebFull.Models;
using SebFull.UI;

namespace SebFull
{
    public sealed class MasterContext : ApplicationContext
    {
        private readonly AppSettings _settings;
        private readonly GlobalHookManager _hooks;
        private readonly OverlayForm _overlay;
        private readonly GhostHudForm _hud;
        private readonly TopMostKeeper _hudKeeper;
        private readonly GeminiWindow _gemini;
        private readonly SebAutoWatcher _sebWatcher;
        private readonly SettingsForm _settingsForm;

        public MasterContext(SingleInstanceGuard guard)
        {
            _settings = AppSettings.Load();

            _hud = new GhostHudForm();
            _hud.ApplySettings(_settings);
            _hudKeeper = new TopMostKeeper(_hud, 500);
            _hudKeeper.Start();

            _gemini = new GeminiWindow(OnGeminiAnswerReceived);
            _gemini.SetExcludeFromCapture(_settings.EnableExcludeFromCapture);
            _gemini.Prewarm();

            _overlay = new OverlayForm();
            _overlay.SetExcludeFromCapture(_settings.EnableExcludeFromCapture);
            _overlay.OnSnipComplete += OnSnipComplete;

            _hooks = new GlobalHookManager();
            _hooks.OnSnipTriggerStart += pt => _overlay.BeginSnip(pt);
            _hooks.OnSnipMouseMove += pt => _overlay.UpdateSnip(pt);
            _hooks.OnSnipMouseUp += pt => _overlay.EndSnip(pt);
            _hooks.OnCancelPressed += () => _overlay.HideOverlay();
            _hooks.OnShiftOToggled += () => _gemini.ToggleVisibility();
            _hooks.OnPanicTriggered += OnPanicTriggered;
            _hooks.OnGrabTextRequested += OnGrabTextRequested;

            _sebWatcher = new SebAutoWatcher(2000);

            _settingsForm = new SettingsForm(
                _settings,
                ApplyRuntimeSettings,
                () => _hud.ShowAnswer("A (hoặc cụm từ điền khuyết mẫu)", _settings),
                () => _hud.EnterRepositionMode(_settings),
                () => _gemini.ToggleVisibility(),
                StartInteractiveSnipFromUi,
                () => _sebWatcher.RunAutoBypassNow(_settings.AutoSwitchDefaultDesktop),
                ExitGracefully);

            _sebWatcher.OnStatusLog += msg => _settingsForm.AppendBypassLogThreadSafe(msg);

            _hud.OnPositionCommitted += pt => _settingsForm.UpdateHudCoordinates(pt);
            guard.StartListeningForWake(() => _settingsForm.ShowSettingsWindow());

            ApplyRuntimeSettings();
            _hooks.Start();
            _settingsForm.ShowSettingsWindow();

            if (_settings.CheckUpdatesOnStartup && !string.IsNullOrWhiteSpace(_settings.UpdateManifestUrl))
            {
                Task.Run(CheckStartupUpdateAsync);
            }
        }

        private void StartInteractiveSnipFromUi()
        {
            _settingsForm.Hide();
            Task.Delay(180).ContinueWith(_ =>
            {
                _overlay.StartInteractiveSnip();
            }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        private void ApplyRuntimeSettings()
        {
            _hud.ApplySettings(_settings);
            _overlay.SetExcludeFromCapture(_settings.EnableExcludeFromCapture);
            _gemini.SetExcludeFromCapture(_settings.EnableExcludeFromCapture);
            _hooks.ApplyHotkeyStrings(_settings.ToggleGeminiHotkey, _settings.PanicHideHotkey, _settings.GrabTextHotkey);
            _sebWatcher.Configure(_settings.AutoBypassSeb, _settings.AutoSwitchDefaultDesktop);
        }

        private void OnPanicTriggered()
        {
            _overlay.HideOverlay();
            _gemini.HideWindow();
            _hud.HideHud();
        }

        private void OnGeminiAnswerReceived(string answer)
        {
            _hud.ShowAnswer(answer, _settings);
        }

        private void OnGrabTextRequested(Point screenPt)
        {
            if (!_settings.PreferUiAutomation) return;

            Task.Run(async () =>
            {
                string text = UiTextGrabber.GrabTextAtPoint(screenPt);
                if (string.IsNullOrWhiteSpace(text))
                {
                    _hud.ShowAnswer("Không đọc được text (hãy thử snip vùng)", _settings);
                    return;
                }
                await QueryLocalOrApiAsync(text);
            });
        }

        private void OnSnipComplete(Rectangle rect)
        {
            if (rect.Width < 10 || rect.Height < 10) return;

            var bmp = new Bitmap(rect.Width, rect.Height);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.CopyFromScreen(rect.Location, Point.Empty, rect.Size);
            }

            if (_settings.Mode == AiMode.LocalOrApi && _settings.UseWinOcrOnSnip)
            {
                Task.Run(async () =>
                {
                    try
                    {
                        string ocrText = await WinOcrHelper.RecognizeBitmapAsync(bmp);
                        bmp.Dispose();
                        if (string.IsNullOrWhiteSpace(ocrText))
                        {
                            _hud.ShowAnswer("OCR trống — thử chuyển Gemini Web", _settings);
                            return;
                        }
                        await QueryLocalOrApiAsync(ocrText);
                    }
                    catch (Exception ex)
                    {
                        bmp.Dispose();
                        _hud.ShowAnswer("Lỗi OCR/AI: " + ex.Message, _settings);
                    }
                });
                return;
            }

            var sta = new Thread(() =>
            {
                try
                {
                    Clipboard.Clear();
                    Clipboard.SetImage(bmp);
                }
                catch { }
                finally { bmp.Dispose(); }
            });
            sta.SetApartmentState(ApartmentState.STA);
            sta.Start();
            sta.Join();

            _gemini.TriggerAutoPasteQuery();
        }

        private async Task QueryLocalOrApiAsync(string questionText)
        {
            try
            {
                string answer = await LocalAiClient.AskQuestionTextAsync(
                    _settings.ApiEndpoint,
                    _settings.ModelName,
                    _settings.ApiKey,
                    questionText);

                _hud.ShowAnswer(
                    string.IsNullOrWhiteSpace(answer) ? "(AI không trả về kết quả)" : answer,
                    _settings);
            }
            catch (Exception ex)
            {
                _hud.ShowAnswer("Lỗi AI: " + ex.Message, _settings);
            }
        }

        private async Task CheckStartupUpdateAsync()
        {
            try
            {
                Version v = Assembly.GetExecutingAssembly().GetName().Version;
                string ver = v != null ? $"{v.Major}.{v.Minor}.{v.Build}" : "1.0.0";
                UpdateManifest m = await AutoUpdater.CheckForUpdateAsync(_settings.UpdateManifestUrl, ver);
                if (m != null)
                {
                    await AutoUpdater.ApplyUpdateAndRestartAsync(m);
                    ExitGracefully();
                }
            }
            catch
            {
            }
        }

        private void ExitGracefully()
        {
            _sebWatcher.Dispose();
            _hooks.Dispose();
            _hudKeeper.Dispose();
            _overlay.Dispose();
            _hud.Dispose();
            _gemini.Dispose();
            _settingsForm.Dispose();
            ExitThread();
        }
    }
}
