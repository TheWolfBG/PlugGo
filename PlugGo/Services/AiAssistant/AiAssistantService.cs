using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Caching.Memory;
using PlugGo.Models.AiAssistant;

namespace PlugGo.Services.AiAssistant
{
    public class AiAssistantService : IAiAssistantService
    {
        private readonly IConfiguration _config;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly IMemoryCache _cache;

        private readonly Dictionary<string, AiKbItem> _kbExact;

        private const string DefaultModel = "gpt-5-mini";

        public AiAssistantService(
            IWebHostEnvironment env,
            IConfiguration config,
            IHttpClientFactory httpClientFactory,
            IMemoryCache cache)
        {
            _config = config;
            _httpClientFactory = httpClientFactory;
            _cache = cache;

            _kbExact = LoadKnowledgeBaseExact(env);
        }

        public List<string> GetQuickQuestions()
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

        public async Task<AiChatResponse> AskAsync(AiChatRequest request, AiUserContext userContext)
        {
            var userText = (request.Message ?? string.Empty).Trim();

            if (string.IsNullOrWhiteSpace(userText))
            {
                return new AiChatResponse
                {
                    Answer = "Напиши въпрос или избери шаблон отдолу.",
                    Suggestions = GetQuickQuestions()
                };
            }

            // 1) Quick (бутоните) -> САМО готов отговор от KB (никакъв OpenAI, никакви рандом неща)
            if (request.IsQuick)
            {
                var kb = TryAnswerFromKbExact(userText);
                if (kb != null)
                    return kb;

                return new AiChatResponse
                {
                    Answer = "Нямам готов отговор за този шаблон. Провери дали в ai_kb_bg.json има item с Title точно като текста на бутона.",
                    Suggestions = GetQuickQuestions()
                };
            }

            // 2) Всичко друго -> AI router + (ако е EV) ChatGPT
            var apiKey = _config["OpenAI:ApiKey"];
            var model = _config["OpenAI:Model"] ?? DefaultModel;

            if (string.IsNullOrWhiteSpace(apiKey))
            {
                return new AiChatResponse
                {
                    Answer = "AI ключът не е активиран. В момента мога да отговарям само на готовите въпроси (бутоните).",
                    Suggestions = GetQuickQuestions()
                };
            }

            // Router (LLM) решава какво е питането, без hardcoded keyword логика в кода
            var route = await RouteWithAiAsync(apiKey!, model, userText, userContext);

            if (route.IsAboutPlugGo)
            {
                return new AiChatResponse
                {
                    Answer = BuildAboutPlugGoAnswer(),
                    Suggestions = new List<string>
                    {
                        "Каква е разликата между Type 2 и CCS?",
                        "Какво означава AC срещу DC зареждане?"
                    }
                };
            }

            if (route.Category == "OFFTOPIC")
            {
                return new AiChatResponse
                {
                    Answer = "Този AI помощник е само за електромобили и зареждане (ЕПС): конектори, AC/DC, мощности (kW), време за зареждане, батерии, пробег и общи въпроси за зареждане.",
                    Suggestions = GetQuickQuestions()
                };
            }

            if (route.Category == "PROFILE")
            {
                // Router гарантира, че е изрично питане за профила.
                return new AiChatResponse
                {
                    Answer = AnswerProfileByField(route.ProfileField, userContext),
                    Suggestions = new List<string>()
                };
            }

            // EV domain -> ChatGPT
            return await AskOpenAiWithCacheAsync(apiKey!, model, userText, userContext);
        }

        // =============================
        // KB exact (Quick buttons only)
        // =============================

        private AiChatResponse? TryAnswerFromKbExact(string question)
        {
            var key = NormalizeKey(question);

            if (_kbExact.TryGetValue(key, out var item))
            {
                return new AiChatResponse
                {
                    Answer = item.Answer,
                    MatchedTopicId = item.Id,
                    Suggestions = GetQuickQuestions()
                };
            }

            return null;
        }

        private static Dictionary<string, AiKbItem> LoadKnowledgeBaseExact(IWebHostEnvironment env)
        {
            var items = LoadKnowledgeBaseList(env);
            var map = new Dictionary<string, AiKbItem>(StringComparer.OrdinalIgnoreCase);

            foreach (var it in items)
            {
                if (!string.IsNullOrWhiteSpace(it.Title))
                {
                    var key = NormalizeKey(it.Title);
                    if (!map.ContainsKey(key))
                        map[key] = it;
                }
            }

            return map;
        }

