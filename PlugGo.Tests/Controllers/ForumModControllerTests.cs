using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.EntityFrameworkCore;
using Moq;
using PlugGo.Controllers;
using PlugGo.Data;
using PlugGo.Models.Forum;
using PlugGo.Services.Forums;
using Xunit;

namespace PlugGo.Tests.Controllers
{
    public class ForumModControllerTests
    {
        [Fact]
        public async Task Queue_ReturnsOnlyPendingAndNotDeletedTopics()
        {
            var topics = new List<ForumTopic>
            {
                new ForumTopic
                {
                    Id = 1,
                    Title = "Pending 1",
                    Body = "Body",
                    AuthorId = "u1",
                    AuthorDisplayName = "User 1",
                    CreatedUtc = DateTime.UtcNow.AddHours(-3),
                    IsApproved = false,
                    IsDeleted = false
                },
                new ForumTopic
                {
                    Id = 2,
                    Title = "Approved",
                    Body = "Body",
                    AuthorId = "u2",
                    AuthorDisplayName = "User 2",
                    CreatedUtc = DateTime.UtcNow.AddHours(-2),
                    IsApproved = true,
                    IsDeleted = false
                },
                new ForumTopic
                {
                    Id = 3,
                    Title = "Deleted pending",
                    Body = "Body",
                    AuthorId = "u3",
                    AuthorDisplayName = "User 3",
                    CreatedUtc = DateTime.UtcNow.AddHours(-1),
                    IsApproved = false,
                    IsDeleted = true
                }
            };

            var svcMock = new Mock<IForumService>();
            svcMock
                .Setup(x => x.GetTopicsAsync("abc", 2, 30, true, It.IsAny<CancellationToken>()))
                .ReturnsAsync((topics, topics.Count));

            using var db = CreateDbContext();
            var controller = CreateController(svcMock.Object, db);

            var result = await controller.Queue("abc", 2);

            var viewResult = Assert.IsType<ViewResult>(result);
            var model = Assert.IsAssignableFrom<IEnumerable<ForumTopic>>(viewResult.Model).ToList();

            Assert.Single(model);
            Assert.Equal(1, model[0].Id);
            Assert.Equal(1, controller.ViewBag.Total);

            svcMock.Verify(
                x => x.GetTopicsAsync("abc", 2, 30, true, It.IsAny<CancellationToken>()),
                Times.Once);
        }

        [Fact]
        public async Task PendingTopicsCount_ReturnsJsonWithCorrectCount()
        {
            using var db = CreateDbContext();

            db.ForumTopics.AddRange(
                new ForumTopic
                {
                    Id = 1,
                    Title = "Pending 1",
                    Body = "Body",
                    AuthorId = "u1",
                    AuthorDisplayName = "User 1",
                    CreatedUtc = DateTime.UtcNow,
                    IsApproved = false,
                    IsDeleted = false
                },
                new ForumTopic
                {
                    Id = 2,
                    Title = "Pending 2",
                    Body = "Body",
                    AuthorId = "u2",
                    AuthorDisplayName = "User 2",
                    CreatedUtc = DateTime.UtcNow,
                    IsApproved = false,
                    IsDeleted = false
                },
                new ForumTopic
                {
                    Id = 3,
                    Title = "Approved",
                    Body = "Body",
                    AuthorId = "u3",
                    AuthorDisplayName = "User 3",
                    CreatedUtc = DateTime.UtcNow,
                    IsApproved = true,
                    IsDeleted = false
                },
                new ForumTopic
                {
                    Id = 4,
                    Title = "Deleted",
                    Body = "Body",
                    AuthorId = "u4",
                    AuthorDisplayName = "User 4",
                    CreatedUtc = DateTime.UtcNow,
                    IsApproved = false,
                    IsDeleted = true
                });

            await db.SaveChangesAsync();

            var controller = CreateController(Mock.Of<IForumService>(), db);

            var result = await controller.PendingTopicsCount();

            var jsonResult = Assert.IsType<JsonResult>(result);
            Assert.Equal(2, GetPropertyValue<int>(jsonResult.Value!, "count"));
        }

