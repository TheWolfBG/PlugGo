using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using PlugGo.Models.AiAssistant;
using PlugGo.Services.AiAssistant;
using Xunit;

namespace PlugGo.Tests.Services
{
    public class AiAssistantServiceTests
    {
        private AiAssistantService CreateService(string? apiKey = null)
        {
            var services = new ServiceCollection();

            services.AddMemoryCache();
            services.AddHttpClient();

            var configDict = new Dictionary<string, string?>
            {
                ["OpenAI:ApiKey"] = apiKey,
                ["OpenAI:Model"] = "gpt-5-mini"
            };

            IConfiguration config = new ConfigurationBuilder()
                .AddInMemoryCollection(configDict!)
                .Build();

            var env = new FakeEnv();

            var provider = services.BuildServiceProvider();

            return new AiAssistantService(
                env,
                config,
                provider.GetRequiredService<IHttpClientFactory>(),
                provider.GetRequiredService<IMemoryCache>()
            );
        }

        // =============================
        // QUICK QUESTIONS
        // =============================

        [Fact]
        public void GetQuickQuestions_ReturnsExpectedCount()
        {
            var service = CreateService();

            var result = service.GetQuickQuestions();

            Assert.NotNull(result);
            Assert.Equal(5, result.Count);
        }

        // =============================
        // EMPTY MESSAGE
        // =============================

        [Fact]
        public async Task AskAsync_EmptyMessage_ReturnsPrompt()
        {
            var service = CreateService();

            var response = await service.AskAsync(
                new AiChatRequest { Message = "" },
                new AiUserContext()
            );

            Assert.Contains("Напиши въпрос", response.Answer);
        }

        // =============================
        // QUICK MODE (KB)
        // =============================

        [Fact]
        public async Task AskAsync_Quick_KbMatch_ReturnsAnswer()
        {
            var service = CreateService();

            var response = await service.AskAsync(
                new AiChatRequest
                {
                    Message = "Каква е разликата между Type 2 и CCS?",
                    IsQuick = true
                },
                new AiUserContext()
            );

            Assert.NotNull(response.Answer);
            Assert.NotEmpty(response.Answer);
        }

        [Fact]
        public async Task AskAsync_Quick_NoMatch_ReturnsFallback()
        {
            var service = CreateService();

            var response = await service.AskAsync(
                new AiChatRequest
                {
                    Message = "някакъв странен въпрос",
                    IsQuick = true
                },
                new AiUserContext()
            );

            Assert.Contains("Нямам готов отговор", response.Answer);
        }

        // =============================
        // NO API KEY
        // =============================

        [Fact]
        public async Task AskAsync_NoApiKey_ReturnsWarning()
        {
            var service = CreateService(null);

            var response = await service.AskAsync(
                new AiChatRequest { Message = "Какво е CCS?" },
                new AiUserContext()
            );

            Assert.Contains("AI ключът не е активиран", response.Answer);
        }

        // =============================
        // CONTEXT FORMATTER
        // =============================

        [Fact]
        public void BuildContextText_WithFullData_ReturnsFormattedText()
        {
            var ctx = new AiUserContext
            {
                FullName = "Ivan Ivanov",
                City = "Burgas",
                VehicleBrand = "Tesla",
                VehicleModel = "Model 3",
                VehicleYear = 2022,
                PreferredConnectors = new List<string> { "CCS" }
            };

            var result = AiUserContextFormatter.BuildContextText(ctx);

            Assert.Contains("Ivan Ivanov", result);
            Assert.Contains("Burgas", result);
            Assert.Contains("Tesla", result);
            Assert.Contains("Model 3", result);
            Assert.Contains("CCS", result);
        }

        // =============================
        // NORMALIZE KEY (private method)
        // =============================

        [Fact]
        public void NormalizeKey_RemovesSymbolsAndNormalizes()
        {
            var method = typeof(AiAssistantService)
                .GetMethod("NormalizeKey", BindingFlags.NonPublic | BindingFlags.Static);

            var result = method!.Invoke(null, new object[] { "Type 2 vs CCS!!!" }) as string;

            Assert.Equal("type2 vs ccs", result);
        }

        // =============================
        // FAKE ENV (FIXED!)
        // =============================

        private class FakeEnv : IWebHostEnvironment
        {
            public string EnvironmentName { get; set; } = "Development";
            public string ApplicationName { get; set; } = "Test";

            public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
            public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();

            public string WebRootPath { get; set; } = AppContext.BaseDirectory;
            public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
        }
    }
}