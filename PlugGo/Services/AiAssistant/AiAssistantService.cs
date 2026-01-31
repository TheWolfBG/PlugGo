using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Caching.Memory;
using PlugGo.Models.AiAssistant;

namespace PlugGo.Services.AiAssistant
{
    public class AiAssistantService : IAiAssistantService
    {
        private readonly IWebHostEnvironment _env;
        private readonly IConfiguration _config;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly IMemoryCache _cache;

        private readonly List<AiKbItem> _kb;

        public AiAssistantService(
            IWebHostEnvironment env,
            IConfiguration config,
            IHttpClientFactory httpClientFactory,
            IMemoryCache cache)
        {
            _env = env;
            _config = config;
            _httpClientFactory = httpClientFactory;
            _cache = cache;

            _kb = LoadKnowledgeBase();
        }

        public IReadOnlyList<string> GetQuickQuestions()
        {
            return new List<string>
            {
                "Каква е разликата между Type 2 и CCS?",
                "Какво означава AC срещу DC зареждане?",
                "Какво е CHAdeMO?",
                "Какво е Schuko и кога има смисъл?",
                "Кой конектор е най-бърз?"
            };
        }

        public async Task<AiChatResponse> AskAsync(AiChatRequest request)
        {
            var userText = (request.Message ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(userText))
            {
                return new AiChatResponse
                {
                    Answer = "Напиши въпрос или избери шаблон отдолу.",
                    Suggestions = GetQuickQuestions().ToList()
                };
            }

            var apiKey = _config["OpenAI:ApiKey"];
            var model = _config["OpenAI:Model"] ?? "gpt-5-mini";
            var hasApi = !string.IsNullOrWhiteSpace(apiKey);

            // 0) Ако въпросът е "избор/не знам кой конектор" -> директно OpenAI (ако има ключ)
            if (hasApi && IsConnectorSelectionIntent(userText))
            {
                return await AskOpenAiWithCacheAsync(apiKey!, model, request);
            }

            // 1) Опит с KB (безплатно, бързо)
            var kbResult = TryAnswerFromKb(request);

            // Ако има KB match -> връщаме го
            if (kbResult != null)
            {
                return kbResult;
            }

            // 2) Ако няма KB match -> OpenAI (ако има ключ)
            if (hasApi)
            {
                return await AskOpenAiWithCacheAsync(apiKey!, model, request);
            }

            // 3) Няма ключ - оставаме в KB режим
            return new AiChatResponse
            {
                Answer = "Не съм сигурен, че разбирам точно. Опитай с въпрос за Type 2, CCS, CHAdeMO, Schuko или за AC/DC зареждане.",
                Suggestions = GetQuickQuestions().ToList()
            };
        }

        private async Task<AiChatResponse> AskOpenAiWithCacheAsync(string apiKey, string model, AiChatRequest request)
        {
            var userText = (request.Message ?? string.Empty).Trim();

            var cacheKey = "ai_openai_" + Normalize(userText);
            if (_cache.TryGetValue(cacheKey, out AiChatResponse? cached) && cached != null)
            {
                return cached;
            }

            var aiAnswer = await AskOpenAiAsync(apiKey, model, request);

            _cache.Set(cacheKey, aiAnswer, TimeSpan.FromHours(24));
            return aiAnswer;
        }

        private static bool IsConnectorSelectionIntent(string text)
        {
            var t = text.ToLowerInvariant();

            // Типични изречения на потребител, който НЕ знае какво му трябва
            if (t.Contains("не знам") && (t.Contains("конектор") || t.Contains("букса")))
                return true;

            if (t.Contains("какъв") && (t.Contains("конектор") || t.Contains("букса")))
                return true;

            if (t.Contains("кой") && (t.Contains("конектор") || t.Contains("букса")))
                return true;

            if (t.Contains("какъв ми трябва") || t.Contains("кой ми трябва"))
                return true;

            // Често срещано: "имам електромобил" + "помогни" / "не знам"
            if (t.Contains("имам") && (t.Contains("електромобил") || t.Contains("ev")) && (t.Contains("не знам") || t.Contains("помогни") || t.Contains("помогнете")))
                return true;

            return false;
        }

        private AiChatResponse? TryAnswerFromKb(AiChatRequest request)
        {
            var userText = (request.Message ?? string.Empty).Trim();
            var normalized = Normalize(userText);
            var tokens = Tokenize(normalized);

            AiKbItem? best = null;
            var bestScore = 0;

            foreach (var item in _kb)
            {
                var score = Score(tokens, item);

                if (score > bestScore)
                {
                    bestScore = score;
                    best = item;
                }
            }

            if (best != null && bestScore >= 2)
            {
                var answer = best.Answer;

                if (!string.IsNullOrWhiteSpace(request.ConnectorType))
                {
                    answer += $" (Контекст: избран конектор: {request.ConnectorType})";
                }
                if (request.PowerKw.HasValue)
                {
                    answer += $" (Мощност: {request.PowerKw.Value} kW)";
                }

                return new AiChatResponse
                {
                    Answer = answer,
                    MatchedTopicId = best.Id,
                    Suggestions = GetQuickQuestions().ToList()
                };
            }

            return null;
        }

