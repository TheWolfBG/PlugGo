using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Moq;
using PlugGo.Controllers;
using PlugGo.Models;
using Xunit;
using IdentitySignInResult = Microsoft.AspNetCore.Identity.SignInResult;

namespace PlugGo.Tests.Controllers
{
    public class AccountControllerTests
    {
        private readonly Mock<UserManager<IdentityUser>> _userManagerMock;
        private readonly Mock<SignInManager<IdentityUser>> _signInManagerMock;
        private readonly Mock<RoleManager<IdentityRole>> _roleManagerMock;

        public AccountControllerTests()
        {
            _userManagerMock = CreateUserManagerMock();
            _signInManagerMock = CreateSignInManagerMock(_userManagerMock.Object);
            _roleManagerMock = CreateRoleManagerMock();
        }

        [Fact]
        public void Login_Get_ReturnsView_WithLoginViewModel_AndReturnUrl()
        {
            var controller = CreateController();

            var result = controller.Login("/stations/details/5");

            var viewResult = Assert.IsType<ViewResult>(result);
            var model = Assert.IsType<LoginViewModel>(viewResult.Model);
            Assert.Equal("/stations/details/5", model.ReturnUrl);
        }

        [Fact]
        public void Login_Get_ReturnsView_WithLoginViewModel_AndNullReturnUrl()
        {
            var controller = CreateController();

            var result = controller.Login();

            var viewResult = Assert.IsType<ViewResult>(result);
            var model = Assert.IsType<LoginViewModel>(viewResult.Model);
            Assert.Null(model.ReturnUrl);
        }

        [Fact]
        public async Task Login_Post_InvalidModelState_ReturnsView_WithSameModel()
        {
            var controller = CreateController();
            controller.ModelState.AddModelError("Email", "Required");

            var model = new LoginViewModel
            {
                Email = "test@example.com",
                Password = "Password123!",
                RememberMe = true,
                ReturnUrl = "/home"
            };

            var result = await controller.Login(model);

            var viewResult = Assert.IsType<ViewResult>(result);
            var returnedModel = Assert.IsType<LoginViewModel>(viewResult.Model);

            Assert.Same(model, returnedModel);
            _userManagerMock.Verify(x => x.FindByEmailAsync(It.IsAny<string>()), Times.Never);
            _signInManagerMock.Verify(x =>
                x.PasswordSignInAsync(
                    It.IsAny<IdentityUser>(),
                    It.IsAny<string>(),
                    It.IsAny<bool>(),
                    It.IsAny<bool>()), Times.Never);
        }

        [Fact]
        public async Task Login_Post_UserNotFound_AddsModelError_AndReturnsView()
        {
            var controller = CreateController();

            var model = new LoginViewModel
            {
                Email = "missing@example.com",
                Password = "Password123!",
                RememberMe = false
            };

            _userManagerMock
                .Setup(x => x.FindByEmailAsync(model.Email))
                .ReturnsAsync((IdentityUser?)null);

            var result = await controller.Login(model);

            var viewResult = Assert.IsType<ViewResult>(result);
            var returnedModel = Assert.IsType<LoginViewModel>(viewResult.Model);

            Assert.Same(model, returnedModel);
            Assert.False(controller.ModelState.IsValid);
            Assert.Contains(controller.ModelState, kvp => kvp.Value != null && kvp.Value.Errors.Count > 0);

            _signInManagerMock.Verify(x =>
                x.PasswordSignInAsync(
                    It.IsAny<IdentityUser>(),
                    It.IsAny<string>(),
                    It.IsAny<bool>(),
                    It.IsAny<bool>()), Times.Never);
        }

        [Fact]
        public async Task Login_Post_Succeeded_WithLocalReturnUrl_RedirectsToReturnUrl()
        {
            var controller = CreateController();
            SetupUrlHelper(controller, isLocalUrl: true);

            var user = new IdentityUser
            {
                Id = "user-1",
                Email = "test@example.com",
                UserName = "test@example.com"
            };

            var model = new LoginViewModel
            {
                Email = "test@example.com",
                Password = "Password123!",
                RememberMe = true,
                ReturnUrl = "/reservations/my"
            };

            _userManagerMock
                .Setup(x => x.FindByEmailAsync(model.Email))
                .ReturnsAsync(user);

            _signInManagerMock
                .Setup(x => x.PasswordSignInAsync(user, model.Password, model.RememberMe, true))
                .ReturnsAsync(IdentitySignInResult.Success);

            var result = await controller.Login(model);

            var redirectResult = Assert.IsType<RedirectResult>(result);
            Assert.Equal("/reservations/my", redirectResult.Url);

            _userManagerMock.Verify(x => x.FindByEmailAsync(model.Email), Times.Once);
            _signInManagerMock.Verify(x =>
                x.PasswordSignInAsync(user, model.Password, model.RememberMe, true), Times.Once);
        }