        private static List<AiKbItem> LoadKnowledgeBaseList(IWebHostEnvironment env)
        {
            var path = Path.Combine(env.ContentRootPath, "Data", "AiKnowledge", "ai_kb_bg.json");
            if (!File.Exists(path))
                return new List<AiKbItem>();

            var json = File.ReadAllText(path);
            var items = JsonSerializer.Deserialize<List<AiKbItem>>(json, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });

            return items ?? new List<AiKbItem>();
        }

        // =============================
        // PROFILE answers (only when router says PROFILE)
        // =============================

        private static string AnswerProfileByField(string? field, AiUserContext ctx)
        {
            var f = (field ?? string.Empty).Trim().ToLowerInvariant();

            if (f == "name")
            {
                if (!string.IsNullOrWhiteSpace(ctx.FullName))
                    return "В профила ти е записано име: " + ctx.FullName + ".";
                return "В профила ти няма записано име.";
            }

            if (f == "city")
            {
                if (!string.IsNullOrWhiteSpace(ctx.City))
                    return "В профила ти е записан град: " + ctx.City + ".";
                return "В профила ти няма записан град.";
            }

            if (f == "connectors")
            {
                if (ctx.PreferredConnectors != null && ctx.PreferredConnectors.Count > 0)
                    return "В профила ти са записани конектори: " + string.Join(", ", ctx.PreferredConnectors) + ".";
                return "В профила ти няма избрани конектори.";
            }

            // default: car
            var car = BuildVehicleShort(ctx);
            if (!string.IsNullOrWhiteSpace(car))
                return "Твоята кола (по профил) е: " + car + ".";
            return "В профила ти няма попълнена кола.";
        }

        private static string BuildVehicleShort(AiUserContext ctx)
        {
            var parts = new List<string>();

            if (!string.IsNullOrWhiteSpace(ctx.VehicleBrand))
                parts.Add(ctx.VehicleBrand);

            if (!string.IsNullOrWhiteSpace(ctx.VehicleModel))
                parts.Add(ctx.VehicleModel);

            if (ctx.VehicleYear.HasValue)
                parts.Add(ctx.VehicleYear.Value.ToString());

            if (!string.IsNullOrWhiteSpace(ctx.VehicleTrim))
                parts.Add(ctx.VehicleTrim);

            if (parts.Count == 0 && !string.IsNullOrWhiteSpace(ctx.VehicleType))
                parts.Add(ctx.VehicleType);

            return string.Join(" ", parts).Trim();
        }

        // =============================
        // About PlugGo
        // =============================

        private static string BuildAboutPlugGoAnswer()
        {
            return
                "PlugGo е уеб приложение, разработено от ученик като дипломен проект, с цел да улесни собствениците на електрически превозни средства. " +
                "Приложението помага за откриване и използване на зарядни станции, ориентиране в теми като конектори (Type 2, CCS2), AC/DC и мощности (kW), " +
                "и подпомага „образоването“ относно електромобилите чрез ясни обяснения и примери. " +
                "Освен това позволява комуникация между потребители чрез форум – въпроси, мнения и споделен опит.";
        }

        // =============================
        // AI Router (LLM classifier)
        // =============================

        private sealed class AiRouteResult
        {
            public string Category { get; set; } = "EV"; // PROFILE / EV / OFFTOPIC
            public string? ProfileField { get; set; } // car / name / city / connectors / null
            public bool IsAboutPlugGo { get; set; }
        }

