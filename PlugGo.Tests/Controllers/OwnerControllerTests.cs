using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using PlugGo.Controllers;
using Xunit;

namespace PlugGo.Tests.Controllers
{
    public class OwnerControllerTests
    {
        [Fact]
        public async Task Users_WithoutFilters_ReturnsFirst50OrderedUsers_WithRolesAndViewBagData()
        {
            var userManagerMock = CreateUserManagerMock();
            var roleManagerMock = CreateRoleManagerMock();

            var users = new List<IdentityUser>
            {
                new IdentityUser { Id = "3", Email = "c@test.com", UserName = "charlie" },
                new IdentityUser { Id = "1", Email = "a@test.com", UserName = "alpha" },
                new IdentityUser { Id = "2", Email = "b@test.com", UserName = "bravo" }
            };

            SetupUsersQueryable(userManagerMock, users);
            SetupRoleManagerQueryable(roleManagerMock, new List<IdentityRole>
            {
                new IdentityRole("Admin"),
                new IdentityRole("User"),
                new IdentityRole("Owner")
            });

            userManagerMock.Setup(x => x.GetUserId(It.IsAny<ClaimsPrincipal>())).Returns("owner-1");

            userManagerMock.Setup(x => x.FindByIdAsync("1")).ReturnsAsync(users[1]);
            userManagerMock.Setup(x => x.FindByIdAsync("2")).ReturnsAsync(users[2]);
            userManagerMock.Setup(x => x.FindByIdAsync("3")).ReturnsAsync(users[0]);

            userManagerMock.Setup(x => x.GetRolesAsync(users[1])).ReturnsAsync(new List<string> { "User" });
            userManagerMock.Setup(x => x.GetRolesAsync(users[2])).ReturnsAsync(new List<string> { "Admin", "User" });
            userManagerMock.Setup(x => x.GetRolesAsync(users[0])).ReturnsAsync(new List<string> { "Owner" });

            var controller = CreateController(userManagerMock.Object, roleManagerMock.Object, "owner-1");

            var result = await controller.Users(null, null);

            var viewResult = Assert.IsType<ViewResult>(result);
            var model = Assert.IsAssignableFrom<IEnumerable<OwnerController.OwnerUserVm>>(viewResult.Model).ToList();

            Assert.Equal(3, model.Count);
            Assert.Equal("1", model[0].Id);
            Assert.Equal("2", model[1].Id);
            Assert.Equal("3", model[2].Id);

            Assert.Equal("a@test.com", model[0].Email);
            Assert.Equal("alpha", model[0].UserName);
            Assert.Equal(new List<string> { "User" }, model[0].Roles);

            Assert.Equal(new List<string> { "Admin", "User" }, model[1].Roles);
            Assert.Equal(new List<string> { "Owner" }, model[2].Roles);

            Assert.Equal(string.Empty, (string)controller.ViewBag.Q);
            Assert.Equal("All", (string)controller.ViewBag.Role);
            Assert.Equal("owner-1", (string)controller.ViewBag.CurrentUserId);

            var allRolesObj = (object)controller.ViewBag.AllRoles;
            var allRoles = Assert.IsAssignableFrom<IEnumerable<string>>(allRolesObj).ToList();
            Assert.Equal(new List<string> { "Admin", "Owner", "User" }, allRoles);
        }

