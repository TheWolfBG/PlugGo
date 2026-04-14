using System;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.ViewComponents;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Moq;
using PlugGo.Data;
using PlugGo.Models;
using PlugGo.ViewComponents;
using Xunit;

namespace PlugGo.Tests.ViewComponents
{
    public class RequestsBadgeViewComponentTests
    {
        [Fact]
        public async Task InvokeAsync_WhenUserIsNotAuthenticated_ReturnsZero()
        {
            using var db = CreateDbContext();
            var userManagerMock = CreateUserManagerMock();

            var httpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity())
            };

            var component = CreateComponent(db, userManagerMock.Object, httpContext);

            var result = await component.InvokeAsync();

            var viewResult = Assert.IsType<ViewViewComponentResult>(result);
            Assert.Equal(0, Assert.IsType<int>(viewResult.ViewData!.Model));
        }

        [Fact]
        public async Task InvokeAsync_WhenDebugBadgeIsOne_ReturnsSeven()
        {
            using var db = CreateDbContext();
            var userManagerMock = CreateUserManagerMock();

            var httpContext = new DefaultHttpContext
            {
                User = CreatePrincipal("user-1")
            };
            httpContext.Request.QueryString = new QueryString("?debugBadge=1");

            var component = CreateComponent(db, userManagerMock.Object, httpContext);

            var result = await component.InvokeAsync();

            var viewResult = Assert.IsType<ViewViewComponentResult>(result);
            Assert.Equal(7, Assert.IsType<int>(viewResult.ViewData!.Model));
        }

        [Fact]
        public async Task InvokeAsync_ReturnsOnlyFinishedAndUnseenRequestsForCurrentUser()
        {
            using var db = CreateDbContext();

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
                    Name = "Other user",
                    Status = StationRequestStatus.Approved,
                    SeenByUser = false
                });

            await db.SaveChangesAsync();

            var userManagerMock = CreateUserManagerMock();
            userManagerMock
                .Setup(x => x.GetUserId(It.IsAny<ClaimsPrincipal>()))
                .Returns("user-1");

            var httpContext = new DefaultHttpContext
            {
                User = CreatePrincipal("user-1")
            };

            var component = CreateComponent(db, userManagerMock.Object, httpContext);

            var result = await component.InvokeAsync();

            var viewResult = Assert.IsType<ViewViewComponentResult>(result);
            Assert.Equal(2, Assert.IsType<int>(viewResult.ViewData!.Model));
        }

        [Fact]
        public async Task InvokeAsync_WhenNoMatchingRequests_ReturnsZero()
        {
            using var db = CreateDbContext();

            db.StationRequests.Add(new StationRequest
            {
                Id = 1,
                UserId = "user-1",
                Name = "Pending",
                Status = StationRequestStatus.Pending,
                SeenByUser = false
            });

            await db.SaveChangesAsync();

            var userManagerMock = CreateUserManagerMock();
            userManagerMock
                .Setup(x => x.GetUserId(It.IsAny<ClaimsPrincipal>()))
                .Returns("user-1");

            var httpContext = new DefaultHttpContext
            {
                User = CreatePrincipal("user-1")
            };

            var component = CreateComponent(db, userManagerMock.Object, httpContext);

            var result = await component.InvokeAsync();

            var viewResult = Assert.IsType<ViewViewComponentResult>(result);
            Assert.Equal(0, Assert.IsType<int>(viewResult.ViewData!.Model));
        }

        private static RequestsBadgeViewComponent CreateComponent(
            ApplicationDbContext db,
            UserManager<IdentityUser> userManager,
            HttpContext httpContext)
        {
            return new RequestsBadgeViewComponent(db, userManager)
            {
                ViewComponentContext = new ViewComponentContext
                {
                    ViewContext = new Microsoft.AspNetCore.Mvc.Rendering.ViewContext
                    {
                        HttpContext = httpContext
                    }
                }
            };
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
                Mock.Of<Microsoft.Extensions.Logging.ILogger<UserManager<IdentityUser>>>());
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