using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Threading.Tasks;
using Windows.Globalization;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Windows.Storage.Streams;

namespace SebFull.Capture
{
    /// <summary>
    /// Chuyển đổi Bitmap chụp màn hình thành văn bản bằng Windows.Media.Ocr (WinRT có sẵn trên Windows 10/11).
    /// </summary>
    public static class WinOcrHelper
    {
        public static async Task<string> RecognizeBitmapAsync(Bitmap bitmap)
        {
            if (bitmap == null) return string.Empty;

            OcrEngine engine = CreateEngine();
            if (engine == null) return string.Empty;

            using (var ms = new MemoryStream())
            {
                bitmap.Save(ms, ImageFormat.Png);
                ms.Position = 0;

                using (IRandomAccessStream ras = ms.AsRandomAccessStream())
                {
                    BitmapDecoder decoder = await BitmapDecoder.CreateAsync(ras);
                    using (SoftwareBitmap swBmp = await decoder.GetSoftwareBitmapAsync())
                    {
                        OcrResult result = await engine.RecognizeAsync(swBmp);
                        return (result != null ? result.Text : string.Empty)?.Trim() ?? string.Empty;
                    }
                }
            }
        }

        private static OcrEngine CreateEngine()
        {
            OcrEngine engine = OcrEngine.TryCreateFromUserProfileLanguages();
            if (engine != null) return engine;

            foreach (string tag in new[] { "vi", "en-US", "en" })
            {
                try
                {
                    var lang = new Language(tag);
                    if (OcrEngine.IsLanguageSupported(lang))
                        return OcrEngine.TryCreateFromLanguage(lang);
                }
                catch
                {
                }
            }
            return null;
        }
    }
}
