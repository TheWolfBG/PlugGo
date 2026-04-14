using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Moq;
using PlugGo.Controllers;
using PlugGo.Infrastructure.Auth;
using PlugGo.Models.Forum;
using PlugGo.Services;
using PlugGo.Services.Forums;
using Xunit;

namespace PlugGo.Tests.Controllers
{
    public class ForumControllerTests
    {
        [Fact]
        public async Task Index_WhenAnonymous_CallsServiceWithoutPending_AndReturnsView()
        {
            var topics = new List<ForumTopic>
            {
                new ForumTopic
                {
                    Id = 1,
                    Title = "Topic 1",
                    Body = "Body 1",
                    AuthorId = "user-1",
                    AuthorDisplayName = "User 1",
                    CreatedUtc = DateTime.UtcNow,
                    IsApproved = true
                }
            };

            var svcMock = new Mock<IForumService>();
            svcMock
                .Setup(x => x.GetTopicsAsync("abc", 2, 15, false, It.IsAny<CancellationToken>()))
                .ReturnsAsync((topics, 37));

            var controller = CreateController(svcMock.Object, roles: Array.Empty<string>(), isAuthenticated: false);

            var result = await controller.Index("abc", 2, 15);

            var viewResult = Assert.IsType<ViewResult>(result);
            var model = Assert.IsAssignableFrom<IEnumerable<ForumTopic>>(viewResult.Model);

            Assert.Single(model);
            Assert.Equal("abc", controller.ViewBag.Query);
            Assert.Equal(2, controller.ViewBag.Page);
            Assert.Equal(37, controller.ViewBag.Total);
            Assert.Equal(15, controller.ViewBag.PageSize);

            svcMock.Verify(
                x => x.GetTopicsAsync("abc", 2, 15, false, It.IsAny<CancellationToken>()),
                Times.Once);
        }

        [Fact]
        public async Task Index_WhenAdmin_CallsServiceWithIncludePendingTrue()
        {
            var topics = new List<ForumTopic>();

            var svcMock = new Mock<IForumService>();
            svcMock
                .Setup(x => x.GetTopicsAsync(null, 1, 20, true, It.IsAny<CancellationToken>()))
                .ReturnsAsync((topics, 0));

            var controller = CreateController(svcMock.Object, roles: new[] { ForumRoles.Admin });

            var result = await controller.Index(null, 1, 20);

            Assert.IsType<ViewResult>(result);
            svcMock.Verify(
                x => x.GetTopicsAsync(null, 1, 20, true, It.IsAny<CancellationToken>()),
                Times.Once);
        }

        [Fact]
        public void Create_Get_ReturnsView()
        {
            var controller = CreateController(Mock.Of<IForumService>());

            var result = controller.Create();

            Assert.IsType<ViewResult>(result);
        }

        [Fact]
        public async Task Create_Post_WhenTitleAndBodyAreEmpty_ReturnsViewWithModelError()
        {
            var controller = CreateController(Mock.Of<IForumService>());

            var vm = new ForumController.CreateTopicVm
            {
                Title = "   ",
                Body = ""
            };

            var result = await controller.Create(vm);

            var viewResult = Assert.IsType<ViewResult>(result);
            var returnedVm = Assert.IsType<ForumController.CreateTopicVm>(viewResult.Model);

            Assert.Same(vm, returnedVm);
            Assert.False(controller.ModelState.IsValid);
        }

        [Fact]
        public async Task Create_Post_WhenValid_CreatesTopic_SetsTempData_AndRedirects()
        {
            var svcMock = new Mock<IForumService>();
            svcMock
                .Setup(x => x.CreateTopicAsync(
                    "user-1",
                    It.IsAny<string>(),
                    "Test title",
                    "Test body",
                    It.IsAny<CancellationToken>()))
                .ReturnsAsync(55);

            var controller = CreateController(svcMock.Object, userId: "user-1", displayName: "Test User");

            var vm = new ForumController.CreateTopicVm
            {
                Title = "Test title",
                Body = "Test body"
            };

            var result = await controller.Create(vm);

            var redirectResult = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Details", redirectResult.ActionName);
            Assert.NotNull(redirectResult.RouteValues);
            Assert.Equal(55, redirectResult.RouteValues["id"]);
            Assert.Equal("Темата е изпратена за одобрение.", controller.TempData["Info"]);

            svcMock.Verify(x => x.CreateTopicAsync(
                "user-1",
                It.IsAny<string>(),
                "Test title",
                "Test body",
                It.IsAny<CancellationToken>()), Times.Once);
        }