        [Fact]
        public async Task Deleted_WithoutQuery_ReturnsDeletedTopicsOrderedByLastPostOrCreated()
        {
            using var db = CreateDbContext();

            db.ForumTopics.AddRange(
                new ForumTopic
                {
                    Id = 1,
                    Title = "Deleted older",
                    Body = "Body",
                    AuthorId = "u1",
                    AuthorDisplayName = "User 1",
                    CreatedUtc = DateTime.UtcNow.AddDays(-5),
                    LastPostUtc = DateTime.UtcNow.AddDays(-4),
                    IsDeleted = true
                },
                new ForumTopic
                {
                    Id = 2,
                    Title = "Deleted newer",
                    Body = "Body",
                    AuthorId = "u2",
                    AuthorDisplayName = "User 2",
                    CreatedUtc = DateTime.UtcNow.AddDays(-3),
                    LastPostUtc = DateTime.UtcNow.AddDays(-1),
                    IsDeleted = true
                },
                new ForumTopic
                {
                    Id = 3,
                    Title = "Not deleted",
                    Body = "Body",
                    AuthorId = "u3",
                    AuthorDisplayName = "User 3",
                    CreatedUtc = DateTime.UtcNow,
                    IsDeleted = false
                });

            await db.SaveChangesAsync();

            var controller = CreateController(Mock.Of<IForumService>(), db);

            var result = await controller.Deleted(null);

            var viewResult = Assert.IsType<ViewResult>(result);
            var model = Assert.IsAssignableFrom<IEnumerable<ForumTopic>>(viewResult.Model).ToList();

            Assert.Equal(2, model.Count);
            Assert.Equal(2, model[0].Id);
            Assert.Equal(1, model[1].Id);
            Assert.Equal(2, controller.ViewBag.Total);
            Assert.Null(controller.ViewBag.Query);
        }

        [Fact]
        public async Task Deleted_WithQuery_FiltersDeletedTopics()
        {
            using var db = CreateDbContext();

            db.ForumTopics.AddRange(
                new ForumTopic
                {
                    Id = 1,
                    Title = "Alpha deleted topic",
                    Body = "Body",
                    AuthorId = "u1",
                    AuthorDisplayName = "Ivan",
                    CreatedUtc = DateTime.UtcNow.AddDays(-2),
                    IsDeleted = true
                },
                new ForumTopic
                {
                    Id = 2,
                    Title = "Beta deleted topic",
                    Body = "Special body text",
                    AuthorId = "u2",
                    AuthorDisplayName = "Petar",
                    CreatedUtc = DateTime.UtcNow.AddDays(-1),
                    IsDeleted = true
                },
                new ForumTopic
                {
                    Id = 3,
                    Title = "Gamma deleted topic",
                    Body = "Other",
                    AuthorId = "u3",
                    AuthorDisplayName = "Maria",
                    CreatedUtc = DateTime.UtcNow,
                    IsDeleted = true
                });

            await db.SaveChangesAsync();

            var controller = CreateController(Mock.Of<IForumService>(), db);

            var result = await controller.Deleted("special");

            var viewResult = Assert.IsType<ViewResult>(result);
            var model = Assert.IsAssignableFrom<IEnumerable<ForumTopic>>(viewResult.Model).ToList();

            Assert.Single(model);
            Assert.Equal(2, model[0].Id);
            Assert.Equal("special", controller.ViewBag.Query);
            Assert.Equal(1, controller.ViewBag.Total);
        }

        [Fact]
        public async Task Approve_CallsService_AndReturnsOk()
        {
            var svcMock = new Mock<IForumService>();
            using var db = CreateDbContext();

            var controller = CreateController(svcMock.Object, db, userId: "moderator-1");

            var result = await controller.Approve(15);

            Assert.IsType<OkResult>(result);
            svcMock.Verify(x => x.ApproveTopicAsync(15, "moderator-1", It.IsAny<CancellationToken>()), Times.Once);
        }

        [Fact]
        public async Task Lock_CallsService_AndReturnsOk()
        {
            var svcMock = new Mock<IForumService>();
            using var db = CreateDbContext();

            var controller = CreateController(svcMock.Object, db);

            var result = await controller.Lock(17, true);

            Assert.IsType<OkResult>(result);
            svcMock.Verify(x => x.LockTopicAsync(17, true, It.IsAny<CancellationToken>()), Times.Once);
        }

        [Fact]
        public async Task DeleteTopic_CallsService_AndReturnsOk()
        {
            var svcMock = new Mock<IForumService>();
            using var db = CreateDbContext();

            var controller = CreateController(svcMock.Object, db);

            var result = await controller.DeleteTopic(19);

            Assert.IsType<OkResult>(result);
            svcMock.Verify(x => x.SoftDeleteTopicAsync(19, It.IsAny<CancellationToken>()), Times.Once);
        }

