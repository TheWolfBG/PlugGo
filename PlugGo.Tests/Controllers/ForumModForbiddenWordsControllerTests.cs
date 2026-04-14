using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PlugGo.Controllers;
using PlugGo.Data;
using PlugGo.Models.Forum;
using Xunit;

namespace PlugGo.Tests.Controllers
{
    public class ForumModForbiddenWordsControllerTests
    {
        [Fact]
        public async Task Index_DefaultTab_ReturnsOnlyActiveItems_AndExpectedView()
        {
            using var db = CreateDbContext();

            db.ForbiddenWords.AddRange(
                new ForbiddenWord
                {
                    Id = 1,
                    Word = "spam",
                    MatchWholeWord = true,
                    IgnoreCase = true,
                    IsActive = true,
                    CreatedUtc = DateTime.UtcNow.AddHours(-1)
                },
                new ForbiddenWord
                {
                    Id = 2,
                    Word = "offtopic",
                    MatchWholeWord = true,
                    IgnoreCase = true,
                    IsActive = false,
                    CreatedUtc = DateTime.UtcNow
                },
                new ForbiddenWord
                {
                    Id = 3,
                    Word = "toxic",
                    MatchWholeWord = false,
                    IgnoreCase = true,
                    IsActive = true,
                    CreatedUtc = DateTime.UtcNow.AddHours(-2)
                });

            await db.SaveChangesAsync();

            var controller = new ForumModForbiddenWordsController(db);

            var result = await controller.Index(null);

            var viewResult = Assert.IsType<ViewResult>(result);
            Assert.Equal("~/Views/ForumMod/ForbiddenWords.cshtml", viewResult.ViewName);

            var model = Assert.IsAssignableFrom<IEnumerable<ForbiddenWord>>(viewResult.Model).ToList();

            Assert.Equal(2, model.Count);
            Assert.All(model, x => Assert.True(x.IsActive));
            Assert.Equal(string.Empty, controller.ViewBag.Q);
            Assert.Equal("active", controller.ViewBag.Tab);
        }

        [Fact]
        public async Task Index_TabDisabled_ReturnsOnlyDisabledItems()
        {
            using var db = CreateDbContext();

            db.ForbiddenWords.AddRange(
                new ForbiddenWord
                {
                    Id = 1,
                    Word = "spam",
                    MatchWholeWord = true,
                    IgnoreCase = true,
                    IsActive = true,
                    CreatedUtc = DateTime.UtcNow.AddHours(-1)
                },
                new ForbiddenWord
                {
                    Id = 2,
                    Word = "offtopic",
                    MatchWholeWord = true,
                    IgnoreCase = true,
                    IsActive = false,
                    CreatedUtc = DateTime.UtcNow
                });

            await db.SaveChangesAsync();

            var controller = new ForumModForbiddenWordsController(db);

            var result = await controller.Index(null, "disabled");

            var viewResult = Assert.IsType<ViewResult>(result);
            var model = Assert.IsAssignableFrom<IEnumerable<ForbiddenWord>>(viewResult.Model).ToList();

            Assert.Single(model);
            Assert.False(model[0].IsActive);
            Assert.Equal("disabled", controller.ViewBag.Tab);
        }

        [Fact]
        public async Task Index_TabAll_ReturnsAllItems()
        {
            using var db = CreateDbContext();

            db.ForbiddenWords.AddRange(
                new ForbiddenWord
                {
                    Id = 1,
                    Word = "spam",
                    MatchWholeWord = true,
                    IgnoreCase = true,
                    IsActive = true,
                    CreatedUtc = DateTime.UtcNow.AddHours(-1)
                },
                new ForbiddenWord
                {
                    Id = 2,
                    Word = "offtopic",
                    MatchWholeWord = true,
                    IgnoreCase = true,
                    IsActive = false,
                    CreatedUtc = DateTime.UtcNow
                });

            await db.SaveChangesAsync();

            var controller = new ForumModForbiddenWordsController(db);

            var result = await controller.Index(null, "all");

            var viewResult = Assert.IsType<ViewResult>(result);
            var model = Assert.IsAssignableFrom<IEnumerable<ForbiddenWord>>(viewResult.Model).ToList();

            Assert.Equal(2, model.Count);
            Assert.Equal("all", controller.ViewBag.Tab);
        }

