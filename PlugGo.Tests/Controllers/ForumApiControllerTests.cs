using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Moq;
using PlugGo.Controllers;
using PlugGo.Data;
using PlugGo.Infrastructure.Auth;
using PlugGo.Models.Forum;
using PlugGo.Services;
using PlugGo.Services.Forums;
using Xunit;

namespace PlugGo.Tests.Controllers
{
    public class ForumApiControllerTests
    {
        [Fact]
        public async Task Messages_WhenTopicDoesNotExist_ReturnsNotFound()
        {
            using var db = CreateDbContext();
            var controller = CreateController(
                db,
                Mock.Of<IForumService>(),
                Mock.Of<IContentCensorService>(),
                "viewer");

            var result = await controller.Messages(999);

            Assert.IsType<NotFoundResult>(result);
        }

        [Fact]
        public async Task Messages_WhenTopicIsDeleted_ReturnsNotFound()
        {
            using var db = CreateDbContext();

            db.ForumTopics.Add(new ForumTopic
            {
                Id = 1,
                Title = "Deleted topic",
                Body = "Body",
                AuthorId = "author-1",
                AuthorDisplayName = "Author",
                CreatedUtc = DateTime.UtcNow,
                IsApproved = true,
                IsDeleted = true
            });

            await db.SaveChangesAsync();

            var controller = CreateController(
                db,
                Mock.Of<IForumService>(),
                Mock.Of<IContentCensorService>(),
                "viewer");

            var result = await controller.Messages(1);

            Assert.IsType<NotFoundResult>(result);
        }

        [Fact]
        public async Task Messages_WhenTopicIsNotApproved_AndViewerIsNotPrivileged_ReturnsForbid()
        {
            using var db = CreateDbContext();

            db.ForumTopics.Add(new ForumTopic
            {
                Id = 1,
                Title = "Pending topic",
                Body = "Body",
                AuthorId = "author-1",
                AuthorDisplayName = "Author",
                CreatedUtc = DateTime.UtcNow,
                IsApproved = false,
                IsDeleted = false
            });

            await db.SaveChangesAsync();

            var controller = CreateController(
                db,
                Mock.Of<IForumService>(),
                Mock.Of<IContentCensorService>(),
                "viewer");

            var result = await controller.Messages(1);

            Assert.IsType<ForbidResult>(result);
        }

        [Fact]
        public async Task Messages_WhenTopicIsNotApproved_AndViewerIsAdmin_ReturnsOk()
        {
            using var db = CreateDbContext();

            db.ForumTopics.Add(new ForumTopic
            {
                Id = 1,
                Title = "Pending topic",
                Body = "Body",
                AuthorId = "author-1",
                AuthorDisplayName = "Author",
                CreatedUtc = DateTime.UtcNow,
                IsApproved = false,
                IsDeleted = false
            });

            db.ForumPosts.Add(new ForumPost
            {
                Id = 10,
                TopicId = 1,
                AuthorId = "author-1",
                AuthorDisplayName = "Author",
                Content = "test content",
                CreatedUtc = DateTime.UtcNow,
                IsDeleted = false
            });

            await db.SaveChangesAsync();

            var censorMock = new Mock<IContentCensorService>();
            censorMock
                .Setup(x => x.RenderPrivilegedHtmlAsync("test content"))
                .ReturnsAsync("<span>test content</span>");

            var controller = CreateController(
                db,
                Mock.Of<IForumService>(),
                censorMock.Object,
                "admin-user",
                ForumRoles.Admin);

            var result = await controller.Messages(1);

            var okResult = Assert.IsType<OkObjectResult>(result);
            var items = ToObjectList(okResult.Value);

            Assert.Single(items);
        }