        [Fact]
        public async Task Details_WhenTopicIsNull_ReturnsNotFound()
        {
            var svcMock = new Mock<IForumService>();
            svcMock
                .Setup(x => x.GetTopicAsync(10, false, It.IsAny<CancellationToken>()))
                .ReturnsAsync((ForumTopic?)null);

            var controller = CreateController(svcMock.Object, isAuthenticated: false);

            var result = await controller.Details(10);

            Assert.IsType<NotFoundResult>(result);
        }

        [Fact]
        public async Task Details_WhenTopicIsDeleted_ReturnsNotFound()
        {
            var svcMock = new Mock<IForumService>();
            svcMock
                .Setup(x => x.GetTopicAsync(10, false, It.IsAny<CancellationToken>()))
                .ReturnsAsync(new ForumTopic
                {
                    Id = 10,
                    Title = "Deleted",
                    Body = "Body",
                    AuthorId = "author-1",
                    AuthorDisplayName = "Author",
                    CreatedUtc = DateTime.UtcNow,
                    IsDeleted = true
                });

            var controller = CreateController(svcMock.Object, isAuthenticated: false);

            var result = await controller.Details(10);

            Assert.IsType<NotFoundResult>(result);
        }

        [Fact]
        public async Task Details_WhenPending_AndViewerIsNotPrivilegedAndNotAuthor_ReturnsForbid()
        {
            var svcMock = new Mock<IForumService>();
            svcMock
                .Setup(x => x.GetTopicAsync(11, false, It.IsAny<CancellationToken>()))
                .ReturnsAsync(new ForumTopic
                {
                    Id = 11,
                    Title = "Pending",
                    Body = "Body",
                    AuthorId = "author-1",
                    AuthorDisplayName = "Author",
                    CreatedUtc = DateTime.UtcNow,
                    IsApproved = false,
                    IsDeleted = false
                });

            var controller = CreateController(svcMock.Object, userId: "other-user");

            var result = await controller.Details(11);

            Assert.IsType<ForbidResult>(result);
        }

        [Fact]
        public async Task Details_WhenPending_AndViewerIsAuthor_ReturnsView()
        {
            var topic = new ForumTopic
            {
                Id = 12,
                Title = "Pending",
                Body = "Body",
                AuthorId = "author-1",
                AuthorDisplayName = "Author",
                CreatedUtc = DateTime.UtcNow,
                IsApproved = false,
                IsDeleted = false
            };

            var svcMock = new Mock<IForumService>();
            svcMock
                .Setup(x => x.GetTopicAsync(12, false, It.IsAny<CancellationToken>()))
                .ReturnsAsync(topic);

            var controller = CreateController(svcMock.Object, userId: "author-1");

            var result = await controller.Details(12);

            var viewResult = Assert.IsType<ViewResult>(result);
            Assert.Same(topic, viewResult.Model);
        }

        [Fact]
        public async Task Details_WhenPending_AndViewerIsModerator_ReturnsView()
        {
            var topic = new ForumTopic
            {
                Id = 13,
                Title = "Pending",
                Body = "Body",
                AuthorId = "author-1",
                AuthorDisplayName = "Author",
                CreatedUtc = DateTime.UtcNow,
                IsApproved = false,
                IsDeleted = false
            };

            var svcMock = new Mock<IForumService>();
            svcMock
                .Setup(x => x.GetTopicAsync(13, false, It.IsAny<CancellationToken>()))
                .ReturnsAsync(topic);

            var controller = CreateController(svcMock.Object, roles: new[] { ForumRoles.ForumModerator });

            var result = await controller.Details(13);

            var viewResult = Assert.IsType<ViewResult>(result);
            Assert.Same(topic, viewResult.Model);
        }