        [Fact]
        public async Task Login_Post_Succeeded_WithNonLocalReturnUrl_RedirectsToHomeIndex()
        {
            var controller = CreateController();
            SetupUrlHelper(controller, isLocalUrl: false);

            var user = new IdentityUser
            {
                Id = "user-1",
                Email = "test@example.com",
                UserName = "test@example.com"
            };

            var model = new LoginViewModel
            {
                Email = "test@example.com",
                Password = "Password123!",
                RememberMe = false,
                ReturnUrl = "https://evil-site.example"
            };

            _userManagerMock
                .Setup(x => x.FindByEmailAsync(model.Email))
                .ReturnsAsync(user);

            _signInManagerMock
                .Setup(x => x.PasswordSignInAsync(user, model.Password, model.RememberMe, true))
                .ReturnsAsync(IdentitySignInResult.Success);

            var result = await controller.Login(model);

            var redirectToActionResult = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Index", redirectToActionResult.ActionName);
            Assert.Equal("Home", redirectToActionResult.ControllerName);
        }

        [Fact]
        public async Task Login_Post_Succeeded_WithEmptyReturnUrl_RedirectsToHomeIndex()
        {
            var controller = CreateController();

            var user = new IdentityUser
            {
                Id = "user-1",
                Email = "test@example.com",
                UserName = "test@example.com"
            };

            var model = new LoginViewModel
            {
                Email = "test@example.com",
                Password = "Password123!",
                RememberMe = false,
                ReturnUrl = ""
            };

            _userManagerMock
                .Setup(x => x.FindByEmailAsync(model.Email))
                .ReturnsAsync(user);

            _signInManagerMock
                .Setup(x => x.PasswordSignInAsync(user, model.Password, model.RememberMe, true))
                .ReturnsAsync(IdentitySignInResult.Success);

            var result = await controller.Login(model);

            var redirectToActionResult = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Index", redirectToActionResult.ActionName);
            Assert.Equal("Home", redirectToActionResult.ControllerName);
        }

        [Fact]
        public async Task Login_Post_Failed_ReturnsView_WithInvalidLoginAttemptError()
        {
            var controller = CreateController();

            var user = new IdentityUser
            {
                Id = "user-1",
                Email = "test@example.com",
                UserName = "test@example.com"
            };

            var model = new LoginViewModel
            {
                Email = "test@example.com",
                Password = "WrongPassword",
                RememberMe = false
            };

            _userManagerMock
                .Setup(x => x.FindByEmailAsync(model.Email))
                .ReturnsAsync(user);

            _signInManagerMock
                .Setup(x => x.PasswordSignInAsync(user, model.Password, model.RememberMe, true))
                .ReturnsAsync(IdentitySignInResult.Failed);

            var result = await controller.Login(model);

            var viewResult = Assert.IsType<ViewResult>(result);
            var returnedModel = Assert.IsType<LoginViewModel>(viewResult.Model);

            Assert.Same(model, returnedModel);
            Assert.False(controller.ModelState.IsValid);
            Assert.Contains(controller.ModelState, kvp => kvp.Value != null && kvp.Value.Errors.Count > 0);
        }

        [Fact]
        public async Task Login_Post_LockedOut_ReturnsView_WithLockedOutError()
        {
            var controller = CreateController();

            var user = new IdentityUser
            {
                Id = "user-1",
                Email = "test@example.com",
                UserName = "test@example.com"
            };

            var model = new LoginViewModel
            {
                Email = "test@example.com",
                Password = "Password123!",
                RememberMe = false
            };

            _userManagerMock
                .Setup(x => x.FindByEmailAsync(model.Email))
                .ReturnsAsync(user);

            _signInManagerMock
                .Setup(x => x.PasswordSignInAsync(user, model.Password, model.RememberMe, true))
                .ReturnsAsync(IdentitySignInResult.LockedOut);

            var result = await controller.Login(model);

            var viewResult = Assert.IsType<ViewResult>(result);
            var returnedModel = Assert.IsType<LoginViewModel>(viewResult.Model);

            Assert.Same(model, returnedModel);
            Assert.False(controller.ModelState.IsValid);
            Assert.Contains(controller.ModelState, kvp => kvp.Value != null && kvp.Value.Errors.Count > 0);
        }

        [Fact]
        public void Register_Get_ReturnsView_WithRegisterViewModel_AndReturnUrl()
        {
            var controller = CreateController();

            var result = controller.Register("/account/login");

            var viewResult = Assert.IsType<ViewResult>(result);
            var model = Assert.IsType<RegisterViewModel>(viewResult.Model);
            Assert.Equal("/account/login", model.ReturnUrl);
        }