        [Fact]
        public async Task RestoreTopic_WhenMissing_ReturnsNotFound()
        {
            using var db = CreateDbContext();
            var controller = CreateController(Mock.Of<IForumService>(), db);

            var result = await controller.RestoreTopic(404);

            Assert.IsType<NotFoundResult>(result);
        }

        [Fact]
        public async Task RestoreTopic_WhenFound_RestoresTopic_AndReturnsOk()
        {
            using var db = CreateDbContext();

            db.ForumTopics.Add(new ForumTopic
            {
                Id = 20,
                Title = "Deleted topic",
                Body = "Body",
                AuthorId = "u1",
                AuthorDisplayName = "User",
                CreatedUtc = DateTime.UtcNow,
                IsDeleted = true
            });

            await db.SaveChangesAsync();

            var controller = CreateController(Mock.Of<IForumService>(), db);

            var result = await controller.RestoreTopic(20);

            Assert.IsType<OkResult>(result);

            var topic = await db.ForumTopics.FirstAsync(x => x.Id == 20);
            Assert.False(topic.IsDeleted);
        }

        [Fact]
        public async Task DeletePost_CallsService_AndReturnsOk()
        {
            var svcMock = new Mock<IForumService>();
            using var db = CreateDbContext();

            var controller = CreateController(svcMock.Object, db);

            var result = await controller.DeletePost(77);

            Assert.IsType<OkResult>(result);
            svcMock.Verify(x => x.DeletePostAsync(77, It.IsAny<CancellationToken>()), Times.Once);
        }

        [Fact]
        public async Task Ban_WhenServiceSucceedsForTemporaryBan_ReturnsOk()
        {
            var svcMock = new Mock<IForumService>();
            using var db = CreateDbContext();

            var controller = CreateController(svcMock.Object, db, userId: "mod-1");

            var before = DateTime.UtcNow;

            var result = await controller.Ban("target-user", 5, false, "Spam");

            var after = DateTime.UtcNow;

            Assert.IsType<OkResult>(result);

            svcMock.Verify(x => x.BanUserAsync(
                "target-user",
                It.Is<DateTime?>(d => d.HasValue && d.Value >= before.AddHours(5).AddSeconds(-5) && d.Value <= after.AddHours(5).AddSeconds(5)),
                "Spam",
                "mod-1",
                It.IsAny<CancellationToken>()), Times.Once);
        }

        [Fact]
        public async Task Ban_WhenPermanent_UsesNullExpiry_AndEmptyReasonWhenNull()
        {
            var svcMock = new Mock<IForumService>();
            using var db = CreateDbContext();

            var controller = CreateController(svcMock.Object, db, userId: "mod-1");

            var result = await controller.Ban("target-user", null, true, null);

            Assert.IsType<OkResult>(result);

            svcMock.Verify(x => x.BanUserAsync(
                "target-user",
                null,
                string.Empty,
                "mod-1",
                It.IsAny<CancellationToken>()), Times.Once);
        }

        [Fact]
        public async Task Ban_WhenServiceThrowsInvalidOperation_ReturnsBadRequest()
        {
            var svcMock = new Mock<IForumService>();
            svcMock
                .Setup(x => x.BanUserAsync(
                    It.IsAny<string>(),
                    It.IsAny<DateTime?>(),
                    It.IsAny<string>(),
                    It.IsAny<string>(),
                    It.IsAny<CancellationToken>()))
                .ThrowsAsync(new InvalidOperationException("Already permanently banned"));

            using var db = CreateDbContext();
            var controller = CreateController(svcMock.Object, db, userId: "mod-1");

            var result = await controller.Ban("target-user", 3, false, "Spam");

            var badRequest = Assert.IsType<BadRequestObjectResult>(result);
            Assert.Equal("Already permanently banned", badRequest.Value);
        }