        [Fact]
        public async Task Users_WithQuery_FiltersByEmailUsernameOrId()
        {
            var userManagerMock = CreateUserManagerMock();
            var roleManagerMock = CreateRoleManagerMock();

            var users = new List<IdentityUser>
            {
                new IdentityUser { Id = "abc-1", Email = "alpha@test.com", UserName = "firstuser" },
                new IdentityUser { Id = "abc-2", Email = "beta@test.com", UserName = "specialname" },
                new IdentityUser { Id = "exact-id", Email = "gamma@test.com", UserName = "thirduser" }
            };

            SetupUsersQueryable(userManagerMock, users);
            SetupRoleManagerQueryable(roleManagerMock, new List<IdentityRole>());

            userManagerMock.Setup(x => x.GetUserId(It.IsAny<ClaimsPrincipal>())).Returns("owner-1");

            userManagerMock.Setup(x => x.FindByIdAsync(It.IsAny<string>()))
                .ReturnsAsync((string id) => users.First(u => u.Id == id));

            userManagerMock.Setup(x => x.GetRolesAsync(It.IsAny<IdentityUser>()))
                .ReturnsAsync(new List<string>());

            var controller = CreateController(userManagerMock.Object, roleManagerMock.Object);

            var resultByEmail = await controller.Users("alpha", null);
            var modelByEmail = Assert.IsAssignableFrom<IEnumerable<OwnerController.OwnerUserVm>>(
                Assert.IsType<ViewResult>(resultByEmail).Model).ToList();
            Assert.Single(modelByEmail);
            Assert.Equal("abc-1", modelByEmail[0].Id);

            var resultByUsername = await controller.Users("special", null);
            var modelByUsername = Assert.IsAssignableFrom<IEnumerable<OwnerController.OwnerUserVm>>(
                Assert.IsType<ViewResult>(resultByUsername).Model).ToList();
            Assert.Single(modelByUsername);
            Assert.Equal("abc-2", modelByUsername[0].Id);

            var resultById = await controller.Users("exact-id", null);
            var modelById = Assert.IsAssignableFrom<IEnumerable<OwnerController.OwnerUserVm>>(
                Assert.IsType<ViewResult>(resultById).Model).ToList();
            Assert.Single(modelById);
            Assert.Equal("exact-id", modelById[0].Id);
        }

        [Fact]
        public async Task Users_WithRoleFilter_WhenRoleExists_ReturnsOnlyUsersInThatRole()
        {
            var userManagerMock = CreateUserManagerMock();
            var roleManagerMock = CreateRoleManagerMock();

            var users = new List<IdentityUser>
            {
                new IdentityUser { Id = "1", Email = "a@test.com", UserName = "alpha" },
                new IdentityUser { Id = "2", Email = "b@test.com", UserName = "bravo" },
                new IdentityUser { Id = "3", Email = "c@test.com", UserName = "charlie" }
            };

            SetupUsersQueryable(userManagerMock, users);
            SetupRoleManagerQueryable(roleManagerMock, new List<IdentityRole>
            {
                new IdentityRole("Admin"),
                new IdentityRole("User")
            });

            userManagerMock.Setup(x => x.GetUserId(It.IsAny<ClaimsPrincipal>())).Returns("owner-1");

            roleManagerMock.Setup(x => x.RoleExistsAsync("Admin")).ReturnsAsync(true);
            userManagerMock.Setup(x => x.GetUsersInRoleAsync("Admin"))
                .ReturnsAsync(new List<IdentityUser> { users[0], users[2] });

            userManagerMock.Setup(x => x.FindByIdAsync("1")).ReturnsAsync(users[0]);
            userManagerMock.Setup(x => x.FindByIdAsync("3")).ReturnsAsync(users[2]);

            userManagerMock.Setup(x => x.GetRolesAsync(users[0])).ReturnsAsync(new List<string> { "Admin" });
            userManagerMock.Setup(x => x.GetRolesAsync(users[2])).ReturnsAsync(new List<string> { "Admin", "User" });

            var controller = CreateController(userManagerMock.Object, roleManagerMock.Object);

            var result = await controller.Users(null, "Admin");

            var viewResult = Assert.IsType<ViewResult>(result);
            var model = Assert.IsAssignableFrom<IEnumerable<OwnerController.OwnerUserVm>>(viewResult.Model).ToList();

            Assert.Equal(2, model.Count);
            Assert.Equal(new[] { "1", "3" }, model.Select(x => x.Id).ToArray());
            Assert.Equal("Admin", (string)controller.ViewBag.Role);
        }