        private async Task<AiRouteResult> RouteWithAiAsync(string apiKey, string model, string userText, AiUserContext userContext)
        {
            // Cache by question only (router should be independent from profile)
            var cacheKey = "ai_route_" + NormalizeKey(userText);
            if (_cache.TryGetValue(cacheKey, out AiRouteResult? cached) && cached != null)
                return cached;

            // Minimal profile hints for router (so it can detect if user is asking "my car/name/city/connectors")
            var profileSummary = BuildSmallProfileSummary(userContext);

            var system =
                "Ти си classifier (router) за AI помощник в PlugGo. " +
                "Трябва да класифицираш потребителския въпрос в една от категориите: PROFILE, EV, OFFTOPIC. " +
                "PROFILE избирай САМО ако потребителят изрично пита за СВОЯ профилни данни (напр. моето име, моят град, моята кола, моите конектори, в профила ми). " +
                "Ако потребителят просто напише модел кола (например 'VW Passat B5.5') или пита за конкретен модел кола, това НЕ е PROFILE, а EV. " +
                "EV е за електромобили и зареждане: конектори, AC/DC, kW, време за зареждане, батерии, пробег, модели ЕПС, разлика между стандарти. " +
                "OFFTOPIC е всичко извън тези теми. " +
                "Ако въпросът е за PlugGo като приложение (описание/мнение/какво е PlugGo), сложи IsAboutPlugGo=true. " +
                "Върни САМО JSON точно в този формат:\n" +
                "{\"Category\":\"PROFILE|EV|OFFTOPIC\",\"ProfileField\":\"car|name|city|connectors|null\",\"IsAboutPlugGo\":true|false}";

            var userMsg = new StringBuilder();
            if (!string.IsNullOrWhiteSpace(profileSummary))
            {
                userMsg.AppendLine("Контекст за профила (само за да разпознаеш PROFILE въпроси):");
                userMsg.AppendLine(profileSummary);
                userMsg.AppendLine();
            }

            userMsg.AppendLine("Въпрос:");
            userMsg.AppendLine(userText);

            var payload = new
            {
                model = model,
                temperature = 0,
                max_tokens = 140,
                messages = new object[]
                {
                    new { role = "system", content = system },
                    new { role = "user", content = userMsg.ToString().Trim() }
                }
            };

            var json = JsonSerializer.Serialize(payload);

            var client = _httpClientFactory.CreateClient();
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);

            using var httpContent = new StringContent(json, Encoding.UTF8, "application/json");
            using var resp = await client.PostAsync("https://api.openai.com/v1/chat/completions", httpContent);

            if (!resp.IsSuccessStatusCode)
            {
                // If router fails -> prefer EV (so it still answers EV questions)
                var fallback = new AiRouteResult { Category = "EV" };
                _cache.Set(cacheKey, fallback, TimeSpan.FromHours(6));
                return fallback;
            }

            var body = await resp.Content.ReadAsStringAsync();
            using var doc = JsonDocument.Parse(body);

            var content = doc.RootElement
                .GetProperty("choices")[0]
                .GetProperty("message")
                .GetProperty("content")
                .GetString();

            var parsed = ParseRouteJson(content);