        [Fact]
        public async Task Bans_DefaultScopeActive_ReturnsOnlyActiveBans()
        {
            using var db = CreateDbContext();

            var now = DateTime.UtcNow;

            db.Users.AddRange(
                new IdentityUser
                {
                    Id = "user-1",
                    Email = "user1@example.com",
                    UserName = "user1"
                },
                new IdentityUser
                {
                    Id = "user-2",
                    Email = "user2@example.com",
                    UserName = "user2"
                },
                new IdentityUser
                {
                    Id = "mod-1",
                    Email = "mod@example.com",
                    UserName = "moderator"
                });

            db.ForumBans.AddRange(
                new ForumBan
                {
                    Id = 1,
                    UserId = "user-1",
                    Reason = "Active temp",
                    CreatedUtc = now.AddHours(-2),
                    ExpiresUtc = now.AddHours(5),
                    IsRevoked = false,
                    IssuedById = "mod-1"
                },
                new ForumBan
                {
                    Id = 2,
                    UserId = "user-2",
                    Reason = "Expired",
                    CreatedUtc = now.AddHours(-10),
                    ExpiresUtc = now.AddHours(-1),
                    IsRevoked = false,
                    IssuedById = "mod-1"
                },
                new ForumBan
                {
                    Id = 3,
                    UserId = "user-2",
                    Reason = "Revoked",
                    CreatedUtc = now.AddHours(-8),
                    ExpiresUtc = null,
                    IsRevoked = true,
                    IssuedById = "mod-1"
                });

            await db.SaveChangesAsync();

            var controller = CreateController(Mock.Of<IForumService>(), db);

            var result = await controller.Bans();

            var viewResult = Assert.IsType<ViewResult>(result);
            var model = Assert.IsAssignableFrom<IEnumerable<ForumBanListItemVm>>(viewResult.Model).ToList();

            Assert.Single(model);
            Assert.Equal(1, model[0].Id);
            Assert.Equal("active", controller.ViewBag.Scope);
            Assert.Equal(string.Empty, controller.ViewBag.Query);
            Assert.True(model[0].IsActive);
            Assert.False(model[0].IsPermanent);
            Assert.Equal("user1@example.com", model[0].UserEmail);
            Assert.Equal("mod@example.com", model[0].IssuedByEmail);
        }

        [Fact]
        public async Task Bans_ScopeExpired_ReturnsExpiredOnly()
        {
            using var db = CreateDbContext();

            var now = DateTime.UtcNow;

            db.ForumBans.AddRange(
                new ForumBan
                {
                    Id = 1,
                    UserId = "user-1",
                    Reason = "Expired one",
                    CreatedUtc = now.AddHours(-5),
                    ExpiresUtc = now.AddHours(-1),
                    IsRevoked = false
                },
                new ForumBan
                {
                    Id = 2,
                    UserId = "user-2",
                    Reason = "Active one",
                    CreatedUtc = now.AddHours(-3),
                    ExpiresUtc = now.AddHours(3),
                    IsRevoked = false
                });

            await db.SaveChangesAsync();

            var controller = CreateController(Mock.Of<IForumService>(), db);

            var result = await controller.Bans("expired");

            var viewResult = Assert.IsType<ViewResult>(result);
            var model = Assert.IsAssignableFrom<IEnumerable<ForumBanListItemVm>>(viewResult.Model).ToList();

            Assert.Single(model);
            Assert.Equal(1, model[0].Id);
            Assert.Equal("expired", controller.ViewBag.Scope);
        }

        [Fact]
        public async Task Bans_ScopeRevoked_ReturnsRevokedOnly()
        {
            using var db = CreateDbContext();

            db.ForumBans.AddRange(
                new ForumBan
                {
                    Id = 1,
                    UserId = "user-1",
                    Reason = "Revoked one",
                    CreatedUtc = DateTime.UtcNow.AddHours(-2),
                    ExpiresUtc = null,
                    IsRevoked = true
                },
                new ForumBan
                {
                    Id = 2,
                    UserId = "user-2",
                    Reason = "Active one",
                    CreatedUtc = DateTime.UtcNow.AddHours(-1),
                    ExpiresUtc = null,
                    IsRevoked = false
                });

            await db.SaveChangesAsync();

            var controller = CreateController(Mock.Of<IForumService>(), db);

            var result = await controller.Bans("revoked");

            var viewResult = Assert.IsType<ViewResult>(result);
            var model = Assert.IsAssignableFrom<IEnumerable<ForumBanListItemVm>>(viewResult.Model).ToList();

            Assert.Single(model);
            Assert.Equal(1, model[0].Id);
            Assert.Equal("revoked", controller.ViewBag.Scope);
        }