        [Fact]
        public async Task Users_WithRoleFilter_WhenRoleDoesNotExist_ReturnsEmptyList()
        {
            var userManagerMock = CreateUserManagerMock();
            var roleManagerMock = CreateRoleManagerMock();

            var users = new List<IdentityUser>
            {
                new IdentityUser { Id = "1", Email = "a@test.com", UserName = "alpha" }
            };

            SetupUsersQueryable(userManagerMock, users);
            SetupRoleManagerQueryable(roleManagerMock, new List<IdentityRole>());

            userManagerMock.Setup(x => x.GetUserId(It.IsAny<ClaimsPrincipal>())).Returns("owner-1");

            roleManagerMock.Setup(x => x.RoleExistsAsync("MissingRole")).ReturnsAsync(false);

            var controller = CreateController(userManagerMock.Object, roleManagerMock.Object);

            var result = await controller.Users(null, "MissingRole");

            var viewResult = Assert.IsType<ViewResult>(result);
            var model = Assert.IsAssignableFrom<IEnumerable<OwnerController.OwnerUserVm>>(viewResult.Model).ToList();

            Assert.Empty(model);
            Assert.Equal("MissingRole", (string)controller.ViewBag.Role);
        }

        [Fact]
        public async Task Users_TakesMaximum50Users()
        {
            var userManagerMock = CreateUserManagerMock();
            var roleManagerMock = CreateRoleManagerMock();

            var users = Enumerable.Range(1, 60)
                .Select(i => new IdentityUser
                {
                    Id = i.ToString(),
                    Email = $"user{i:D2}@test.com",
                    UserName = $"user{i:D2}"
                })
                .ToList();

            SetupUsersQueryable(userManagerMock, users);
            SetupRoleManagerQueryable(roleManagerMock, new List<IdentityRole>());

            userManagerMock.Setup(x => x.GetUserId(It.IsAny<ClaimsPrincipal>())).Returns("owner-1");

            userManagerMock.Setup(x => x.FindByIdAsync(It.IsAny<string>()))
                .ReturnsAsync((string id) => users.First(u => u.Id == id));

            userManagerMock.Setup(x => x.GetRolesAsync(It.IsAny<IdentityUser>()))
                .ReturnsAsync(new List<string>());

            var controller = CreateController(userManagerMock.Object, roleManagerMock.Object);

            var result = await controller.Users(null, null);

            var viewResult = Assert.IsType<ViewResult>(result);
            var model = Assert.IsAssignableFrom<IEnumerable<OwnerController.OwnerUserVm>>(viewResult.Model).ToList();

            Assert.Equal(50, model.Count);
        }

        [Fact]
        public async Task AddRole_WhenUserIdOrRoleMissing_ReturnsBadRequest()
        {
            var controller = CreateController(CreateUserManagerMock().Object, CreateRoleManagerMock().Object);

            var result1 = await controller.AddRole("", "Admin");
            var result2 = await controller.AddRole("user-1", "");

            Assert.IsType<BadRequestResult>(result1);
            Assert.IsType<BadRequestResult>(result2);
        }

        [Fact]
        public async Task AddRole_WhenTryingToModifyOwnRoles_ReturnsJsonError()
        {
            var userManagerMock = CreateUserManagerMock();
            var roleManagerMock = CreateRoleManagerMock();

            userManagerMock.Setup(x => x.GetUserId(It.IsAny<ClaimsPrincipal>())).Returns("owner-1");

            var controller = CreateController(userManagerMock.Object, roleManagerMock.Object, "owner-1");

            var result = await controller.AddRole("owner-1", "Admin");

            var payload = GetResultPayload(result);
            Assert.False(GetJsonProperty<bool>(payload, "ok"));

            var errorsObj = GetJsonProperty<object>(payload, "errors");
            var errors = Assert.IsAssignableFrom<IEnumerable<string>>(errorsObj).ToList();
            Assert.Contains("Не можеш да променяш собствените си роли.", errors);
        }

        [Fact]
        public async Task AddRole_WhenUserNotFound_ReturnsNotFound()
        {
            var userManagerMock = CreateUserManagerMock();
            var roleManagerMock = CreateRoleManagerMock();

            userManagerMock.Setup(x => x.GetUserId(It.IsAny<ClaimsPrincipal>())).Returns("owner-1");
            userManagerMock.Setup(x => x.FindByIdAsync("missing")).ReturnsAsync((IdentityUser?)null);

            var controller = CreateController(userManagerMock.Object, roleManagerMock.Object, "owner-1");

            var result = await controller.AddRole("missing", "Admin");

            Assert.IsType<NotFoundResult>(result);
        }