        [Fact]
        public async Task Messages_ForPublicViewer_UsesPublicCensoring_AndHidesBanData()
        {
            using var db = CreateDbContext();

            var createdUtc = DateTime.UtcNow.AddHours(-2);

            db.ForumTopics.Add(new ForumTopic
            {
                Id = 1,
                Title = "Approved topic",
                Body = "Body",
                AuthorId = "topic-author",
                AuthorDisplayName = "Topic Author",
                CreatedUtc = createdUtc,
                IsApproved = true,
                IsDeleted = false
            });

            db.ForumPosts.Add(new ForumPost
            {
                Id = 100,
                TopicId = 1,
                AuthorId = "post-author",
                AuthorDisplayName = "Post Author",
                Content = "bad word",
                CreatedUtc = createdUtc,
                EditedUtc = null,
                IsDeleted = false
            });

            db.ForumAttachments.Add(new ForumAttachment
            {
                Id = 1000,
                PostId = 100,
                FileName = "file1.png",
                ContentType = "image/png",
                Data = new byte[] { 1, 2, 3 },
                IsImage = true
            });

            db.ForumBans.Add(new ForumBan
            {
                Id = 1,
                UserId = "post-author",
                Reason = "Spam",
                CreatedUtc = DateTime.UtcNow.AddMinutes(-30),
                ExpiresUtc = DateTime.UtcNow.AddDays(1),
                IsRevoked = false
            });

            await db.SaveChangesAsync();

            var censorMock = new Mock<IContentCensorService>();
            censorMock
                .Setup(x => x.RenderPublicHtmlAsync("bad word"))
                .ReturnsAsync("****");
            censorMock
                .Setup(x => x.RenderPrivilegedHtmlAsync(It.IsAny<string>()))
                .ReturnsAsync("<span class=\"fw-hit\">bad word</span>");

            var controller = CreateController(
                db,
                Mock.Of<IForumService>(),
                censorMock.Object,
                "viewer");

            var result = await controller.Messages(1);

            var okResult = Assert.IsType<OkObjectResult>(result);
            var items = ToObjectList(okResult.Value);

            Assert.Single(items);

            var item = items[0];

            Assert.Equal(100L, GetPropertyValue<long>(item, "id"));
            Assert.Equal("post-author", GetPropertyValue<string>(item, "authorId"));
            Assert.Equal("bad word", GetPropertyValue<string>(item, "rawContent"));
            Assert.Equal("****", GetPropertyValue<string>(item, "htmlContent"));
            Assert.Equal("Post Author", GetPropertyValue<string>(item, "authorDisplayName"));
            Assert.False(GetPropertyValue<bool>(item, "edited"));
            Assert.False(GetPropertyValue<bool>(item, "canEdit"));
            Assert.False(GetPropertyValue<bool>(item, "canDelete"));

            Assert.False(GetPropertyValue<bool>(item, "authorIsOwner"));
            Assert.False(GetPropertyValue<bool>(item, "authorIsAdmin"));
            Assert.False(GetPropertyValue<bool>(item, "authorIsForumModerator"));
            Assert.False(GetPropertyValue<bool>(item, "authorIsStaff"));

            Assert.False(GetPropertyValue<bool>(item, "authorIsBanned"));
            Assert.False(GetPropertyValue<bool>(item, "authorBanIsPermanent"));
            Assert.Null(GetNullablePropertyValue(item, "authorBanUntilUtc"));
            Assert.Null(GetNullablePropertyValue(item, "authorBanReason"));

            var attachments = ToObjectList(GetNullablePropertyValue(item, "attachments"));
            Assert.Single(attachments);

            var attachment = attachments[0];
            Assert.Equal(1000L, GetPropertyValue<long>(attachment, "id"));
            Assert.Equal("file1.png", GetPropertyValue<string>(attachment, "fileName"));
            Assert.True(GetPropertyValue<bool>(attachment, "isImage"));

            censorMock.Verify(x => x.RenderPublicHtmlAsync("bad word"), Times.Once);
            censorMock.Verify(x => x.RenderPrivilegedHtmlAsync(It.IsAny<string>()), Times.Never);
        }