        [Fact]
        public async Task Bans_ScopeAll_WithQuery_FiltersListInMemory()
        {
            using var db = CreateDbContext();

            db.Users.AddRange(
                new IdentityUser
                {
                    Id = "user-1",
                    Email = "ivan@example.com",
                    UserName = "ivan"
                },
                new IdentityUser
                {
                    Id = "user-2",
                    Email = "petar@example.com",
                    UserName = "petar"
                });

            db.ForumBans.AddRange(
                new ForumBan
                {
                    Id = 1,
                    UserId = "user-1",
                    Reason = "Spam links",
                    CreatedUtc = DateTime.UtcNow.AddHours(-2),
                    ExpiresUtc = null,
                    IsRevoked = false
                },
                new ForumBan
                {
                    Id = 2,
                    UserId = "user-2",
                    Reason = "Offtopic",
                    CreatedUtc = DateTime.UtcNow.AddHours(-1),
                    ExpiresUtc = null,
                    IsRevoked = false
                });

            await db.SaveChangesAsync();

            var controller = CreateController(Mock.Of<IForumService>(), db);

            var result = await controller.Bans("all", "spam");

            var viewResult = Assert.IsType<ViewResult>(result);
            var model = Assert.IsAssignableFrom<IEnumerable<ForumBanListItemVm>>(viewResult.Model).ToList();

            Assert.Single(model);
            Assert.Equal(1, model[0].Id);
            Assert.Equal("all", controller.ViewBag.Scope);
            Assert.Equal("spam", controller.ViewBag.Query);
        }

        [Fact]
        public async Task Unban_CallsService_SetsTempData_AndRedirects()
        {
            var svcMock = new Mock<IForumService>();
            using var db = CreateDbContext();

            var controller = CreateController(svcMock.Object, db);

            var result = await controller.Unban(7);

            var redirect = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Bans", redirect.ActionName);
            Assert.NotNull(redirect.RouteValues);
            Assert.Equal("active", redirect.RouteValues["scope"]);
            Assert.Equal("Банът беше премахнат.", controller.TempData["Info"]);

            svcMock.Verify(x => x.UnbanUserAsync(7, It.IsAny<CancellationToken>()), Times.Once);
        }

        [Fact]
        public async Task ChangeBanExpiry_WhenBanMissing_ReturnsNotFound()
        {
            using var db = CreateDbContext();
            var controller = CreateController(Mock.Of<IForumService>(), db);

            var result = await controller.ChangeBanExpiry(999, 5, false, "active", null);

            Assert.IsType<NotFoundResult>(result);
        }

        [Fact]
        public async Task ChangeBanExpiry_WhenMakePermanent_UpdatesBan_RevokesOtherActiveBans_AndRedirects()
        {
            using var db = CreateDbContext();

            var now = DateTime.UtcNow;

            db.ForumBans.AddRange(
                new ForumBan
                {
                    Id = 1,
                    UserId = "user-1",
                    Reason = "Target ban",
                    CreatedUtc = now.AddHours(-2),
                    ExpiresUtc = now.AddHours(3),
                    IsRevoked = false
                },
                new ForumBan
                {
                    Id = 2,
                    UserId = "user-1",
                    Reason = "Other active temp",
                    CreatedUtc = now.AddHours(-1),
                    ExpiresUtc = now.AddHours(6),
                    IsRevoked = false
                },
                new ForumBan
                {
                    Id = 3,
                    UserId = "user-1",
                    Reason = "Already revoked",
                    CreatedUtc = now.AddHours(-4),
                    ExpiresUtc = null,
                    IsRevoked = true
                });

            await db.SaveChangesAsync();

            var controller = CreateController(Mock.Of<IForumService>(), db);

            var result = await controller.ChangeBanExpiry(1, null, true, "all", "x");

            var redirect = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Bans", redirect.ActionName);
            Assert.Equal("Банът беше обновен успешно.", controller.TempData["Info"]);

            var ban1 = await db.ForumBans.FirstAsync(x => x.Id == 1);
            var ban2 = await db.ForumBans.FirstAsync(x => x.Id == 2);
            var ban3 = await db.ForumBans.FirstAsync(x => x.Id == 3);

            Assert.Null(ban1.ExpiresUtc);
            Assert.False(ban1.IsRevoked);
            Assert.True(ban2.IsRevoked);
            Assert.True(ban3.IsRevoked);
        }