        [Fact]
        public async Task PostMessage_WhenUserIsBanned_ReturnsBadRequest()
        {
            var svcMock = new Mock<IForumService>();
            svcMock
                .Setup(x => x.IsUserBannedAsync("user-1", It.IsAny<CancellationToken>()))
                .ReturnsAsync(true);

            var controller = CreateController(svcMock.Object, userId: "user-1");

            var result = await controller.PostMessage(1, "content", null);

            var badRequest = Assert.IsType<BadRequestObjectResult>(result);
            Assert.Equal("Блокиран профил.", badRequest.Value);
        }

        [Fact]
        public async Task PostMessage_WhenValidAndViewerIsRegularUser_UsesPublicHtml_AndReturnsOkPayload()
        {
            var createdUtc = DateTime.UtcNow.AddMinutes(-5);
            IEnumerable<(Stream stream, string fileName, string contentType, long size)>? capturedFiles = null;

            var post = new ForumPost
            {
                Id = 101,
                TopicId = 5,
                AuthorId = "user-1",
                AuthorDisplayName = "Regular User",
                RawContent = "hello world",
                Content = "hello world",
                CreatedUtc = createdUtc,
                EditedUtc = null
            };

            var svcMock = new Mock<IForumService>();
            svcMock
                .Setup(x => x.IsUserBannedAsync("user-1", It.IsAny<CancellationToken>()))
                .ReturnsAsync(false);

            svcMock
                .Setup(x => x.CreatePostAsync(
                    5,
                    "user-1",
                    It.IsAny<string>(),
                    "hello world",
                    It.IsAny<IEnumerable<(Stream stream, string fileName, string contentType, long size)>>(),
                    It.IsAny<CancellationToken>()))
                .Callback<int, string, string, string, IEnumerable<(Stream stream, string fileName, string contentType, long size)>, CancellationToken>(
                    (_, _, _, _, files, _) => capturedFiles = files)
                .ReturnsAsync(post);

            var censorMock = new Mock<IContentCensorService>();
            censorMock
                .Setup(x => x.RenderPublicHtmlAsync("hello world"))
                .ReturnsAsync("<p>hello world</p>");

            var controller = CreateController(
                svcMock.Object,
                censorMock.Object,
                userId: "user-1",
                displayName: "Regular User");

            var result = await controller.PostMessage(5, "hello world", null);

            var okResult = Assert.IsType<OkObjectResult>(result);

            Assert.NotNull(capturedFiles);
            Assert.Empty(capturedFiles!);

            Assert.Equal(101L, GetPropertyValue<long>(okResult.Value!, "id"));
            Assert.Equal("hello world", GetPropertyValue<string>(okResult.Value!, "rawContent"));
            Assert.Equal("<p>hello world</p>", GetPropertyValue<string>(okResult.Value!, "htmlContent"));
            Assert.Equal("Regular User", GetPropertyValue<string>(okResult.Value!, "authorDisplayName"));
            Assert.False(GetPropertyValue<bool>(okResult.Value!, "edited"));
            Assert.True(GetPropertyValue<bool>(okResult.Value!, "canEdit"));
            Assert.False(GetPropertyValue<bool>(okResult.Value!, "canDelete"));

            var attachments = ToObjectList(GetNullablePropertyValue(okResult.Value!, "attachments"));
            Assert.Empty(attachments);

            censorMock.Verify(x => x.RenderPublicHtmlAsync("hello world"), Times.Once);
            censorMock.Verify(x => x.RenderPrivilegedHtmlAsync(It.IsAny<string>()), Times.Never);
        }