        [Fact]
        public async Task Index_WithUnknownTab_FallsBackToActive()
        {
            using var db = CreateDbContext();

            db.ForbiddenWords.AddRange(
                new ForbiddenWord
                {
                    Id = 1,
                    Word = "spam",
                    MatchWholeWord = true,
                    IgnoreCase = true,
                    IsActive = true,
                    CreatedUtc = DateTime.UtcNow.AddHours(-1)
                },
                new ForbiddenWord
                {
                    Id = 2,
                    Word = "offtopic",
                    MatchWholeWord = true,
                    IgnoreCase = true,
                    IsActive = false,
                    CreatedUtc = DateTime.UtcNow
                });

            await db.SaveChangesAsync();

            var controller = new ForumModForbiddenWordsController(db);

            var result = await controller.Index(null, "weird");

            var viewResult = Assert.IsType<ViewResult>(result);
            var model = Assert.IsAssignableFrom<IEnumerable<ForbiddenWord>>(viewResult.Model).ToList();

            Assert.Single(model);
            Assert.True(model[0].IsActive);
            Assert.Equal("weird", controller.ViewBag.Tab);
        }

        [Fact]
        public async Task Index_WithQuery_FiltersByWord()
        {
            using var db = CreateDbContext();

            db.ForbiddenWords.AddRange(
                new ForbiddenWord
                {
                    Id = 1,
                    Word = "spam links",
                    MatchWholeWord = true,
                    IgnoreCase = true,
                    IsActive = true,
                    CreatedUtc = DateTime.UtcNow.AddHours(-1)
                },
                new ForbiddenWord
                {
                    Id = 2,
                    Word = "toxic language",
                    MatchWholeWord = true,
                    IgnoreCase = true,
                    IsActive = true,
                    CreatedUtc = DateTime.UtcNow
                });

            await db.SaveChangesAsync();

            var controller = new ForumModForbiddenWordsController(db);

            var result = await controller.Index("spam");

            var viewResult = Assert.IsType<ViewResult>(result);
            var model = Assert.IsAssignableFrom<IEnumerable<ForbiddenWord>>(viewResult.Model).ToList();

            Assert.Single(model);
            Assert.Equal("spam links", model[0].Word);
            Assert.Equal("spam", controller.ViewBag.Q);
        }

        [Fact]
        public async Task Index_OrdersByCreatedUtcDescending_AndTakesMaximum250()
        {
            using var db = CreateDbContext();

            var now = DateTime.UtcNow;

            var items = new List<ForbiddenWord>();
            for (var i = 1; i <= 260; i++)
            {
                items.Add(new ForbiddenWord
                {
                    Id = i,
                    Word = "word-" + i,
                    MatchWholeWord = true,
                    IgnoreCase = true,
                    IsActive = true,
                    CreatedUtc = now.AddMinutes(-i)
                });
            }

            db.ForbiddenWords.AddRange(items);
            await db.SaveChangesAsync();

            var controller = new ForumModForbiddenWordsController(db);

            var result = await controller.Index(null, "all");

            var viewResult = Assert.IsType<ViewResult>(result);
            var model = Assert.IsAssignableFrom<IEnumerable<ForbiddenWord>>(viewResult.Model).ToList();

            Assert.Equal(250, model.Count);
            Assert.Equal("word-1", model[0].Word);
            Assert.Equal("word-250", model[^1].Word);
            Assert.DoesNotContain(model, x => x.Word == "word-251");
        }

        [Fact]
        public async Task Add_WhenWordIsNullOrWhitespace_RedirectsToIndex_WithoutAdding()
        {
            using var db = CreateDbContext();
            var controller = new ForumModForbiddenWordsController(db);

            var result = await controller.Add("   ");

            var redirect = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Index", redirect.ActionName);
            Assert.Empty(db.ForbiddenWords);
        }