        [Fact]
        public void Register_Get_ReturnsView_WithRegisterViewModel_AndNullReturnUrl()
        {
            var controller = CreateController();

            var result = controller.Register();

            var viewResult = Assert.IsType<ViewResult>(result);
            var model = Assert.IsType<RegisterViewModel>(viewResult.Model);
            Assert.Null(model.ReturnUrl);
        }

        [Fact]
        public async Task Register_Post_InvalidModelState_ReturnsView_WithSameModel()
        {
            var controller = CreateController();
            controller.ModelState.AddModelError("Email", "Required");

            var model = new RegisterViewModel
            {
                Email = "newuser@example.com",
                Password = "Password123!",
                ConfirmPassword = "Password123!",
                ReturnUrl = "/home"
            };

            var result = await controller.Register(model);

            var viewResult = Assert.IsType<ViewResult>(result);
            var returnedModel = Assert.IsType<RegisterViewModel>(viewResult.Model);

            Assert.Same(model, returnedModel);
            _userManagerMock.Verify(x => x.CreateAsync(It.IsAny<IdentityUser>(), It.IsAny<string>()), Times.Never);
            _roleManagerMock.Verify(x => x.RoleExistsAsync(It.IsAny<string>()), Times.Never);
            _userManagerMock.Verify(x => x.AddToRoleAsync(It.IsAny<IdentityUser>(), It.IsAny<string>()), Times.Never);
        }

        [Fact]
        public async Task Register_Post_Succeeded_WhenUserRoleDoesNotExist_CreatesRole_AddsUserToRole_AndRedirectsToLogin()
        {
            var controller = CreateController();

            var model = new RegisterViewModel
            {
                Email = "newuser@example.com",
                Password = "Password123!",
                ConfirmPassword = "Password123!",
                ReturnUrl = "/chargingstations"
            };

            IdentityUser? createdUser = null;

            _userManagerMock
                .Setup(x => x.CreateAsync(It.IsAny<IdentityUser>(), model.Password))
                .Callback<IdentityUser, string>((user, _) => createdUser = user)
                .ReturnsAsync(IdentityResult.Success);

            _roleManagerMock
                .Setup(x => x.RoleExistsAsync("User"))
                .ReturnsAsync(false);

            _roleManagerMock
                .Setup(x => x.CreateAsync(It.Is<IdentityRole>(r => r.Name == "User")))
                .ReturnsAsync(IdentityResult.Success);

            _userManagerMock
                .Setup(x => x.AddToRoleAsync(It.IsAny<IdentityUser>(), "User"))
                .ReturnsAsync(IdentityResult.Success);

            var result = await controller.Register(model);

            var redirectToActionResult = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Login", redirectToActionResult.ActionName);
            Assert.Null(redirectToActionResult.ControllerName);
            Assert.NotNull(redirectToActionResult.RouteValues);
            Assert.Equal(model.ReturnUrl, redirectToActionResult.RouteValues["returnUrl"]);

            Assert.NotNull(createdUser);
            Assert.Equal(model.Email, createdUser!.Email);
            Assert.Equal(model.Email, createdUser.UserName);
            Assert.False(createdUser.EmailConfirmed);

            _roleManagerMock.Verify(x => x.RoleExistsAsync("User"), Times.Once);
            _roleManagerMock.Verify(x => x.CreateAsync(It.Is<IdentityRole>(r => r.Name == "User")), Times.Once);
            _userManagerMock.Verify(x => x.AddToRoleAsync(It.IsAny<IdentityUser>(), "User"), Times.Once);
        }

        [Fact]
        public async Task Register_Post_Succeeded_WhenUserRoleAlreadyExists_DoesNotCreateRole_AddsUserToRole_AndRedirectsToLogin()
        {
            var controller = CreateController();

            var model = new RegisterViewModel
            {
                Email = "newuser@example.com",
                Password = "Password123!",
                ConfirmPassword = "Password123!",
                ReturnUrl = "/somewhere"
            };

            _userManagerMock
                .Setup(x => x.CreateAsync(It.IsAny<IdentityUser>(), model.Password))
                .ReturnsAsync(IdentityResult.Success);

            _roleManagerMock
                .Setup(x => x.RoleExistsAsync("User"))
                .ReturnsAsync(true);

            _userManagerMock
                .Setup(x => x.AddToRoleAsync(It.IsAny<IdentityUser>(), "User"))
                .ReturnsAsync(IdentityResult.Success);

            var result = await controller.Register(model);

            var redirectToActionResult = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Login", redirectToActionResult.ActionName);
            Assert.NotNull(redirectToActionResult.RouteValues);
            Assert.Equal(model.ReturnUrl, redirectToActionResult.RouteValues["returnUrl"]);

            _roleManagerMock.Verify(x => x.RoleExistsAsync("User"), Times.Once);
            _roleManagerMock.Verify(x => x.CreateAsync(It.IsAny<IdentityRole>()), Times.Never);
            _userManagerMock.Verify(x => x.AddToRoleAsync(It.IsAny<IdentityUser>(), "User"), Times.Once);
        }