        [Fact]
        public async Task AddRole_WhenRoleDoesNotExist_CreatesRole_AddsRole_AndReturnsJson()
        {
            var userManagerMock = CreateUserManagerMock();
            var roleManagerMock = CreateRoleManagerMock();

            var user = new IdentityUser { Id = "user-1", Email = "user@test.com", UserName = "user" };

            userManagerMock.Setup(x => x.GetUserId(It.IsAny<ClaimsPrincipal>())).Returns("owner-1");
            userManagerMock.Setup(x => x.FindByIdAsync("user-1")).ReturnsAsync(user);
            roleManagerMock.Setup(x => x.RoleExistsAsync("Admin")).ReturnsAsync(false);
            roleManagerMock.Setup(x => x.CreateAsync(It.Is<IdentityRole>(r => r.Name == "Admin")))
                .ReturnsAsync(IdentityResult.Success);
            userManagerMock.Setup(x => x.AddToRoleAsync(user, "Admin"))
                .ReturnsAsync(IdentityResult.Success);

            var controller = CreateController(userManagerMock.Object, roleManagerMock.Object, "owner-1");

            var result = await controller.AddRole("user-1", "Admin");

            var payload = GetResultPayload(result);
            Assert.True(GetJsonProperty<bool>(payload, "ok"));

            roleManagerMock.Verify(x => x.CreateAsync(It.Is<IdentityRole>(r => r.Name == "Admin")), Times.Once);
            userManagerMock.Verify(x => x.AddToRoleAsync(user, "Admin"), Times.Once);
        }

        [Fact]
        public async Task AddRole_WhenRoleExists_DoesNotCreateRole_AndReturnsJsonErrorsWhenFailed()
        {
            var userManagerMock = CreateUserManagerMock();
            var roleManagerMock = CreateRoleManagerMock();

            var user = new IdentityUser { Id = "user-1", Email = "user@test.com", UserName = "user" };

            userManagerMock.Setup(x => x.GetUserId(It.IsAny<ClaimsPrincipal>())).Returns("owner-1");
            userManagerMock.Setup(x => x.FindByIdAsync("user-1")).ReturnsAsync(user);
            roleManagerMock.Setup(x => x.RoleExistsAsync("Admin")).ReturnsAsync(true);
            userManagerMock.Setup(x => x.AddToRoleAsync(user, "Admin"))
                .ReturnsAsync(IdentityResult.Failed(new IdentityError { Description = "Already in role" }));

            var controller = CreateController(userManagerMock.Object, roleManagerMock.Object, "owner-1");

            var result = await controller.AddRole("user-1", "Admin");

            var payload = GetResultPayload(result);
            Assert.False(GetJsonProperty<bool>(payload, "ok"));

            var errorsObj = GetJsonProperty<object>(payload, "errors");
            var errors = Assert.IsAssignableFrom<IEnumerable<string>>(errorsObj).ToList();
            Assert.Contains("Already in role", errors);

            roleManagerMock.Verify(x => x.CreateAsync(It.IsAny<IdentityRole>()), Times.Never);
        }

        [Fact]
        public async Task RemoveRole_WhenUserIdOrRoleMissing_ReturnsBadRequest()
        {
            var controller = CreateController(CreateUserManagerMock().Object, CreateRoleManagerMock().Object);

            var result1 = await controller.RemoveRole("", "Admin");
            var result2 = await controller.RemoveRole("user-1", "");

            Assert.IsType<BadRequestResult>(result1);
            Assert.IsType<BadRequestResult>(result2);
        }