        [Fact]
        public async Task PostMessage_WhenValidAndViewerIsAdmin_UsesPrivilegedHtml_AndCanDeleteTrue()
        {
            var post = new ForumPost
            {
                Id = 202,
                TopicId = 9,
                AuthorId = "admin-1",
                AuthorDisplayName = "Admin User",
                RawContent = "staff text",
                Content = "staff text",
                CreatedUtc = DateTime.UtcNow,
                EditedUtc = DateTime.UtcNow
            };

            var svcMock = new Mock<IForumService>();
            svcMock
                .Setup(x => x.IsUserBannedAsync("admin-1", It.IsAny<CancellationToken>()))
                .ReturnsAsync(false);

            svcMock
                .Setup(x => x.CreatePostAsync(
                    9,
                    "admin-1",
                    It.IsAny<string>(),
                    "staff text",
                    It.IsAny<IEnumerable<(Stream stream, string fileName, string contentType, long size)>>(),
                    It.IsAny<CancellationToken>()))
                .ReturnsAsync(post);

            var censorMock = new Mock<IContentCensorService>();
            censorMock
                .Setup(x => x.RenderPrivilegedHtmlAsync("staff text"))
                .ReturnsAsync("<span>staff text</span>");

            var controller = CreateController(
                svcMock.Object,
                censorMock.Object,
                userId: "admin-1",
                displayName: "Admin User",
                roles: new[] { ForumRoles.Admin });

            var result = await controller.PostMessage(9, "staff text", null);

            var okResult = Assert.IsType<OkObjectResult>(result);

            Assert.Equal(202L, GetPropertyValue<long>(okResult.Value!, "id"));
            Assert.Equal("<span>staff text</span>", GetPropertyValue<string>(okResult.Value!, "htmlContent"));
            Assert.True(GetPropertyValue<bool>(okResult.Value!, "edited"));
            Assert.True(GetPropertyValue<bool>(okResult.Value!, "canDelete"));

            censorMock.Verify(x => x.RenderPrivilegedHtmlAsync("staff text"), Times.Once);
            censorMock.Verify(x => x.RenderPublicHtmlAsync(It.IsAny<string>()), Times.Never);
        }

        [Fact]
        public async Task PostMessage_FiltersFiles_BeforeCallingService()
        {
            IEnumerable<(Stream stream, string fileName, string contentType, long size)>? capturedFiles = null;

            var post = new ForumPost
            {
                Id = 303,
                TopicId = 15,
                AuthorId = "user-1",
                AuthorDisplayName = "User",
                RawContent = "msg",
                Content = "msg",
                CreatedUtc = DateTime.UtcNow
            };

            var svcMock = new Mock<IForumService>();
            svcMock
                .Setup(x => x.IsUserBannedAsync("user-1", It.IsAny<CancellationToken>()))
                .ReturnsAsync(false);

            svcMock
                .Setup(x => x.CreatePostAsync(
                    15,
                    "user-1",
                    It.IsAny<string>(),
                    "msg",
                    It.IsAny<IEnumerable<(Stream stream, string fileName, string contentType, long size)>>(),
                    It.IsAny<CancellationToken>()))
                .Callback<int, string, string, string, IEnumerable<(Stream stream, string fileName, string contentType, long size)>, CancellationToken>(
                    (_, _, _, _, files, _) => capturedFiles = files.ToList())
                .ReturnsAsync(post);

            var censorMock = new Mock<IContentCensorService>();
            censorMock
                .Setup(x => x.RenderPublicHtmlAsync("msg"))
                .ReturnsAsync("html");

            var controller = CreateController(
                svcMock.Object,
                censorMock.Object,
                userId: "user-1",
                displayName: "User");

            var files = new List<IFormFile>
            {
                CreateFormFile(new byte[] { 1, 2, 3 }, "image.png", "image/png"),
                CreateFormFile(new byte[] { 4, 5, 6 }, "doc.pdf", "application/pdf"),
                CreateFormFile(new byte[] { 7, 8, 9 }, "docx.docx", "application/vnd.openxmlformats-officedocument.wordprocessingml.document"),
                CreateFormFile(new byte[] { 1, 2 }, "bad.exe", "application/octet-stream"),
                CreateFormFile(Array.Empty<byte>(), "empty.txt", "text/plain")
            };

            var result = await controller.PostMessage(15, "msg", files);

            Assert.IsType<OkObjectResult>(result);
            Assert.NotNull(capturedFiles);

            var list = capturedFiles!.ToList();
            Assert.Equal(3, list.Count);
            Assert.Contains(list, x => x.fileName == "image.png" && x.contentType == "image/png");
            Assert.Contains(list, x => x.fileName == "doc.pdf" && x.contentType == "application/pdf");
            Assert.Contains(list, x => x.fileName == "docx.docx" && x.contentType == "application/vnd.openxmlformats-officedocument.wordprocessingml.document");
            Assert.DoesNotContain(list, x => x.fileName == "bad.exe");
            Assert.DoesNotContain(list, x => x.fileName == "empty.txt");
        }

