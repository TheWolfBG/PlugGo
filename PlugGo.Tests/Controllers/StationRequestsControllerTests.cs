using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Primitives;
using Moq;
using PlugGo.Controllers;
using PlugGo.Data;
using PlugGo.Models;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace PlugGo.Tests.Controllers
{
    public class StationRequestsControllerTests
    {
        [Fact]
        public async Task Index_ReturnsOnlyCurrentUsersRequests_OrderedByCreatedAtDescending()
        {
            using var db = CreateDbContext();
            var userManagerMock = CreateUserManagerMock();

            db.StationRequests.AddRange(
                new StationRequest
                {
                    Id = 1,
                    UserId = "user-1",
                    Name = "Mine older",
                    Address = "Addr 1",
                    CreatedAt = DateTime.UtcNow.AddDays(-2)
                },
                new StationRequest
                {
                    Id = 2,
                    UserId = "user-2",
                    Name = "Not mine",
                    Address = "Addr 2",
                    CreatedAt = DateTime.UtcNow.AddDays(-1)
                },
                new StationRequest
                {
                    Id = 3,
                    UserId = "user-1",
                    Name = "Mine newer",
                    Address = "Addr 3",
                    CreatedAt = DateTime.UtcNow
                });

            await db.SaveChangesAsync();

            userManagerMock.Setup(x => x.GetUserId(It.IsAny<ClaimsPrincipal>())).Returns("user-1");

            var controller = CreateController(db, userManagerMock.Object, "user-1");

            var result = await controller.Index();

            var viewResult = Assert.IsType<ViewResult>(result);
            var model = Assert.IsAssignableFrom<IEnumerable<StationRequest>>(viewResult.Model).ToList();

            Assert.Equal(2, model.Count);
            Assert.Equal(3, model[0].Id);
            Assert.Equal(1, model[1].Id);
            Assert.All(model, x => Assert.Equal("user-1", x.UserId));
        }

        [Fact]
        public async Task CountNew_ReturnsOnlyFinishedAndUnseenForCurrentUser()
        {
            using var db = CreateDbContext();
            var userManagerMock = CreateUserManagerMock();

            db.StationRequests.AddRange(
                new StationRequest
                {
                    Id = 1,
                    UserId = "user-1",
                    Name = "Pending",
                    Status = StationRequestStatus.Pending,
                    SeenByUser = false
                },
                new StationRequest
                {
                    Id = 2,
                    UserId = "user-1",
                    Name = "Approved unseen",
                    Status = StationRequestStatus.Approved,
                    SeenByUser = false
                },
                new StationRequest
                {
                    Id = 3,
                    UserId = "user-1",
                    Name = "Rejected unseen",
                    Status = StationRequestStatus.Rejected,
                    SeenByUser = false
                },
                new StationRequest
                {
                    Id = 4,
                    UserId = "user-1",
                    Name = "Approved seen",
                    Status = StationRequestStatus.Approved,
                    SeenByUser = true
                },
                new StationRequest
                {
                    Id = 5,
                    UserId = "user-2",
                    Name = "Other user unseen",
                    Status = StationRequestStatus.Approved,
                    SeenByUser = false
                });

            await db.SaveChangesAsync();

            userManagerMock.Setup(x => x.GetUserId(It.IsAny<ClaimsPrincipal>())).Returns("user-1");

            var controller = CreateController(db, userManagerMock.Object, "user-1");

            var result = await controller.CountNew();

            var jsonResult = Assert.IsType<JsonResult>(result);
            Assert.Equal(2, GetPropertyValue<int>(jsonResult.Value!, "count"));
        }

        [Fact]
        public async Task MarkSeen_MarksOnlyFinishedUnseenRequestsForCurrentUser()
        {
            using var db = CreateDbContext();
            var userManagerMock = CreateUserManagerMock();

            db.StationRequests.AddRange(
                new StationRequest
                {
                    Id = 1,
                    UserId = "user-1",
                    Name = "Pending",
                    Status = StationRequestStatus.Pending,
                    SeenByUser = false
                },
                new StationRequest
                {
                    Id = 2,
                    UserId = "user-1",
                    Name = "Approved unseen",
                    Status = StationRequestStatus.Approved,
                    SeenByUser = false
                },
                new StationRequest
                {
                    Id = 3,
                    UserId = "user-1",
                    Name = "Rejected unseen",
                    Status = StationRequestStatus.Rejected,
                    SeenByUser = false
                },
                new StationRequest
                {
                    Id = 4,
                    UserId = "user-1",
                    Name = "Approved seen",
                    Status = StationRequestStatus.Approved,
                    SeenByUser = true,
                    UserSeenAt = DateTime.UtcNow.AddHours(-1)
                },
                new StationRequest
                {
                    Id = 5,
                    UserId = "user-2",
                    Name = "Other user unseen",
                    Status = StationRequestStatus.Approved,
                    SeenByUser = false
                });

            await db.SaveChangesAsync();

            userManagerMock.Setup(x => x.GetUserId(It.IsAny<ClaimsPrincipal>())).Returns("user-1");

            var controller = CreateController(db, userManagerMock.Object, "user-1");

            var before = DateTime.UtcNow;
            var result = await controller.MarkSeen();
            var after = DateTime.UtcNow;

            var okResult = Assert.IsType<OkObjectResult>(result);
            Assert.True(GetPropertyValue<bool>(okResult.Value!, "ok"));
            Assert.Equal(2, GetPropertyValue<int>(okResult.Value!, "marked"));

            var req2 = await db.StationRequests.FirstAsync(x => x.Id == 2);
            var req3 = await db.StationRequests.FirstAsync(x => x.Id == 3);
            var req1 = await db.StationRequests.FirstAsync(x => x.Id == 1);
            var req4 = await db.StationRequests.FirstAsync(x => x.Id == 4);
            var req5 = await db.StationRequests.FirstAsync(x => x.Id == 5);

            Assert.True(req2.SeenByUser);
            Assert.True(req3.SeenByUser);
            Assert.NotNull(req2.UserSeenAt);
            Assert.NotNull(req3.UserSeenAt);
            Assert.True(req2.UserSeenAt >= before.AddSeconds(-2) && req2.UserSeenAt <= after.AddSeconds(2));
            Assert.True(req3.UserSeenAt >= before.AddSeconds(-2) && req3.UserSeenAt <= after.AddSeconds(2));

            Assert.False(req1.SeenByUser);
            Assert.True(req4.SeenByUser);
            Assert.False(req5.SeenByUser);
        }

        [Fact]
        public async Task MarkSeen_WhenNothingToMark_ReturnsMarkedZero()
        {
            using var db = CreateDbContext();
            var userManagerMock = CreateUserManagerMock();

            db.StationRequests.Add(new StationRequest
            {
                Id = 1,
                UserId = "user-1",
                Name = "Pending",
                Status = StationRequestStatus.Pending,
                SeenByUser = false
            });

            await db.SaveChangesAsync();

            userManagerMock.Setup(x => x.GetUserId(It.IsAny<ClaimsPrincipal>())).Returns("user-1");

            var controller = CreateController(db, userManagerMock.Object, "user-1");

            var result = await controller.MarkSeen();

            var okResult = Assert.IsType<OkObjectResult>(result);
            Assert.True(GetPropertyValue<bool>(okResult.Value!, "ok"));
            Assert.Equal(0, GetPropertyValue<int>(okResult.Value!, "marked"));
        }

        [Fact]
        public void Create_Get_ReturnsView_WithNewViewModel()
        {
            using var db = CreateDbContext();
            var controller = CreateController(db, CreateUserManagerMock().Object);

            var result = controller.Create();

            var viewResult = Assert.IsType<ViewResult>(result);
            Assert.IsType<StationRequestCreateViewModel>(viewResult.Model);
        }

        [Fact]
        public async Task Create_Post_WhenModelStateInvalid_ReturnsView()
        {
            using var db = CreateDbContext();
            var userManagerMock = CreateUserManagerMock();

            var controller = CreateController(db, userManagerMock.Object);
            controller.ModelState.AddModelError("Name", "Required");

            var vm = new StationRequestCreateViewModel
            {
                Name = "Station",
                Address = "Address",
                Lat = 42.1,
                Lng = 23.1
            };

            var result = await controller.Create(vm, null);

            var viewResult = Assert.IsType<ViewResult>(result);
            Assert.Same(vm, viewResult.Model);
            Assert.Empty(db.StationRequests);
        }

        [Fact]
        public async Task Create_Post_WhenValid_UsesModelCoordinates_SavesRequest_AndRedirects()
        {
            using var db = CreateDbContext();
            var userManagerMock = CreateUserManagerMock();

            userManagerMock.Setup(x => x.GetUserId(It.IsAny<ClaimsPrincipal>())).Returns("user-1");

            var controller = CreateController(db, userManagerMock.Object, "user-1");

            var vm = new StationRequestCreateViewModel
            {
                Name = " Test Station ",
                Address = "Some address",
                Lat = 42.123456,
                Lng = 23.654321,
                OpeningHours = "{\"mon\":\"24/7\"}",
                ConnectorTypesCsv = "CCS,Type2",
                Description = "desc",
                PriceEurPerKwh = 0.59m
            };

            var result = await controller.Create(vm, null);

            var redirect = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Index", redirect.ActionName);

            var req = await db.StationRequests.Include(x => x.Photos).SingleAsync();
            Assert.Equal("user-1", req.UserId);
            Assert.Equal("Test Station", req.Name);
            Assert.Equal("Some address", req.Address);
            Assert.Equal(42.123456, req.Lat);
            Assert.Equal(23.654321, req.Lng);
            Assert.Equal("{\"mon\":\"24/7\"}", req.OpeningHours);
            Assert.Equal("CCS,Type2", req.ConnectorTypesCsv);
            Assert.Equal("desc", req.Description);
            Assert.Equal(0.59m, req.PriceEurPerKwh);
            Assert.Empty(req.Photos);

            var okMessage = Assert.IsType<string>(controller.TempData["ok"]);
            Assert.Contains("Заявката е изпратена успешно!", okMessage);
        }

        [Fact]
        public async Task Create_Post_WhenCoordinatesAreZero_ReadsThemFromRequestForm()
        {
            using var db = CreateDbContext();
            var userManagerMock = CreateUserManagerMock();

            userManagerMock.Setup(x => x.GetUserId(It.IsAny<ClaimsPrincipal>())).Returns("user-1");

            var controller = CreateController(db, userManagerMock.Object, "user-1");

            controller.ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = CreatePrincipal("user-1"),
                    Request =
                    {
                        Form = new FormCollection(new Dictionary<string, StringValues>
                        {
                            ["Lat"] = "42,555555",
                            ["Lng"] = "23,444444"
                        })
                    }
                }
            };

            controller.TempData = new TempDataDictionary(
                controller.HttpContext,
                Mock.Of<ITempDataProvider>());

            var vm = new StationRequestCreateViewModel
            {
                Name = "Station",
                Address = "Address",
                Lat = 0,
                Lng = 0
            };

            var result = await controller.Create(vm, null);

            var redirect = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Index", redirect.ActionName);

            var req = await db.StationRequests.SingleAsync();
            Assert.Equal(42.555555, req.Lat);
            Assert.Equal(23.444444, req.Lng);
        }

        [Fact]
        public async Task Create_Post_WhenNameMissing_UsesDefaultName()
        {
            using var db = CreateDbContext();
            var userManagerMock = CreateUserManagerMock();

            userManagerMock.Setup(x => x.GetUserId(It.IsAny<ClaimsPrincipal>())).Returns("user-1");

            var controller = CreateController(db, userManagerMock.Object, "user-1");

            var vm = new StationRequestCreateViewModel
            {
                Name = null,
                Address = "Address",
                Lat = 42.1,
                Lng = 23.1
            };

            var result = await controller.Create(vm, null);

            Assert.IsType<RedirectToActionResult>(result);

            var req = await db.StationRequests.SingleAsync();
            Assert.Equal("(без име)", req.Name);
        }

        [Fact]
        public async Task Create_Post_SavesOnlyValidImagePhotosUpTo10Mb()
        {
            using var db = CreateDbContext();
            var userManagerMock = CreateUserManagerMock();

            userManagerMock.Setup(x => x.GetUserId(It.IsAny<ClaimsPrincipal>())).Returns("user-1");

            var controller = CreateController(db, userManagerMock.Object, "user-1");

            var vm = new StationRequestCreateViewModel
            {
                Name = "Station",
                Address = "Address",
                Lat = 42.1,
                Lng = 23.1
            };

            var validImage = CreateFormFile(new byte[] { 1, 2, 3 }, "photo1.png", "image/png");
            var invalidType = CreateFormFile(new byte[] { 4, 5, 6 }, "doc.pdf", "application/pdf");
            var empty = CreateFormFile(Array.Empty<byte>(), "empty.jpg", "image/jpeg");
            var tooLarge = CreateFormFile(new byte[10 * 1024 * 1024 + 1], "big.jpg", "image/jpeg");

            var result = await controller.Create(vm, new List<IFormFile> { validImage, invalidType, empty, tooLarge });

            Assert.IsType<RedirectToActionResult>(result);

            var req = await db.StationRequests.Include(x => x.Photos).SingleAsync();
            Assert.Single(req.Photos);

            var photo = req.Photos.Single();
            Assert.Equal("photo1.png", photo.FileName);
            Assert.Equal("image/png", photo.ContentType);
            Assert.Equal(new byte[] { 1, 2, 3 }, photo.ImageData);
        }

        [Fact]
        public async Task Create_Post_WhenSaveThrows_ReturnsView_AndSetsTempDataError()
        {
            var options = new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options;

            await using var db = new ThrowingApplicationDbContext(options);

            var userManagerMock = CreateUserManagerMock();
            userManagerMock.Setup(x => x.GetUserId(It.IsAny<ClaimsPrincipal>())).Returns("user-1");

            var controller = CreateController(db, userManagerMock.Object, "user-1");

            var vm = new StationRequestCreateViewModel
            {
                Name = "Station",
                Address = "Address",
                Lat = 42.1,
                Lng = 23.1
            };

            var result = await controller.Create(vm, null);

            var viewResult = Assert.IsType<ViewResult>(result);
            Assert.Same(vm, viewResult.Model);

            var err = Assert.IsType<string>(controller.TempData["err"]);
            Assert.Contains("Грешка при запис", err);
            Assert.Contains("db fail", err);
        }

        private static StationRequestsController CreateController(
            ApplicationDbContext db,
            UserManager<IdentityUser> userManager,
            string userId = "user-1")
        {
            var controller = new StationRequestsController(db, userManager);

            controller.ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = CreatePrincipal(userId)
                }
            };

            controller.TempData = new TempDataDictionary(
                controller.HttpContext,
                Mock.Of<ITempDataProvider>());

            return controller;
        }

        private static ClaimsPrincipal CreatePrincipal(string userId)
        {
            return new ClaimsPrincipal(
                new ClaimsIdentity(
                    new[]
                    {
                        new Claim(ClaimTypes.NameIdentifier, userId)
                    },
                    "TestAuth"));
        }

        private static Mock<UserManager<IdentityUser>> CreateUserManagerMock()
        {
            var store = new Mock<IUserStore<IdentityUser>>();
            var options = Options.Create(new IdentityOptions());

            return new Mock<UserManager<IdentityUser>>(
                store.Object,
                options,
                Mock.Of<IPasswordHasher<IdentityUser>>(),
                Array.Empty<IUserValidator<IdentityUser>>(),
                Array.Empty<IPasswordValidator<IdentityUser>>(),
                Mock.Of<ILookupNormalizer>(),
                new IdentityErrorDescriber(),
                Mock.Of<IServiceProvider>(),
                Mock.Of<ILogger<UserManager<IdentityUser>>>());
        }

        private static ApplicationDbContext CreateDbContext()
        {
            var options = new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options;

            return new ApplicationDbContext(options);
        }

        private static IFormFile CreateFormFile(byte[] content, string fileName, string contentType)
        {
            var stream = new MemoryStream(content);

            return new FormFile(stream, 0, content.Length, "photos", fileName)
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

        private sealed class ThrowingApplicationDbContext : ApplicationDbContext
        {
            public ThrowingApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
                : base(options)
            {
            }

            public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
            {
                throw new Exception("db fail");
            }
        }
    }
}