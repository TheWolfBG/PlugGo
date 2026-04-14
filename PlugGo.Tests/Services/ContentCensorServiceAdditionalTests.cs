using System;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using PlugGo.Data;
using PlugGo.Models.Forum;
using PlugGo.Services;
using Xunit;

namespace PlugGo.Tests.Services
{
    public class ContentCensorServiceAdditionalTests
    {
        [Fact]
        public async Task CensorAsync_NonWholeWord_MatchesInsideAnotherWord()
        {
            using var db = CreateDbContext();

            db.ForbiddenWords.Add(new ForbiddenWord
            {
                Word = "cat",
                MatchWholeWord = false,
                IgnoreCase = true,
                IsActive = true,
                CreatedUtc = DateTime.UtcNow
            });

            await db.SaveChangesAsync();

            var service = new ContentCensorService(db);

            var result = await service.CensorAsync("cat scatter bobcat");

            // ✅ ПРАВИЛНИЯТ резултат
            Assert.Equal("*** s***ter bob***", result);
        }

        [Fact]
        public async Task CensorAsync_CaseSensitiveRule_RespectsCase()
        {
            using var db = CreateDbContext();

            db.ForbiddenWords.Add(new ForbiddenWord
            {
                Word = "Test",
                MatchWholeWord = true,
                IgnoreCase = false,
                IsActive = true,
                CreatedUtc = DateTime.UtcNow
            });

            await db.SaveChangesAsync();

            var service = new ContentCensorService(db);

            var result = await service.CensorAsync("test Test TEST");

            // само точно "Test" трябва да се замени
            Assert.Equal("test **** TEST", result);
        }

        [Fact]
        public async Task RenderPublicHtmlAsync_EncodesHtml_And_ConvertsNewLines()
        {
            using var db = CreateDbContext();

            var service = new ContentCensorService(db);

            var result = await service.RenderPublicHtmlAsync("<b>hello</b>\nworld");

            Assert.Contains("&lt;b&gt;hello&lt;/b&gt;", result);
            Assert.Contains("<br/>", result);
        }

        [Fact]
        public async Task RenderPrivilegedHtmlAsync_WrapsForbiddenWordsInSpan()
        {
            using var db = CreateDbContext();

            db.ForbiddenWords.Add(new ForbiddenWord
            {
                Word = "bad",
                MatchWholeWord = true,
                IgnoreCase = true,
                IsActive = true,
                CreatedUtc = DateTime.UtcNow
            });

            await db.SaveChangesAsync();

            var service = new ContentCensorService(db);

            var result = await service.RenderPrivilegedHtmlAsync("This is a bad word.");

            Assert.Contains("<span class=\"fw-hit\">bad</span>", result);
        }

        private static ApplicationDbContext CreateDbContext()
        {
            var options = new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options;

            return new ApplicationDbContext(options);
        }
    }
}