        [Fact]
        public async Task Messages_ForPrivilegedViewer_UsesPrivilegedCensoring_ShowsRolesAndBanData()
        {
            using var db = CreateDbContext();

            var createdUtc = DateTime.UtcNow.AddHours(-3);
            var editedUtc = DateTime.UtcNow.AddHours(-1);
            var banUntil = DateTime.UtcNow.AddDays(3);

            db.ForumTopics.Add(new ForumTopic
            {
                Id = 1,
                Title = "Approved topic",
                Body = "Body",
                AuthorId = "topic-author",
                AuthorDisplayName = "Topic Author",
                CreatedUtc = createdUtc,
                IsApproved = true,
                IsDeleted = false
            });

            db.ForumPosts.Add(new ForumPost
            {
                Id = 200,
                TopicId = 1,
                AuthorId = "staff-author",
                AuthorDisplayName = "Staff Author",
                Content = "hidden text",
                CreatedUtc = createdUtc,
                EditedUtc = editedUtc,
                IsDeleted = false
            });

            db.ForumAttachments.Add(new ForumAttachment
            {
                Id = 2000,
                PostId = 200,
                FileName = "doc.pdf",
                ContentType = "application/pdf",
                Data = new byte[] { 9, 8, 7 },
                IsImage = false
            });

            db.Roles.AddRange(
                new IdentityRole { Id = "role-admin", Name = ForumRoles.Admin, NormalizedName = ForumRoles.Admin.ToUpperInvariant() },
                new IdentityRole { Id = "role-mod", Name = ForumRoles.ForumModerator, NormalizedName = ForumRoles.ForumModerator.ToUpperInvariant() },
                new IdentityRole { Id = "role-owner", Name = ForumRoles.Owner, NormalizedName = ForumRoles.Owner.ToUpperInvariant() });

            db.UserRoles.AddRange(
                new IdentityUserRole<string> { UserId = "staff-author", RoleId = "role-admin" },
                new IdentityUserRole<string> { UserId = "staff-author", RoleId = "role-owner" });

            db.ForumBans.Add(new ForumBan
            {
                Id = 2,
                UserId = "staff-author",
                Reason = "Toxic behavior",
                CreatedUtc = DateTime.UtcNow.AddMinutes(-10),
                ExpiresUtc = banUntil,
                IsRevoked = false
            });

            await db.SaveChangesAsync();

            var censorMock = new Mock<IContentCensorService>();
            censorMock
                .Setup(x => x.RenderPrivilegedHtmlAsync("hidden text"))
                .ReturnsAsync("<span class=\"fw-hit\">hidden text</span>");

            var controller = CreateController(
                db,
                Mock.Of<IForumService>(),
                censorMock.Object,
                "staff-author",
                ForumRoles.Admin);

            var result = await controller.Messages(1);

            var okResult = Assert.IsType<OkObjectResult>(result);
            var items = ToObjectList(okResult.Value);

            Assert.Single(items);
            var item = items[0];

            Assert.Equal(200L, GetPropertyValue<long>(item, "id"));
            Assert.Equal("staff-author", GetPropertyValue<string>(item, "authorId"));
            Assert.Equal("hidden text", GetPropertyValue<string>(item, "rawContent"));
            Assert.Equal("<span class=\"fw-hit\">hidden text</span>", GetPropertyValue<string>(item, "htmlContent"));
            Assert.Equal("Staff Author", GetPropertyValue<string>(item, "authorDisplayName"));

            Assert.True(GetPropertyValue<bool>(item, "edited"));
            Assert.True(GetPropertyValue<bool>(item, "canEdit"));
            Assert.True(GetPropertyValue<bool>(item, "canDelete"));

            Assert.True(GetPropertyValue<bool>(item, "authorIsOwner"));
            Assert.True(GetPropertyValue<bool>(item, "authorIsAdmin"));
            Assert.False(GetPropertyValue<bool>(item, "authorIsForumModerator"));
            Assert.True(GetPropertyValue<bool>(item, "authorIsStaff"));

            Assert.True(GetPropertyValue<bool>(item, "authorIsBanned"));
            Assert.False(GetPropertyValue<bool>(item, "authorBanIsPermanent"));
            Assert.NotNull(GetNullablePropertyValue(item, "authorBanUntilUtc"));
            Assert.Equal("Toxic behavior", GetPropertyValue<string>(item, "authorBanReason"));

            var attachments = ToObjectList(GetNullablePropertyValue(item, "attachments"));
            Assert.Single(attachments);

            var attachment = attachments[0];
            Assert.Equal(2000L, GetPropertyValue<long>(attachment, "id"));
            Assert.Equal("doc.pdf", GetPropertyValue<string>(attachment, "fileName"));
            Assert.False(GetPropertyValue<bool>(attachment, "isImage"));

            censorMock.Verify(x => x.RenderPrivilegedHtmlAsync("hidden text"), Times.Once);
            censorMock.Verify(x => x.RenderPublicHtmlAsync(It.IsAny<string>()), Times.Never);
        }