        [Fact]
        public async Task RemoveRole_WhenTryingToModifyOwnRoles_ReturnsJsonError()
        {
            var userManagerMock = CreateUserManagerMock();
            var roleManagerMock = CreateRoleManagerMock();

            userManagerMock.Setup(x => x.GetUserId(It.IsAny<ClaimsPrincipal>())).Returns("owner-1");

            var controller = CreateController(userManagerMock.Object, roleManagerMock.Object, "owner-1");

            var result = await controller.RemoveRole("owner-1", "Owner");

            var payload = GetResultPayload(result);
            Assert.False(GetJsonProperty<bool>(payload, "ok"));

            var errorsObj = GetJsonProperty<object>(payload, "errors");
            var errors = Assert.IsAssignableFrom<IEnumerable<string>>(errorsObj).ToList();
            Assert.Contains("Не можеш да премахваш собствените си роли.", errors);
        }

        [Fact]
        public async Task RemoveRole_WhenUserNotFound_ReturnsNotFound()
        {
            var userManagerMock = CreateUserManagerMock();
            var roleManagerMock = CreateRoleManagerMock();

            userManagerMock.Setup(x => x.GetUserId(It.IsAny<ClaimsPrincipal>())).Returns("owner-1");
            userManagerMock.Setup(x => x.FindByIdAsync("missing")).ReturnsAsync((IdentityUser?)null);

            var controller = CreateController(userManagerMock.Object, roleManagerMock.Object, "owner-1");

            var result = await controller.RemoveRole("missing", "Admin");

            Assert.IsType<NotFoundResult>(result);
        }

        [Fact]
        public async Task RemoveRole_WhenSuccessful_ReturnsJsonOkTrue()
        {
            var userManagerMock = CreateUserManagerMock();
            var roleManagerMock = CreateRoleManagerMock();

            var user = new IdentityUser { Id = "user-1", Email = "user@test.com", UserName = "user" };

            userManagerMock.Setup(x => x.GetUserId(It.IsAny<ClaimsPrincipal>())).Returns("owner-1");
            userManagerMock.Setup(x => x.FindByIdAsync("user-1")).ReturnsAsync(user);
            userManagerMock.Setup(x => x.RemoveFromRoleAsync(user, "Admin"))
                .ReturnsAsync(IdentityResult.Success);

            var controller = CreateController(userManagerMock.Object, roleManagerMock.Object, "owner-1");

            var result = await controller.RemoveRole("user-1", "Admin");

            var payload = GetResultPayload(result);
            Assert.True(GetJsonProperty<bool>(payload, "ok"));
        }

        [Fact]
        public async Task RemoveRole_WhenFailed_ReturnsJsonWithErrors()
        {
            var userManagerMock = CreateUserManagerMock();
            var roleManagerMock = CreateRoleManagerMock();

            var user = new IdentityUser { Id = "user-1", Email = "user@test.com", UserName = "user" };

            userManagerMock.Setup(x => x.GetUserId(It.IsAny<ClaimsPrincipal>())).Returns("owner-1");
            userManagerMock.Setup(x => x.FindByIdAsync("user-1")).ReturnsAsync(user);
            userManagerMock.Setup(x => x.RemoveFromRoleAsync(user, "Admin"))
                .ReturnsAsync(IdentityResult.Failed(new IdentityError { Description = "Cannot remove role" }));

            var controller = CreateController(userManagerMock.Object, roleManagerMock.Object, "owner-1");

            var result = await controller.RemoveRole("user-1", "Admin");

            var payload = GetResultPayload(result);
            Assert.False(GetJsonProperty<bool>(payload, "ok"));

            var errorsObj = GetJsonProperty<object>(payload, "errors");
            var errors = Assert.IsAssignableFrom<IEnumerable<string>>(errorsObj).ToList();
            Assert.Contains("Cannot remove role", errors);
        }

        private static OwnerController CreateController(
            UserManager<IdentityUser> userManager,
            RoleManager<IdentityRole> roleManager,
            string currentUserId = "owner-1")
        {
            var controller = new OwnerController(userManager, roleManager);

            controller.ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(
                        new ClaimsIdentity(
                            new[]
                            {
                                new Claim(ClaimTypes.NameIdentifier, currentUserId)
                            },
                            "TestAuth"))
                }
            };

