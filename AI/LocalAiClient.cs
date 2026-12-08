using System;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace SebFull.AI
{
    public static class LocalAiClient
    {
        private static readonly HttpClient Http = new HttpClient { Timeout = TimeSpan.FromSeconds(45) };

        public static async Task<string> AskQuestionTextAsync(
            string endpointUrl, string modelName, string apiKey, string questionText)
        {
            if (string.IsNullOrWhiteSpace(questionText)) return string.Empty;

            string prompt =
                "Trả lời cực kỳ ngắn gọn câu hỏi sau.\n" +
                "- Nếu là trắc nghiệm: CHỈ ghi chữ cái đáp án (A, B, C, D) hoặc Đúng/Sai.\n" +
                "- Nếu là câu điền từ/chỗ trống: CHỈ ghi đúng cụm từ cần điền.\n" +
                "- Tuyệt đối không giải thích thêm.\n\n" +
                questionText;

            var payload = new
            {
                model = modelName,
                temperature = 0.1,
                messages = new[]
                {
                    new { role = "user", content = prompt }
                }
            };

            string jsonBody = JsonSerializer.Serialize(payload);
            using (var req = new HttpRequestMessage(HttpMethod.Post, endpointUrl))
            {
                req.Content = new StringContent(jsonBody, Encoding.UTF8, "application/json");
                if (!string.IsNullOrWhiteSpace(apiKey))
                {
                    req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey.Trim());
                }

                HttpResponseMessage resp = await Http.SendAsync(req).ConfigureAwait(false);
                resp.EnsureSuccessStatusCode();
                string raw = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
                return ParseChatCompletionContent(raw);
            }
        }

        private static string ParseChatCompletionContent(string json)
        {
            using (JsonDocument doc = JsonDocument.Parse(json))
            {
                JsonElement root = doc.RootElement;
                if (root.TryGetProperty("choices", out JsonElement choices) &&
                    choices.ValueKind == JsonValueKind.Array &&
                    choices.GetArrayLength() > 0)
                {
                    JsonElement msg = choices[0].GetProperty("message");
                    if (msg.TryGetProperty("content", out JsonElement content))
                    {
                        return ExtractShortAnswer(content.GetString() ?? string.Empty);
                    }
                }

                if (root.TryGetProperty("response", out JsonElement ollamaResp))
                {
                    return ExtractShortAnswer(ollamaResp.GetString() ?? string.Empty);
                }
            }
            return string.Empty;
        }

        public static string ExtractShortAnswer(string rawText)
        {
            if (string.IsNullOrWhiteSpace(rawText)) return string.Empty;
            string text = rawText.Trim();

            if (text.StartsWith("Gemini đã nói", StringComparison.OrdinalIgnoreCase))
                text = text.Substring("Gemini đã nói".Length).Trim();
            else if (text.StartsWith("Gemini said", StringComparison.OrdinalIgnoreCase))
                text = text.Substring("Gemini said".Length).Trim();

            string[] lines = text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (string rawLine in lines)
            {
                string line = Regex.Replace(
                    rawLine.Trim(),
                    @"^(?:Đáp\s*án|Dap\s*an|Answer)\s*(?:là|la|is)?\s*[:\-\*]*\s*",
                    string.Empty,
                    RegexOptions.IgnoreCase).Trim();

                Match m = Regex.Match(line, @"^([A-D])(?:\s*[\.\:\-\)]|\s*$)", RegexOptions.IgnoreCase);
                if (m.Success) return m.Groups[1].Value.ToUpperInvariant();

                if (line.StartsWith("Đúng", StringComparison.OrdinalIgnoreCase) ||
                    line.StartsWith("Dung", StringComparison.OrdinalIgnoreCase))
                    return "Đúng";

                if (line.StartsWith("Sai", StringComparison.OrdinalIgnoreCase))
                    return "Sai";
            }

            if (lines.Length > 0)
            {
                string first = Regex.Replace(
                    lines[0].Trim(' ', ':', '-', '*', '[', ']'),
                    @"^(?:Đáp\s*án|Dap\s*an|Answer)\s*(?:là|la|is)?\s*[:\-\*]*\s*",
                    string.Empty,
                    RegexOptions.IgnoreCase).Trim();
                if (!string.IsNullOrEmpty(first)) return first;
            }

            return text.Trim(' ', ':', '-', '*', '[', ']');
        }
    }
}