        [Fact]
        public async Task ChangeBanExpiry_WhenHoursInvalid_SetsError_AndRedirectsWithoutSaving()
        {
            using var db = CreateDbContext();

            db.ForumBans.Add(new ForumBan
            {
                Id = 1,
                UserId = "user-1",
                Reason = "Ban",
                CreatedUtc = DateTime.UtcNow.AddHours(-1),
                ExpiresUtc = DateTime.UtcNow.AddHours(2),
                IsRevoked = false
            });

            await db.SaveChangesAsync();

            var originalExpiresUtc = (await db.ForumBans.FirstAsync(x => x.Id == 1)).ExpiresUtc;

            var controller = CreateController(Mock.Of<IForumService>(), db);

            var result = await controller.ChangeBanExpiry(1, 0, false, "active", "abc");

            var redirect = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Bans", redirect.ActionName);
            Assert.Equal("Въведи валиден брой часове (> 0).", controller.TempData["Error"]);
            Assert.NotNull(redirect.RouteValues);
            Assert.Equal("active", redirect.RouteValues["scope"]);
            Assert.Equal("abc", redirect.RouteValues["q"]);

            var ban = await db.ForumBans.FirstAsync(x => x.Id == 1);
            Assert.Equal(originalExpiresUtc, ban.ExpiresUtc);
            Assert.False(ban.IsRevoked);
        }

        [Fact]
        public async Task ChangeBanExpiry_WhenHoursValid_ExtendsFromFutureExpiry_AndRedirects()
        {
            using var db = CreateDbContext();

            var futureExpiry = DateTime.UtcNow.AddHours(4);

            db.ForumBans.Add(new ForumBan
            {
                Id = 1,
                UserId = "user-1",
                Reason = "Ban",
                CreatedUtc = DateTime.UtcNow.AddHours(-1),
                ExpiresUtc = futureExpiry,
                IsRevoked = true
            });

            await db.SaveChangesAsync();

            var controller = CreateController(Mock.Of<IForumService>(), db);

            var result = await controller.ChangeBanExpiry(1, 6, false, "revoked", "term");

            var redirect = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Bans", redirect.ActionName);
            Assert.Equal("Банът беше обновен успешно.", controller.TempData["Info"]);

            var ban = await db.ForumBans.FirstAsync(x => x.Id == 1);
            Assert.NotNull(ban.ExpiresUtc);
            Assert.True(ban.ExpiresUtc.Value >= futureExpiry.AddHours(6).AddSeconds(-2));
            Assert.False(ban.IsRevoked);
        }

        [Fact]
        public async Task ChangeBanExpiry_WhenExpiredOrNullBase_UsesNowAsBase()
        {
            using var db = CreateDbContext();

            db.ForumBans.Add(new ForumBan
            {
                Id = 1,
                UserId = "user-1",
                Reason = "Ban",
                CreatedUtc = DateTime.UtcNow.AddHours(-5),
                ExpiresUtc = DateTime.UtcNow.AddHours(-1),
                IsRevoked = false
            });

            await db.SaveChangesAsync();

            var controller = CreateController(Mock.Of<IForumService>(), db);

            var before = DateTime.UtcNow;
            var result = await controller.ChangeBanExpiry(1, 2, false, "active", null);
            var after = DateTime.UtcNow;

            Assert.IsType<RedirectToActionResult>(result);

            var ban = await db.ForumBans.FirstAsync(x => x.Id == 1);
            Assert.NotNull(ban.ExpiresUtc);
            Assert.True(ban.ExpiresUtc.Value >= before.AddHours(2).AddSeconds(-2));
            Assert.True(ban.ExpiresUtc.Value <= after.AddHours(2).AddSeconds(2));
            Assert.False(ban.IsRevoked);
        }

        private static ForumModController CreateController(
            IForumService svc,
            ApplicationDbContext db,
            string userId = "moderator-1")
        {
            var controller = new ForumModController(svc, db);

            controller.ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(
                        new ClaimsIdentity(
                            new[]
                            {
                                new Claim(ClaimTypes.NameIdentifier, userId)
                            },
                            "TestAuth"))
                }
            };

            controller.TempData = new TempDataDictionary(
                controller.HttpContext,
                Mock.Of<ITempDataProvider>());

            return controller;
        }

        private static ApplicationDbContext CreateDbContext()
        {
            var options = new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options;

            return new ApplicationDbContext(options);
        }

        private static T GetPropertyValue<T>(object obj, string propertyName)
        {
            var property = obj.GetType().GetProperty(propertyName);
            Assert.NotNull(property);

            var value = property!.GetValue(obj);
            return Assert.IsType<T>(value);
        }
    }
}