        private async Task<AiChatResponse> AskOpenAiAsync(string apiKey, string model, AiChatRequest request)
        {
            var userText = (request.Message ?? string.Empty).Trim();

            var systemPrompt =
                "Ти си AI помощник в уеб приложение PlugGo за зарядни станции и конектори за електромобили. " +
                "Отговаряй на български, кратко и ясно, като обясняваш като за начинаещ. " +
                "Когато потребителят пита кой конектор му трябва: първо задай 1-2 уточняващи въпроса (марка/модел/година или как изглежда портът), после обясни AC (Type 2) и DC (CCS/CHAdeMO) според случая. " +
                "Фокусирай се върху: Type 2, CCS (Combo 2), CHAdeMO, Schuko, AC/DC, kW, време за зареждане. " +
                "Ако въпросът е извън темата за зареждане/конектори, учтиво пренасочи към темата.";

            var context = new StringBuilder();
            if (!string.IsNullOrWhiteSpace(request.ConnectorType))
                context.AppendLine($"Избран конектор: {request.ConnectorType}");
            if (request.IsDc.HasValue)
                context.AppendLine($"DC: {request.IsDc.Value}");
            if (request.PowerKw.HasValue)
                context.AppendLine($"Мощност: {request.PowerKw.Value} kW");

            var finalUserMessage = userText;
            if (context.Length > 0)
            {
                finalUserMessage =
                    "Контекст:\n" + context.ToString().Trim() + "\n\n" +
                    "Въпрос:\n" + userText;
            }

            var payload = new
            {
                model = model,
                temperature = 0.3,
                max_tokens = 450,
                messages = new object[]
                {
                    new { role = "system", content = systemPrompt },
                    new { role = "user", content = finalUserMessage }
                }
            };

            var json = JsonSerializer.Serialize(payload);

            var client = _httpClientFactory.CreateClient();
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);

            using var httpContent = new StringContent(json, Encoding.UTF8, "application/json");

            using var resp = await client.PostAsync("https://api.openai.com/v1/chat/completions", httpContent);
            if (!resp.IsSuccessStatusCode)
            {
                var err = await resp.Content.ReadAsStringAsync();

                return new AiChatResponse
                {
                    Answer = $"AI error {((int)resp.StatusCode)}: {err}",
                    Suggestions = GetQuickQuestions().ToList()
                };
            }


            var body = await resp.Content.ReadAsStringAsync();

            using var doc = JsonDocument.Parse(body);
            var root = doc.RootElement;

            var text = root
                .GetProperty("choices")[0]
                .GetProperty("message")
                .GetProperty("content")
                .GetString();

            text ??= "Нямам отговор в момента.";

            return new AiChatResponse
            {
                Answer = text.Trim(),
                Suggestions = GetQuickQuestions().ToList()
            };
        }

        private List<AiKbItem> LoadKnowledgeBase()
        {
            var path = Path.Combine(_env.ContentRootPath, "Data", "AiKnowledge", "ai_kb_bg.json");
            if (!File.Exists(path))
            {
                return new List<AiKbItem>();
            }

            var json = File.ReadAllText(path);
            var items = JsonSerializer.Deserialize<List<AiKbItem>>(json, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });

            return items ?? new List<AiKbItem>();
        }

        private static int Score(List<string> tokens, AiKbItem item)
        {
            var score = 0;
            foreach (var t in tokens)
            {
                if (item.Title.Contains(t, StringComparison.OrdinalIgnoreCase))
                {
                    score += 2;
                }

                foreach (var tag in item.Tags)
                {
                    if (tag.Contains(t, StringComparison.OrdinalIgnoreCase) || t.Contains(tag, StringComparison.OrdinalIgnoreCase))
                    {
                        score += 1;
                    }
                }
            }
            return score;
        }

        private static string Normalize(string text)
        {
            return text.ToLowerInvariant();
        }

        private static List<string> Tokenize(string text)
        {
            var separators = new[] { ' ', '.', ',', '!', '?', ':', ';', '-', '_', '/', '\\', '(', ')', '[', ']', '"' };
            return text
                .Split(separators, StringSplitOptions.RemoveEmptyEntries)
                .Select(x => x.Trim())
                .Where(x => x.Length >= 2)
                .ToList();
        }
    }
}
