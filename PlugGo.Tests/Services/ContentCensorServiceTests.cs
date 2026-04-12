using System.Threading.Tasks;
using PlugGo.Models.Forum;
using PlugGo.Services;
using PlugGo.Tests.Common;
using Xunit;

namespace PlugGo.Tests.Services
{
    public class ContentCensorServiceTests
    {
        [Fact]
        public async Task CensorAsync_WhenTextIsNull_ReturnsEmptyString()
        {
            using var db = TestDbFactory.CreateDbContext();
            var service = new ContentCensorService(db);

            var result = await service.CensorAsync(null);

            Assert.Equal(string.Empty, result);
        }

        [Fact]
        public async Task CensorAsync_WhenNoActiveRules_ReturnsOriginalText()
        {
            using var db = TestDbFactory.CreateDbContext();
            db.ForbiddenWords.Add(new ForbiddenWord
            {
                Word = "badword",
                IsActive = false
            });
            await db.SaveChangesAsync();

            var service = new ContentCensorService(db);

            var input = "This contains badword.";
            var result = await service.CensorAsync(input);

            Assert.Equal(input, result);
        }

        [Fact]
        public async Task CensorAsync_WhenIgnoreCaseIsTrue_CensorsWordCaseInsensitive()
        {
            using var db = TestDbFactory.CreateDbContext();
            db.ForbiddenWords.Add(new ForbiddenWord
            {
                Word = "badword",
                IsActive = true,
                IgnoreCase = true,
                MatchWholeWord = true
            });
            await db.SaveChangesAsync();

            var service = new ContentCensorService(db);

            var result = await service.CensorAsync("This BADWORD is forbidden.");

            Assert.Equal("This ******* is forbidden.", result);
        }

        [Fact]
        public async Task CensorAsync_WhenMatchWholeWordIsTrue_DoesNotCensorInsideAnotherWord()
        {
            using var db = TestDbFactory.CreateDbContext();
            db.ForbiddenWords.Add(new ForbiddenWord
            {
                Word = "bad",
                IsActive = true,
                IgnoreCase = true,
                MatchWholeWord = true
            });
            await db.SaveChangesAsync();

            var service = new ContentCensorService(db);

            var result = await service.CensorAsync("bad badminton");

            Assert.Equal("*** badminton", result);
        }

        [Fact]
        public async Task CensorAsync_WhenMatchWholeWordIsFalse_CensorsInsideAnotherWord()
        {
            using var db = TestDbFactory.CreateDbContext();
            db.ForbiddenWords.Add(new ForbiddenWord
            {
                Word = "bad",
                IsActive = true,
                IgnoreCase = true,
                MatchWholeWord = false
            });
            await db.SaveChangesAsync();

            var service = new ContentCensorService(db);

            var result = await service.CensorAsync("bad badminton");

            Assert.Equal("*** ***minton", result);
        }

        [Fact]
        public async Task CensorAsync_WhenLongerWordExists_AppliesLongerRuleFirst()
        {
            using var db = TestDbFactory.CreateDbContext();
            db.ForbiddenWords.AddRange(
                new ForbiddenWord
                {
                    Word = "bad",
                    IsActive = true,
                    IgnoreCase = true,
                    MatchWholeWord = false
                },
                new ForbiddenWord
                {
                    Word = "badword",
                    IsActive = true,
                    IgnoreCase = true,
                    MatchWholeWord = false
                });
            await db.SaveChangesAsync();

            var service = new ContentCensorService(db);

            var result = await service.CensorAsync("badword");

            Assert.Equal("*******", result);
        }

        [Fact]
        public async Task RenderPublicHtmlAsync_EncodesHtml_AndReplacesNewLines()
        {
            using var db = TestDbFactory.CreateDbContext();
            db.ForbiddenWords.Add(new ForbiddenWord
            {
                Word = "bad",
                IsActive = true,
                IgnoreCase = true,
                MatchWholeWord = true
            });
            await db.SaveChangesAsync();

            var service = new ContentCensorService(db);

            var input = "<script>\nbad";
            var result = await service.RenderPublicHtmlAsync(input);

            Assert.Contains("&lt;script&gt;", result);
            Assert.Contains("<br/>", result);
            Assert.Contains("***", result);
            Assert.DoesNotContain("<script>", result);
        }

        [Fact]
        public async Task RenderPrivilegedHtmlAsync_HighlightsForbiddenWords_ButKeepsOriginalText()
        {
            using var db = TestDbFactory.CreateDbContext();
            db.ForbiddenWords.Add(new ForbiddenWord
            {
                Word = "bad",
                IsActive = true,
                IgnoreCase = true,
                MatchWholeWord = true
            });
            await db.SaveChangesAsync();

            var service = new ContentCensorService(db);

            var result = await service.RenderPrivilegedHtmlAsync("This is bad.");

            Assert.Contains("<span class=\"fw-hit\">bad</span>", result);
            Assert.DoesNotContain("***", result);
        }

        [Fact]
        public async Task RenderPrivilegedHtmlAsync_EncodesHtmlBeforeHighlighting()
        {
            using var db = TestDbFactory.CreateDbContext();
            db.ForbiddenWords.Add(new ForbiddenWord
            {
                Word = "script",
                IsActive = true,
                IgnoreCase = true,
                MatchWholeWord = true
            });
            await db.SaveChangesAsync();

            var service = new ContentCensorService(db);

            var result = await service.RenderPrivilegedHtmlAsync("<script>alert(1)</script>");

            Assert.Contains("&lt;<span class=\"fw-hit\">script</span>&gt;", result);
            Assert.DoesNotContain("<script>", result);
        }

        [Fact]
        public async Task RenderPrivilegedHtmlAsync_WhenTextIsNull_ReturnsEmptyString()
        {
            using var db = TestDbFactory.CreateDbContext();
            var service = new ContentCensorService(db);

            var result = await service.RenderPrivilegedHtmlAsync(null);

            Assert.Equal(string.Empty, result);
        }
    }
}