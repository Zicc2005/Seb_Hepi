using System;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;

namespace SebFull.Infra
{
    public sealed class UpdateManifest
    {
        [JsonPropertyName("version")] public string Version { get; set; }
        [JsonPropertyName("url")] public string Url { get; set; }
        [JsonPropertyName("sha256")] public string Sha256 { get; set; }
        [JsonPropertyName("notes")] public string Notes { get; set; }
    }

    public static class AutoUpdater
    {
        private static readonly HttpClient Http = new HttpClient { Timeout = TimeSpan.FromSeconds(25) };

        public static async Task<UpdateManifest> CheckForUpdateAsync(string manifestUrl, string currentVersionText)
        {
            if (string.IsNullOrWhiteSpace(manifestUrl)) return null;
            string json = await Http.GetStringAsync(manifestUrl.Trim()).ConfigureAwait(false);
            var manifest = JsonSerializer.Deserialize<UpdateManifest>(json);
            if (manifest == null || string.IsNullOrWhiteSpace(manifest.Version) || string.IsNullOrWhiteSpace(manifest.Url))
                return null;

            Version current = Version.Parse(NormalizeVersion(currentVersionText));
            Version latest = Version.Parse(NormalizeVersion(manifest.Version));
            return latest > current ? manifest : null;
        }

        public static async Task ApplyUpdateAndRestartAsync(UpdateManifest manifest)
        {
            if (manifest == null) throw new ArgumentNullException(nameof(manifest));

            string currentExe = Process.GetCurrentProcess().MainModule.FileName;
            string tempNewExe = Path.Combine(
                Path.GetTempPath(),
                Path.GetFileNameWithoutExtension(currentExe) + "_" + manifest.Version + ".exe");

            byte[] data = await Http.GetByteArrayAsync(manifest.Url).ConfigureAwait(false);
            File.WriteAllBytes(tempNewExe, data);

            if (!string.IsNullOrWhiteSpace(manifest.Sha256))
            {
                string actual = ComputeSha256(tempNewExe);
                if (!string.Equals(actual, manifest.Sha256.Trim(), StringComparison.OrdinalIgnoreCase))
                {
                    File.Delete(tempNewExe);
                    throw new InvalidOperationException("Kiểm tra SHA-256 thất bại — file cập nhật không khớp.");
                }
            }

            string scriptPath = Path.Combine(Path.GetTempPath(), "sebfull_update_" + Guid.NewGuid().ToString("N") + ".cmd");
            string script =
                "@echo off\r\n" +
                "timeout /t 2 /nobreak >nul\r\n" +
                ":retry\r\n" +
                "move /y \"" + tempNewExe + "\" \"" + currentExe + "\" >nul 2>&1\r\n" +
                "if errorlevel 1 (\r\n" +
                "  timeout /t 1 /nobreak >nul\r\n" +
                "  goto retry\r\n" +
                ")\r\n" +
                "start \"\" \"" + currentExe + "\"\r\n" +
                "del \"%~f0\"\r\n";
            File.WriteAllText(scriptPath, script, Encoding.ASCII);

            Process.Start(new ProcessStartInfo
            {
                FileName = "cmd.exe",
                Arguments = "/c \"" + scriptPath + "\"",
                CreateNoWindow = true,
                UseShellExecute = false
            });
        }

        private static string NormalizeVersion(string v)
        {
            v = (v ?? "1.0.0").Trim().TrimStart('v', 'V');
            int plus = v.IndexOf('+');
            if (plus > 0) v = v.Substring(0, plus);
            int dash = v.IndexOf('-');
            if (dash > 0) v = v.Substring(0, dash);
            return v;
        }

        private static string ComputeSha256(string path)
        {
            using (var sha = SHA256.Create())
            using (var fs = File.OpenRead(path))
            {
                byte[] hash = sha.ComputeHash(fs);
                var sb = new StringBuilder(hash.Length * 2);
                foreach (byte b in hash) sb.Append(b.ToString("x2"));
                return sb.ToString();
            }
        }
    }
}