        [Fact]
        public async Task Attachment_WhenMissing_ReturnsNotFound()
        {
            using var db = CreateDbContext();

            var controller = CreateController(
                db,
                Mock.Of<IForumService>(),
                Mock.Of<IContentCensorService>(),
                "viewer");

            var result = await controller.Attachment(999);

            Assert.IsType<NotFoundResult>(result);
        }

        [Fact]
        public async Task Attachment_WhenFound_ReturnsFile()
        {
            using var db = CreateDbContext();

            var fileBytes = new byte[] { 1, 5, 9, 10 };

            db.ForumAttachments.Add(new ForumAttachment
            {
                Id = 555,
                PostId = 1,
                FileName = "image.png",
                ContentType = "image/png",
                Data = fileBytes,
                IsImage = true
            });

            await db.SaveChangesAsync();

            var controller = CreateController(
                db,
                Mock.Of<IForumService>(),
                Mock.Of<IContentCensorService>(),
                "viewer");

            var result = await controller.Attachment(555);

            var fileResult = Assert.IsType<FileContentResult>(result);
            Assert.Equal("image/png", fileResult.ContentType);
            Assert.Equal("image.png", fileResult.FileDownloadName);
            Assert.Equal(fileBytes, fileResult.FileContents);
            Assert.True(fileResult.EnableRangeProcessing);
        }

        [Fact]
        public async Task MeStatus_WhenUserIsAnonymous_ReturnsNotBannedFalse()
        {
            using var db = CreateDbContext();

            var controller = CreateAnonymousController(
                db,
                Mock.Of<IForumService>(),
                Mock.Of<IContentCensorService>());

            var result = await controller.MeStatus();

            var okResult = Assert.IsType<OkObjectResult>(result);
            Assert.False(GetPropertyValue<bool>(okResult.Value!, "isBanned"));
        }

        [Fact]
        public async Task MeStatus_WhenNoActiveBan_ReturnsNotBannedFalse()
        {
            using var db = CreateDbContext();

            db.ForumBans.Add(new ForumBan
            {
                Id = 1,
                UserId = "viewer",
                Reason = "Old timeout",
                CreatedUtc = DateTime.UtcNow.AddDays(-3),
                ExpiresUtc = DateTime.UtcNow.AddDays(-1),
                IsRevoked = false
            });

            await db.SaveChangesAsync();

            var controller = CreateController(
                db,
                Mock.Of<IForumService>(),
                Mock.Of<IContentCensorService>(),
                "viewer");

            var result = await controller.MeStatus();

            var okResult = Assert.IsType<OkObjectResult>(result);
            Assert.False(GetPropertyValue<bool>(okResult.Value!, "isBanned"));
        }

