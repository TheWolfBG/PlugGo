using Microsoft.EntityFrameworkCore;
using PlugGo.Data;
using PlugGo.Models.Forum;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace PlugGo.Services
{
    public class ContentCensorService : IContentCensorService
    {
        private readonly ApplicationDbContext _db;

        // маркери за безопасно “обграждане” преди HTML encode
        private const string OPEN = "__FW_OPEN__";
        private const string CLOSE = "__FW_CLOSE__";

        public ContentCensorService(ApplicationDbContext db)
        {
            _db = db;
        }

        public async Task<string> CensorAsync(string? text)
        {
            if (string.IsNullOrWhiteSpace(text))
                return text ?? string.Empty;

            var rules = await LoadRulesAsync();
            if (rules.Count == 0) return text;

            var result = text;

            foreach (var r in rules)
            {
                if (string.IsNullOrWhiteSpace(r.Word)) continue;

                var pattern = BuildPattern(r.Word, r.MatchWholeWord);
                var options = RegexOptions.CultureInvariant | RegexOptions.Multiline;
                if (r.IgnoreCase) options |= RegexOptions.IgnoreCase;

                result = Regex.Replace(result, pattern, m => new string('*', m.Value.Length), options);
            }

            return result;
        }

        public async Task<string> RenderPublicHtmlAsync(string? text)
        {
            var censored = await CensorAsync(text);
            var encoded = WebUtility.HtmlEncode(censored);
            return encoded.Replace("\n", "<br/>");
        }

        public async Task<string> RenderPrivilegedHtmlAsync(string? text)
        {
            if (string.IsNullOrWhiteSpace(text))
                return string.Empty;

            var rules = await LoadRulesAsync();
            if (rules.Count == 0)
            {
                var onlyEncode = WebUtility.HtmlEncode(text);
                return onlyEncode.Replace("\n", "<br/>");
            }

            // 1) Маркираме забранените думи в RAW текста с маркери
            var marked = text;

            foreach (var r in rules)
            {
                if (string.IsNullOrWhiteSpace(r.Word)) continue;

                var pattern = BuildPattern(r.Word, r.MatchWholeWord);
                var options = RegexOptions.CultureInvariant | RegexOptions.Multiline;
                if (r.IgnoreCase) options |= RegexOptions.IgnoreCase;

                // обграждаме само намереното, не го променяме
                marked = Regex.Replace(marked, pattern, m => $"{OPEN}{m.Value}{CLOSE}", options);
            }

            // 2) HTML encode целия текст (за XSS безопасност)
            var encoded = WebUtility.HtmlEncode(marked);

            // 3) Връщаме marker-ите в HTML span
            encoded = encoded
                .Replace(OPEN, "<span class=\"fw-hit\">")
                .Replace(CLOSE, "</span>");

            // 4) Нов ред -> <br/>
            return encoded.Replace("\n", "<br/>");
        }

        private async Task<List<ForbiddenWord>> LoadRulesAsync()
        {
            return await _db.ForbiddenWords
                .AsNoTracking()
                .Where(x => x.IsActive)
                .OrderByDescending(x => x.Word.Length) // по-дългите първо (по-добро маркиране)
                .ToListAsync();
        }

        private static string BuildPattern(string word, bool wholeWord)
        {
            var escaped = Regex.Escape((word ?? string.Empty).Trim());

            if (!wholeWord)
                return escaped;

            // boundary за кирилица/латиница/цифри: не позволява match в средата на дума
            return $@"(?<![\p{{L}}\p{{Nd}}_]){escaped}(?![\p{{L}}\p{{Nd}}_])";
        }
    }
}