        [Fact]
        public async Task Add_WhenWordIsValid_AddsNormalizedItem_AndRedirectsToActive()
        {
            using var db = CreateDbContext();
            var controller = new ForumModForbiddenWordsController(db);

            var result = await controller.Add("  very   bad   word  ", matchWholeWord: false, ignoreCase: false);

            var redirect = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Index", redirect.ActionName);
            Assert.NotNull(redirect.RouteValues);
            Assert.Equal("active", redirect.RouteValues["tab"]);

            var item = await db.ForbiddenWords.SingleAsync();
            Assert.Equal("very bad word", item.Word);
            Assert.False(item.MatchWholeWord);
            Assert.False(item.IgnoreCase);
            Assert.True(item.IsActive);
        }

        [Fact]
        public async Task Add_WhenCaseInsensitiveDuplicateExists_DoesNotAddDuplicate()
        {
            using var db = CreateDbContext();

            db.ForbiddenWords.Add(new ForbiddenWord
            {
                Id = 1,
                Word = "Spam",
                MatchWholeWord = true,
                IgnoreCase = true,
                IsActive = true,
                CreatedUtc = DateTime.UtcNow
            });

            await db.SaveChangesAsync();

            var controller = new ForumModForbiddenWordsController(db);

            var result = await controller.Add("spam");

            var redirect = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Index", redirect.ActionName);

            Assert.Equal(1, await db.ForbiddenWords.CountAsync());
        }

        [Fact]
        public async Task Toggle_WhenItemMissing_RedirectsToIndex()
        {
            using var db = CreateDbContext();
            var controller = new ForumModForbiddenWordsController(db);

            var result = await controller.Toggle(404);

            var redirect = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Index", redirect.ActionName);
        }

        [Fact]
        public async Task Toggle_WhenItemBecomesInactive_RedirectsToDisabled()
        {
            using var db = CreateDbContext();

            db.ForbiddenWords.Add(new ForbiddenWord
            {
                Id = 1,
                Word = "spam",
                MatchWholeWord = true,
                IgnoreCase = true,
                IsActive = true,
                CreatedUtc = DateTime.UtcNow
            });

            await db.SaveChangesAsync();

            var controller = new ForumModForbiddenWordsController(db);

            var result = await controller.Toggle(1);

            var redirect = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Index", redirect.ActionName);
            Assert.NotNull(redirect.RouteValues);
            Assert.Equal("disabled", redirect.RouteValues["tab"]);

            var item = await db.ForbiddenWords.FirstAsync();
            Assert.False(item.IsActive);
        }

        [Fact]
        public async Task Toggle_WhenItemBecomesActive_RedirectsToActive()
        {
            using var db = CreateDbContext();

            db.ForbiddenWords.Add(new ForbiddenWord
            {
                Id = 1,
                Word = "spam",
                MatchWholeWord = true,
                IgnoreCase = true,
                IsActive = false,
                CreatedUtc = DateTime.UtcNow
            });

            await db.SaveChangesAsync();

            var controller = new ForumModForbiddenWordsController(db);

            var result = await controller.Toggle(1);

            var redirect = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Index", redirect.ActionName);
            Assert.NotNull(redirect.RouteValues);
            Assert.Equal("active", redirect.RouteValues["tab"]);

            var item = await db.ForbiddenWords.FirstAsync();
            Assert.True(item.IsActive);
        }

        [Fact]
        public async Task Delete_WhenItemMissing_RedirectsToIndex()
        {
            using var db = CreateDbContext();
            var controller = new ForumModForbiddenWordsController(db);

            var result = await controller.Delete(404);

            var redirect = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Index", redirect.ActionName);
        }

        [Fact]
        public async Task Delete_WhenItemExists_RemovesIt_AndRedirectsToIndex()
        {
            using var db = CreateDbContext();

            db.ForbiddenWords.Add(new ForbiddenWord
            {
                Id = 1,
                Word = "spam",
                MatchWholeWord = true,
                IgnoreCase = true,
                IsActive = true,
                CreatedUtc = DateTime.UtcNow
            });

            await db.SaveChangesAsync();

            var controller = new ForumModForbiddenWordsController(db);

            var result = await controller.Delete(1);

            var redirect = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Index", redirect.ActionName);
            Assert.Empty(db.ForbiddenWords);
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