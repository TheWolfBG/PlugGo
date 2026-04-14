using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Moq;
using PlugGo.Controllers;
using PlugGo.Data;
using PlugGo.Models;
using PlugGo.Models.AiAssistant;
using PlugGo.Services.AiAssistant;
using Xunit;

namespace PlugGo.Tests.Controllers
{
    public class AiAssistantControllerTests
    {
        [Fact]
        public async Task Chat_WithExistingUserProfile_ReturnsJsonResult_WithServiceResponse()
        {
            var userId = "user-123";
            using var db = CreateDbContext();

            db.UserProfiles.Add(new UserProfile
            {
                ApplicationUserId = userId,
                FullName = "Ivan Petrov",
                City = "Burgas",
                Language = "bg",
                VehicleType = "EV",
                VehicleBrand = "Tesla",
                VehicleModel = "Model 3",
                VehicleYear = 2022,
                VehicleTrim = "Long Range",
                PreferredConnectorsCsv = "Type2, CCS, CHAdeMO"
            });

            await db.SaveChangesAsync();

            var request = new AiChatRequest
            {
                Message = "Каква е разликата между AC и DC?"
            };

            var serviceResponse = new AiChatResponse
            {
                Answer = "AC е променлив ток, DC е прав ток."
            };

            AiChatRequest? capturedRequest = null;
            AiUserContext? capturedContext = null;

            var aiMock = new Mock<IAiAssistantService>();
            aiMock
                .Setup(x => x.AskAsync(It.IsAny<AiChatRequest>(), It.IsAny<AiUserContext>()))
                .Callback<AiChatRequest, AiUserContext>((req, ctx) =>
                {
                    capturedRequest = req;
                    capturedContext = ctx;
                })
                .ReturnsAsync(serviceResponse);

            var controller = CreateController(aiMock.Object, db, userId);

            var result = await controller.Chat(request);

            var jsonResult = Assert.IsType<JsonResult>(result);
            var returnedModel = Assert.IsType<AiChatResponse>(jsonResult.Value);

            Assert.Same(serviceResponse, returnedModel);

            Assert.NotNull(capturedRequest);
            Assert.Same(request, capturedRequest);

            Assert.NotNull(capturedContext);
            Assert.Equal(userId, capturedContext!.UserId);
            Assert.Equal("Ivan Petrov", capturedContext.FullName);
            Assert.Equal("Burgas", capturedContext.City);
            Assert.Equal("bg", capturedContext.Language);
            Assert.Equal("EV", capturedContext.VehicleType);
            Assert.Equal("Tesla", capturedContext.VehicleBrand);
            Assert.Equal("Model 3", capturedContext.VehicleModel);
            Assert.Equal(2022, capturedContext.VehicleYear);
            Assert.Equal("Long Range", capturedContext.VehicleTrim);

            Assert.NotNull(capturedContext.PreferredConnectors);
            Assert.Equal(3, capturedContext.PreferredConnectors.Count);
            Assert.Contains("Type2", capturedContext.PreferredConnectors);
            Assert.Contains("CCS", capturedContext.PreferredConnectors);
            Assert.Contains("CHAdeMO", capturedContext.PreferredConnectors);

            aiMock.Verify(x => x.AskAsync(It.IsAny<AiChatRequest>(), It.IsAny<AiUserContext>()), Times.Once);
        }

        [Fact]
        public async Task Chat_WithoutUserProfile_ReturnsJsonResult_WithServiceResponse_AndMinimalContext()
        {
            var userId = "user-no-profile";
            using var db = CreateDbContext();

            var request = new AiChatRequest
            {
                Message = "Има ли бързи зарядни наблизо?"
            };

            var serviceResponse = new AiChatResponse
            {
                Answer = "Нямам достатъчно информация за локацията ти."
            };

            AiUserContext? capturedContext = null;

            var aiMock = new Mock<IAiAssistantService>();
            aiMock
                .Setup(x => x.AskAsync(It.IsAny<AiChatRequest>(), It.IsAny<AiUserContext>()))
                .Callback<AiChatRequest, AiUserContext>((_, ctx) => capturedContext = ctx)
                .ReturnsAsync(serviceResponse);

            var controller = CreateController(aiMock.Object, db, userId);

            var result = await controller.Chat(request);

            var jsonResult = Assert.IsType<JsonResult>(result);
            var returnedModel = Assert.IsType<AiChatResponse>(jsonResult.Value);

            Assert.Same(serviceResponse, returnedModel);

            Assert.NotNull(capturedContext);
            Assert.Equal(userId, capturedContext!.UserId);
            Assert.Null(capturedContext.FullName);
            Assert.Null(capturedContext.City);
            Assert.Null(capturedContext.Language);
            Assert.Null(capturedContext.VehicleType);
            Assert.Null(capturedContext.VehicleBrand);
            Assert.Null(capturedContext.VehicleModel);
            Assert.Null(capturedContext.VehicleYear);
            Assert.Null(capturedContext.VehicleTrim);

            Assert.NotNull(capturedContext.PreferredConnectors);
            Assert.Empty(capturedContext.PreferredConnectors);

            aiMock.Verify(x => x.AskAsync(It.IsAny<AiChatRequest>(), It.IsAny<AiUserContext>()), Times.Once);
        }