            _cache.Set(cacheKey, parsed, TimeSpan.FromHours(6));
            return parsed;
        }

        private static string BuildSmallProfileSummary(AiUserContext ctx)
        {
            var parts = new List<string>();

            if (!string.IsNullOrWhiteSpace(ctx.FullName))
                parts.Add("Name: " + ctx.FullName);

            if (!string.IsNullOrWhiteSpace(ctx.City))
                parts.Add("City: " + ctx.City);

            var car = BuildVehicleShort(ctx);
            if (!string.IsNullOrWhiteSpace(car))
                parts.Add("Car: " + car);

            if (ctx.PreferredConnectors != null && ctx.PreferredConnectors.Count > 0)
                parts.Add("Connectors: " + string.Join(", ", ctx.PreferredConnectors));

            return string.Join("\n", parts).Trim();
        }

        private static AiRouteResult ParseRouteJson(string? content)
        {
            if (string.IsNullOrWhiteSpace(content))
                return new AiRouteResult { Category = "EV" };

            var text = content.Trim();
            var start = text.IndexOf('{');
            var end = text.LastIndexOf('}');
            if (start >= 0 && end > start)
                text = text.Substring(start, end - start + 1);

            try
            {
                var route = JsonSerializer.Deserialize<AiRouteResult>(text, new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                });

                if (route == null)
                    return new AiRouteResult { Category = "EV" };

                route.Category = (route.Category ?? "EV").Trim().ToUpperInvariant();
                route.ProfileField = string.IsNullOrWhiteSpace(route.ProfileField) ? null : route.ProfileField.Trim().ToLowerInvariant();

                if (route.Category != "PROFILE" && route.Category != "EV" && route.Category != "OFFTOPIC")
                    route.Category = "EV";

                if (route.Category != "PROFILE")
                    route.ProfileField = null;

                if (route.Category == "PROFILE")
                {
                    if (route.ProfileField != "car" && route.ProfileField != "name" && route.ProfileField != "city" && route.ProfileField != "connectors")
                        route.ProfileField = "car";
                }

                return route;
            }
            catch
            {
                return new AiRouteResult { Category = "EV" };
            }
        }

        // =============================
        // OpenAI Answering
        // =============================

        private async Task<AiChatResponse> AskOpenAiWithCacheAsync(string apiKey, string model, string userText, AiUserContext userContext)
        {
            var cacheKey = BuildAnswerCacheKey(userText, userContext);
            if (_cache.TryGetValue(cacheKey, out AiChatResponse? cached) && cached != null)
                return cached;

            var answer = await AskOpenAiAsync(apiKey, model, userText, userContext);
            _cache.Set(cacheKey, answer, TimeSpan.FromHours(24));
            return answer;
        }

        private static string BuildAnswerCacheKey(string userText, AiUserContext userContext)
        {
            var normalized = NormalizeKey(userText);

            var vehicle = string.Join('|', new[]
            {
                userContext.VehicleType ?? string.Empty,
                userContext.VehicleBrand ?? string.Empty,
                userContext.VehicleModel ?? string.Empty,
                userContext.VehicleYear?.ToString() ?? string.Empty,
                userContext.VehicleTrim ?? string.Empty
            });

            return "ai_ans_" + normalized + "_" + NormalizeKey(vehicle);
        }

        private async Task<AiChatResponse> AskOpenAiAsync(string apiKey, string model, string userText, AiUserContext userContext)
        {
            var ctx = AiUserContextFormatter.BuildContextText(userContext);

            var systemPrompt =
                "Ти си AI помощник в PlugGo (приложение за електромобили и зареждане). " +
                "Отговаряй на български, кратко, ясно и конкретно. " +
                "Отговаряй само по теми свързани с електромобили и зареждане (ЕПС): конектори, AC/DC, kW, време за зареждане, батерии, пробег, модели ЕПС. " +
                "Ако въпросът е извън ЕПС/зареждане – кажи, че не можеш да помогнеш извън тази тема. " +
                "Ако потребителят пита за конектор за конкретен автомобил: прецени дали автомобилът е електрически или plug-in хибрид. " +
                "Ако автомобилът е с двигател с вътрешно горене (не се зарежда) – кажи ясно: няма заряден конектор. " +
                "Не измисляй факти. Ако не си сигурен – задай 1 уточняващ въпрос. " +
                "Не предлагай станции „наблизо/около града“ и не прави локални препоръки.";

            var finalUser = new StringBuilder();

            if (!string.IsNullOrWhiteSpace(ctx))
            {
                finalUser.AppendLine("Профил на потребителя (ползвай само ако е релевантно):");
                finalUser.AppendLine(ctx);
                finalUser.AppendLine();
            }

            finalUser.AppendLine("Въпрос:");
            finalUser.AppendLine(userText);

            var payload = new
            {
                model = model,
                temperature = 0.2,
                max_tokens = 520,
                messages = new object[]
                {
                    new { role = "system", content = systemPrompt },
                    new { role = "user", content = finalUser.ToString().Trim() }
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
                    Suggestions = GetQuickQuestions()
                };
            }

            var body = await resp.Content.ReadAsStringAsync();
            using var doc = JsonDocument.Parse(body);

            var text = doc.RootElement
                .GetProperty("choices")[0]
                .GetProperty("message")
                .GetProperty("content")
                .GetString();

            text ??= "Нямам отговор в момента.";

            return new AiChatResponse
            {
                Answer = text.Trim(),
                Suggestions = GetQuickQuestions()
            };
        }

        // =============================
        // Key normalization (for KB exact match)
        // =============================

        private static string NormalizeKey(string text)
        {
            if (text == null)
                return string.Empty;

            var t = text.ToLowerInvariant().Trim();

            // normalize some spellings (only for matching KB titles)
            t = t.Replace("type-2", "type2");
            t = t.Replace("type 2", "type2");
            t = t.Replace("combo 2", "ccs2");
            t = t.Replace("combo2", "ccs2");

            var sb = new StringBuilder(t.Length);
            var prevSpace = false;

            foreach (var ch in t)
            {
                if (char.IsLetterOrDigit(ch))
                {
                    sb.Append(ch);
                    prevSpace = false;
                    continue;
                }

                if (char.IsWhiteSpace(ch))
                {
                    if (!prevSpace)
                    {
                        sb.Append(' ');
                        prevSpace = true;
                    }
                    continue;
                }
            }

            return sb.ToString().Trim();
        }
    }
}
