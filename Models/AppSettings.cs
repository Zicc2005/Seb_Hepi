using System;
using System.IO;
using System.Text.Json;

namespace SebFull.Models
{
    public enum AiMode
    {
        GeminiWeb = 0,
        LocalOrApi = 1
    }

    public sealed class AppSettings
    {
        public AiMode Mode { get; set; } = AiMode.LocalOrApi;
        public string ApiEndpoint { get; set; } = "http://127.0.0.1:11434/v1/chat/completions";
        public string ApiKey { get; set; } = "";
        public string ModelName { get; set; } = "qwen2.5:7b";
        public bool UseWinOcrOnSnip { get; set; } = true;
        public bool PreferUiAutomation { get; set; } = true;

        public bool ClickThroughHud { get; set; } = true;
        public float HudFontSize { get; set; } = 11.5f;
        public double HudOpacity { get; set; } = 0.92;
        public int HudDurationMs { get; set; } = 3200;
        public int HudMaxWidth { get; set; } = 500;
        public bool UseCustomHudPosition { get; set; } = false;
        public int HudX { get; set; } = 1200;
        public int HudY { get; set; } = 900;

        public bool EnableExcludeFromCapture { get; set; } = true;
        public bool MinimizeToTrayOnClose { get; set; } = true;
        public bool AutoBypassSeb { get; set; } = false;
        public bool AutoSwitchDefaultDesktop { get; set; } = false;
        public string UpdateManifestUrl { get; set; } = "https://github.com/Zicc2005/Seb_Hepi/releases/latest/download/latest.json";
        public bool CheckUpdatesOnStartup { get; set; } = true;

        public string ToggleGeminiHotkey { get; set; } = "Shift+O";
        public string PanicHideHotkey { get; set; } = "Ctrl+Shift+H";
        public string GrabTextHotkey { get; set; } = "Alt+Q";

        private static string SettingsPath
        {
            get
            {
                string dir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "SebFull");
                Directory.CreateDirectory(dir);
                return Path.Combine(dir, "settings.json");
            }
        }

        public static AppSettings Load()
        {
            try
            {
                if (File.Exists(SettingsPath))
                {
                    string json = File.ReadAllText(SettingsPath);
                    var loaded = JsonSerializer.Deserialize<AppSettings>(json);
                    if (loaded != null) return loaded;
                }
            }
            catch
            {
            }
            return new AppSettings();
        }

        public void Save()
        {
            try
            {
                var opts = new JsonSerializerOptions { WriteIndented = true };
                File.WriteAllText(SettingsPath, JsonSerializer.Serialize(this, opts));
            }
            catch
            {
            }
        }
    }
}