        [Fact]
        public async Task MeStatus_WhenActiveTemporaryBanExists_ReturnsBanDetails()
        {
            using var db = CreateDbContext();

            var until = DateTime.UtcNow.AddHours(5);

            db.ForumBans.Add(new ForumBan
            {
                Id = 11,
                UserId = "viewer",
                Reason = "Spam",
                CreatedUtc = DateTime.UtcNow.AddMinutes(-15),
                ExpiresUtc = until,
                IsRevoked = false
            });

            await db.SaveChangesAsync();

            var controller = CreateController(
                db,
                Mock.Of<IForumService>(),
                Mock.Of<IContentCensorService>(),
                "viewer");

            var result = await controller.MeStatus();

            var okResult = Assert.IsType<OkObjectResult>(result);

            Assert.True(GetPropertyValue<bool>(okResult.Value!, "isBanned"));
            Assert.False(GetPropertyValue<bool>(okResult.Value!, "isPermanent"));
            Assert.NotNull(GetNullablePropertyValue(okResult.Value!, "untilUtc"));
            Assert.Equal("Spam", GetPropertyValue<string>(okResult.Value!, "reason"));
        }

        [Fact]
        public async Task MeStatus_WhenActivePermanentBanExists_ReturnsPermanentBanDetails()
        {
            using var db = CreateDbContext();

            db.ForumBans.Add(new ForumBan
            {
                Id = 22,
                UserId = "viewer",
                Reason = "Severe abuse",
                CreatedUtc = DateTime.UtcNow.AddMinutes(-20),
                ExpiresUtc = null,
                IsRevoked = false
            });

            await db.SaveChangesAsync();

            var controller = CreateController(
                db,
                Mock.Of<IForumService>(),
                Mock.Of<IContentCensorService>(),
                "viewer");

            var result = await controller.MeStatus();

            var okResult = Assert.IsType<OkObjectResult>(result);

            Assert.True(GetPropertyValue<bool>(okResult.Value!, "isBanned"));
            Assert.True(GetPropertyValue<bool>(okResult.Value!, "isPermanent"));
            Assert.Null(GetNullablePropertyValue(okResult.Value!, "untilUtc"));
            Assert.Equal("Severe abuse", GetPropertyValue<string>(okResult.Value!, "reason"));
        }

        private static ForumApiController CreateController(
            ApplicationDbContext db,
            IForumService svc,
            IContentCensorService censor,
            string userId,
            params string[] roles)
        {
            var controller = new ForumApiController(db, svc, censor);

            var claims = new List<Claim>();
            if (!string.IsNullOrWhiteSpace(userId))
            {
                claims.Add(new Claim(ClaimTypes.NameIdentifier, userId));
            }

            foreach (var role in roles)
            {
                claims.Add(new Claim(ClaimTypes.Role, role));
            }

            controller.ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(
                        new ClaimsIdentity(claims, "TestAuth"))
                }
            };

            return controller;
        }

        private static ForumApiController CreateAnonymousController(
            ApplicationDbContext db,
            IForumService svc,
            IContentCensorService censor)
        {
            var controller = new ForumApiController(db, svc, censor);

            controller.ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity())
                }
            };

            return controller;
        }

        private static ApplicationDbContext CreateDbContext()
        {
            var options = new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options;

            return new ApplicationDbContext(options);
        }

        private static List<object> ToObjectList(object? value)
        {
            Assert.NotNull(value);

            var enumerable = Assert.IsAssignableFrom<IEnumerable>(value);
            var list = new List<object>();

            foreach (var item in enumerable)
            {
                if (item != null)
                {
                    list.Add(item);
                }
            }

            return list;
        }

        private static T GetPropertyValue<T>(object obj, string propertyName)
        {
            var property = obj.GetType().GetProperty(propertyName);
            Assert.NotNull(property);

            var value = property!.GetValue(obj);
            return Assert.IsType<T>(value);
        }

        private static object? GetNullablePropertyValue(object obj, string propertyName)
        {
            var property = obj.GetType().GetProperty(propertyName);
            Assert.NotNull(property);

            return property!.GetValue(obj);
        }
    }
}