        [Fact]
        public async Task Chat_WithProfileAndEmptyPreferredConnectorsCsv_PassesEmptyConnectorList()
        {
            var userId = "user-empty-connectors";
            using var db = CreateDbContext();

            db.UserProfiles.Add(new UserProfile
            {
                ApplicationUserId = userId,
                FullName = "Petar Georgiev",
                City = "Sofia",
                Language = "bg",
                VehicleType = "PHEV",
                VehicleBrand = "BMW",
                VehicleModel = "330e",
                VehicleYear = 2021,
                VehicleTrim = "M Sport",
                PreferredConnectorsCsv = null
            });

            await db.SaveChangesAsync();

            var request = new AiChatRequest
            {
                Message = "Какъв конектор ми трябва?"
            };

            var serviceResponse = new AiChatResponse
            {
                Answer = "Зависи от автомобила ти."
            };

            AiUserContext? capturedContext = null;

            var aiMock = new Mock<IAiAssistantService>();
            aiMock
                .Setup(x => x.AskAsync(It.IsAny<AiChatRequest>(), It.IsAny<AiUserContext>()))
                .Callback<AiChatRequest, AiUserContext>((_, ctx) => capturedContext = ctx)
                .ReturnsAsync(serviceResponse);

            var controller = CreateController(aiMock.Object, db, userId);

            var result = await controller.Chat(request);

            var jsonResult = Assert.IsType<JsonResult>(result);
            Assert.IsType<AiChatResponse>(jsonResult.Value);

            Assert.NotNull(capturedContext);
            Assert.Equal(userId, capturedContext!.UserId);
            Assert.NotNull(capturedContext.PreferredConnectors);
            Assert.Empty(capturedContext.PreferredConnectors);
        }

        [Fact]
        public async Task Chat_PassesSameRequestInstanceToService()
        {
            var userId = "user-req-check";
            using var db = CreateDbContext();

            var request = new AiChatRequest
            {
                Message = "Кажи ми нещо за CCS"
            };

            var serviceResponse = new AiChatResponse
            {
                Answer = "CCS е стандарт за DC зареждане."
            };

            AiChatRequest? capturedRequest = null;

            var aiMock = new Mock<IAiAssistantService>();
            aiMock
                .Setup(x => x.AskAsync(It.IsAny<AiChatRequest>(), It.IsAny<AiUserContext>()))
                .Callback<AiChatRequest, AiUserContext>((req, _) => capturedRequest = req)
                .ReturnsAsync(serviceResponse);

            var controller = CreateController(aiMock.Object, db, userId);

            var result = await controller.Chat(request);

            var jsonResult = Assert.IsType<JsonResult>(result);
            Assert.IsType<AiChatResponse>(jsonResult.Value);

            Assert.NotNull(capturedRequest);
            Assert.Same(request, capturedRequest);
        }