        [Fact]
        public async Task Register_Post_CreateFailed_AddsErrorsToModelState_AndReturnsView()
        {
            var controller = CreateController();

            var model = new RegisterViewModel
            {
                Email = "newuser@example.com",
                Password = "123",
                ConfirmPassword = "123"
            };

            var identityResult = IdentityResult.Failed(
                new IdentityError { Description = "Password is too weak." },
                new IdentityError { Description = "Email is already taken." });

            _userManagerMock
                .Setup(x => x.CreateAsync(It.IsAny<IdentityUser>(), model.Password))
                .ReturnsAsync(identityResult);

            var result = await controller.Register(model);

            var viewResult = Assert.IsType<ViewResult>(result);
            var returnedModel = Assert.IsType<RegisterViewModel>(viewResult.Model);

            Assert.Same(model, returnedModel);
            Assert.False(controller.ModelState.IsValid);
            Assert.Equal(2, GetModelStateErrorCount(controller));

            _roleManagerMock.Verify(x => x.RoleExistsAsync(It.IsAny<string>()), Times.Never);
            _roleManagerMock.Verify(x => x.CreateAsync(It.IsAny<IdentityRole>()), Times.Never);
            _userManagerMock.Verify(x => x.AddToRoleAsync(It.IsAny<IdentityUser>(), It.IsAny<string>()), Times.Never);
        }

        [Fact]
        public async Task Logout_Post_SignsOut_AndRedirectsToHomeIndex()
        {
            var controller = CreateController();

            _signInManagerMock
                .Setup(x => x.SignOutAsync())
                .Returns(Task.CompletedTask);

            var result = await controller.Logout();

            var redirectToActionResult = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Index", redirectToActionResult.ActionName);
            Assert.Equal("Home", redirectToActionResult.ControllerName);

            _signInManagerMock.Verify(x => x.SignOutAsync(), Times.Once);
        }

        [Fact]
        public void AccessDenied_ReturnsView()
        {
            var controller = CreateController();

            var result = controller.AccessDenied();

            Assert.IsType<ViewResult>(result);
        }

        private AccountController CreateController()
        {
            var controller = new AccountController(
                _userManagerMock.Object,
                _signInManagerMock.Object,
                _roleManagerMock.Object);

            controller.ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext()
            };

            controller.TempData = new TempDataDictionary(
                controller.HttpContext,
                Mock.Of<ITempDataProvider>());

            return controller;
        }

        private static void SetupUrlHelper(Controller controller, bool isLocalUrl)
        {
            var urlHelperMock = new Mock<IUrlHelper>();
            urlHelperMock
                .Setup(x => x.IsLocalUrl(It.IsAny<string>()))
                .Returns(isLocalUrl);

            controller.Url = urlHelperMock.Object;
        }

        private static int GetModelStateErrorCount(Controller controller)
        {
            var count = 0;

            foreach (var entry in controller.ModelState.Values)
            {
                if (entry != null)
                {
                    count += entry.Errors.Count;
                }
            }

            return count;
        }

        private static Mock<UserManager<IdentityUser>> CreateUserManagerMock()
        {
            var store = new Mock<IUserStore<IdentityUser>>();

            return new Mock<UserManager<IdentityUser>>(
                store.Object,
                null!,
                null!,
                null!,
                null!,
                null!,
                null!,
                null!,
                null!);
        }

        private static Mock<SignInManager<IdentityUser>> CreateSignInManagerMock(UserManager<IdentityUser> userManager)
        {
            var contextAccessor = new Mock<IHttpContextAccessor>();
            var claimsFactory = new Mock<IUserClaimsPrincipalFactory<IdentityUser>>();

            return new Mock<SignInManager<IdentityUser>>(
                userManager,
                contextAccessor.Object,
                claimsFactory.Object,
                null!,
                null!,
                null!,
                null!);
        }

        private static Mock<RoleManager<IdentityRole>> CreateRoleManagerMock()
        {
            var store = new Mock<IRoleStore<IdentityRole>>();

            return new Mock<RoleManager<IdentityRole>>(
                store.Object,
                null!,
                null!,
                null!,
                null!);
        }
    }
}