            controller.TempData = new TempDataDictionary(
                controller.HttpContext,
                Mock.Of<ITempDataProvider>());

            return controller;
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

        private static Mock<RoleManager<IdentityRole>> CreateRoleManagerMock()
        {
            var store = new Mock<IRoleStore<IdentityRole>>();

            return new Mock<RoleManager<IdentityRole>>(
                store.Object,
                Array.Empty<IRoleValidator<IdentityRole>>(),
                Mock.Of<ILookupNormalizer>(),
                new IdentityErrorDescriber(),
                Mock.Of<ILogger<RoleManager<IdentityRole>>>());
        }

        private static void SetupUsersQueryable(Mock<UserManager<IdentityUser>> userManagerMock, List<IdentityUser> users)
        {
            userManagerMock
                .Setup(x => x.Users)
                .Returns(new TestAsyncEnumerable<IdentityUser>(users));
        }

        private static void SetupRoleManagerQueryable(Mock<RoleManager<IdentityRole>> roleManagerMock, List<IdentityRole> roles)
        {
            roleManagerMock
                .Setup(x => x.Roles)
                .Returns(new TestAsyncEnumerable<IdentityRole>(roles));
        }

        private static object GetResultPayload(IActionResult result)
        {
            if (result is JsonResult jsonResult)
            {
                Assert.NotNull(jsonResult.Value);
                return jsonResult.Value!;
            }

            if (result is ObjectResult objectResult)
            {
                Assert.NotNull(objectResult.Value);
                return objectResult.Value!;
            }

            Assert.True(false, $"Expected JsonResult or ObjectResult, but got {result.GetType().FullName}");
            return null!;
        }

        private static T GetJsonProperty<T>(object obj, string propertyName)
        {
            var property = obj.GetType().GetProperty(propertyName);
            Assert.NotNull(property);

            var value = property!.GetValue(obj);

            if (typeof(T) == typeof(object))
            {
                return (T)value!;
            }

            return Assert.IsType<T>(value);
        }

        private sealed class TestAsyncQueryProvider<TEntity> : IAsyncQueryProvider
        {
            private readonly IQueryProvider _inner;

            public TestAsyncQueryProvider(IQueryProvider inner)
            {
                _inner = inner;
            }

            public IQueryable CreateQuery(Expression expression)
            {
                return new TestAsyncEnumerable<TEntity>(expression);
            }

            public IQueryable<TElement> CreateQuery<TElement>(Expression expression)
            {
                return new TestAsyncEnumerable<TElement>(expression);
            }

            public object? Execute(Expression expression)
            {
                return _inner.Execute(expression);
            }

            public TResult Execute<TResult>(Expression expression)
            {
                return _inner.Execute<TResult>(expression);
            }

            public TResult ExecuteAsync<TResult>(Expression expression, CancellationToken cancellationToken = default)
            {
                return Execute<TResult>(expression);
            }
        }

        private sealed class TestAsyncEnumerable<T> : EnumerableQuery<T>, IAsyncEnumerable<T>, IQueryable<T>
        {
            public TestAsyncEnumerable(IEnumerable<T> enumerable)
                : base(enumerable)
            {
            }

            public TestAsyncEnumerable(Expression expression)
                : base(expression)
            {
            }

            public IAsyncEnumerator<T> GetAsyncEnumerator(CancellationToken cancellationToken = default)
            {
                return new TestAsyncEnumerator<T>(this.AsEnumerable().GetEnumerator());
            }

            IQueryProvider IQueryable.Provider => new TestAsyncQueryProvider<T>(this);
        }

        private sealed class TestAsyncEnumerator<T> : IAsyncEnumerator<T>
        {
            private readonly IEnumerator<T> _inner;

            public TestAsyncEnumerator(IEnumerator<T> inner)
            {
                _inner = inner;
            }

            public T Current => _inner.Current;

            public ValueTask DisposeAsync()
            {
                _inner.Dispose();
                return ValueTask.CompletedTask;
            }

            public ValueTask<bool> MoveNextAsync()
            {
                return ValueTask.FromResult(_inner.MoveNext());
            }
        }
    }
}