        [Fact]
        public async Task EditMessage_WhenServiceReturnsNull_ReturnsForbid()
        {
            var svcMock = new Mock<IForumService>();
            svcMock
                .Setup(x => x.EditPostAsync(11, "user-1", "edited", It.IsAny<CancellationToken>()))
                .ReturnsAsync((ForumPost?)null);

            var controller = CreateController(svcMock.Object, userId: "user-1");

            var result = await controller.EditMessage(11, "edited");

            Assert.IsType<ForbidResult>(result);
        }

        [Fact]
        public async Task EditMessage_WhenServiceReturnsPost_ReturnsOk()
        {
            var svcMock = new Mock<IForumService>();
            svcMock
                .Setup(x => x.EditPostAsync(11, "user-1", "edited", It.IsAny<CancellationToken>()))
                .ReturnsAsync(new ForumPost
                {
                    Id = 11,
                    TopicId = 1,
                    AuthorId = "user-1",
                    AuthorDisplayName = "User",
                    RawContent = "edited",
                    Content = "edited",
                    CreatedUtc = DateTime.UtcNow,
                    EditedUtc = DateTime.UtcNow
                });

            var controller = CreateController(svcMock.Object, userId: "user-1");

            var result = await controller.EditMessage(11, "edited");

            Assert.IsType<OkResult>(result);
        }

        [Fact]
        public async Task MyTopics_ReturnsOnlyCurrentUsersTopics_OrderedDescending()
        {
            var older = DateTime.UtcNow.AddDays(-2);
            var newer = DateTime.UtcNow.AddDays(-1);

            var topics = new List<ForumTopic>
            {
                new ForumTopic
                {
                    Id = 1,
                    Title = "Mine older",
                    Body = "Body",
                    AuthorId = "user-1",
                    AuthorDisplayName = "User",
                    CreatedUtc = older,
                    IsApproved = true
                },
                new ForumTopic
                {
                    Id = 2,
                    Title = "Not mine",
                    Body = "Body",
                    AuthorId = "other-user",
                    AuthorDisplayName = "Other",
                    CreatedUtc = DateTime.UtcNow,
                    IsApproved = true
                },
                new ForumTopic
                {
                    Id = 3,
                    Title = "Mine newer",
                    Body = "Body",
                    AuthorId = "user-1",
                    AuthorDisplayName = "User",
                    CreatedUtc = newer,
                    IsApproved = false
                }
            };

            var svcMock = new Mock<IForumService>();
            svcMock
                .Setup(x => x.GetTopicsAsync(null, 1, 200, true, It.IsAny<CancellationToken>()))
                .ReturnsAsync((topics, topics.Count));

            var controller = CreateController(svcMock.Object, userId: "user-1");

            var result = await controller.MyTopics();

            var viewResult = Assert.IsType<ViewResult>(result);
            var model = Assert.IsAssignableFrom<IEnumerable<ForumTopic>>(viewResult.Model).ToList();

            Assert.Equal(2, model.Count);
            Assert.Equal(3, model[0].Id);
            Assert.Equal(1, model[1].Id);
            Assert.All(model, x => Assert.Equal("user-1", x.AuthorId));
        }

        private static ForumController CreateController(
            IForumService svc,
            IContentCensorService? censor = null,
            string userId = "user-1",
            string displayName = "Test User",
            string[]? roles = null,
            bool isAuthenticated = true)
        {
            var controller = new ForumController(svc, censor ?? Mock.Of<IContentCensorService>());

            var claims = new List<Claim>();

            if (isAuthenticated)
            {
                claims.Add(new Claim(ClaimTypes.NameIdentifier, userId));
                claims.Add(new Claim(ClaimTypes.Name, displayName));
            }

            if (roles != null)
            {
                foreach (var role in roles)
                {
                    claims.Add(new Claim(ClaimTypes.Role, role));
                }
            }

            controller.ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(
                        new ClaimsIdentity(claims, isAuthenticated ? "TestAuth" : null))
                }
            };

            controller.TempData = new TempDataDictionary(
                controller.HttpContext,
                Mock.Of<ITempDataProvider>());

            return controller;
        }

        private static IFormFile CreateFormFile(byte[] bytes, string fileName, string contentType)
        {
            var stream = new MemoryStream(bytes);

            return new FormFile(stream, 0, bytes.Length, "files", fileName)
            {
                Headers = new HeaderDictionary(),
                ContentType = contentType
            };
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
    }
}