        [Fact]
        public void Quick_ReturnsJsonResult_WithQuickQuestionsFromService()
        {
            using var db = CreateDbContext();

            var quickQuestions = new List<string>
            {
                "Каква е разликата между Type 2 и CCS?",
                "Какво означава AC срещу DC зареждане?",
                "Какво е CHAdeMO?"
            };

            var aiMock = new Mock<IAiAssistantService>();
            aiMock
                .Setup(x => x.GetQuickQuestions())
                .Returns(quickQuestions);

            var controller = CreateController(aiMock.Object, db, "user-quick");

            var result = controller.Quick();

            var jsonResult = Assert.IsType<JsonResult>(result);
            var returnedQuestions = Assert.IsAssignableFrom<IEnumerable<string>>(jsonResult.Value);

            Assert.Equal(3, returnedQuestions.Count());
            Assert.Equal(quickQuestions, returnedQuestions.ToList());

            aiMock.Verify(x => x.GetQuickQuestions(), Times.Once);
            aiMock.Verify(x => x.AskAsync(It.IsAny<AiChatRequest>(), It.IsAny<AiUserContext>()), Times.Never);
        }

        [Fact]
        public async Task Chat_UsesMatchingUserProfileByApplicationUserId()
        {
            var targetUserId = "target-user";
            using var db = CreateDbContext();

            db.UserProfiles.Add(new UserProfile
            {
                ApplicationUserId = "other-user",
                FullName = "Wrong User",
                City = "Varna",
                Language = "en",
                VehicleType = "Hybrid",
                VehicleBrand = "Toyota",
                VehicleModel = "Prius",
                VehicleYear = 2018,
                VehicleTrim = "Base",
                PreferredConnectorsCsv = "Type1"
            });

            db.UserProfiles.Add(new UserProfile
            {
                ApplicationUserId = targetUserId,
                FullName = "Correct User",
                City = "Plovdiv",
                Language = "bg",
                VehicleType = "EV",
                VehicleBrand = "Hyundai",
                VehicleModel = "Kona",
                VehicleYear = 2020,
                VehicleTrim = "Premium",
                PreferredConnectorsCsv = "Type2,CCS"
            });

            await db.SaveChangesAsync();

            var request = new AiChatRequest
            {
                Message = "Какво зареждане поддържам?"
            };

            var serviceResponse = new AiChatResponse
            {
                Answer = "Поддържаш Type2 и CCS."
            };

            AiUserContext? capturedContext = null;

            var aiMock = new Mock<IAiAssistantService>();
            aiMock
                .Setup(x => x.AskAsync(It.IsAny<AiChatRequest>(), It.IsAny<AiUserContext>()))
                .Callback<AiChatRequest, AiUserContext>((_, ctx) => capturedContext = ctx)
                .ReturnsAsync(serviceResponse);

            var controller = CreateController(aiMock.Object, db, targetUserId);

            var result = await controller.Chat(request);

            var jsonResult = Assert.IsType<JsonResult>(result);
            Assert.IsType<AiChatResponse>(jsonResult.Value);

            Assert.NotNull(capturedContext);
            Assert.Equal(targetUserId, capturedContext!.UserId);
            Assert.Equal("Correct User", capturedContext.FullName);
            Assert.Equal("Plovdiv", capturedContext.City);
            Assert.Equal("bg", capturedContext.Language);
            Assert.Equal("EV", capturedContext.VehicleType);
            Assert.Equal("Hyundai", capturedContext.VehicleBrand);
            Assert.Equal("Kona", capturedContext.VehicleModel);
            Assert.Equal(2020, capturedContext.VehicleYear);
            Assert.Equal("Premium", capturedContext.VehicleTrim);

            Assert.NotNull(capturedContext.PreferredConnectors);
            Assert.Equal(2, capturedContext.PreferredConnectors.Count);
            Assert.Contains("Type2", capturedContext.PreferredConnectors);
            Assert.Contains("CCS", capturedContext.PreferredConnectors);
            Assert.DoesNotContain("Type1", capturedContext.PreferredConnectors);
        }

        private static AiAssistantController CreateController(
            IAiAssistantService aiService,
            ApplicationDbContext db,
            string userId)
        {
            var controller = new AiAssistantController(aiService, db);

            var httpContext = new DefaultHttpContext();
            httpContext.User = new ClaimsPrincipal(
                new ClaimsIdentity(
                    new[]
                    {
                        new Claim(ClaimTypes.NameIdentifier, userId)
                    },
                    "TestAuthType"));

            controller.ControllerContext = new ControllerContext
            {
                HttpContext = httpContext
            };

            return controller;
        }

        private static ApplicationDbContext CreateDbContext()
        {
            var options = new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseInMemoryDatabase(System.Guid.NewGuid().ToString())
                .Options;

            return new ApplicationDbContext(options);
        }
    }
}