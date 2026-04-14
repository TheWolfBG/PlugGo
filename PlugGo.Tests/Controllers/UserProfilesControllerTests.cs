using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.EntityFrameworkCore;
using Moq;
using PlugGo.Controllers;
using PlugGo.Data;
using PlugGo.Models;
using Xunit;

namespace PlugGo.Tests.Controllers
{
    public class UserProfilesControllerTests
    {
        [Fact]
        public async Task MyProfile_Get_WhenProfileDoesNotExist_CreatesDefaultProfile_AndReturnsView()
        {
            using var db = CreateDbContext();
            var controller = CreateController(db, "user-1");

            var result = await controller.MyProfile();

            var viewResult = Assert.IsType<ViewResult>(result);
            var model = Assert.IsType<UserProfile>(viewResult.Model);

            Assert.Equal("user-1", model.ApplicationUserId);
            Assert.Equal("bg", model.Language);
            Assert.True((bool)controller.ViewBag.IsMyProfile);

            var saved = await db.UserProfiles.SingleAsync();
            Assert.Equal("user-1", saved.ApplicationUserId);
            Assert.Equal("bg", saved.Language);
        }

        [Fact]
        public async Task MyProfile_Get_WhenProfileExists_ReturnsExistingProfile()
        {
            using var db = CreateDbContext();

            db.UserProfiles.Add(new UserProfile
            {
                Id = 1,
                ApplicationUserId = "user-1",
                FullName = "Test User",
                Language = "en"
            });
            await db.SaveChangesAsync();

            var controller = CreateController(db, "user-1");

            var result = await controller.MyProfile();

            var viewResult = Assert.IsType<ViewResult>(result);
            var model = Assert.IsType<UserProfile>(viewResult.Model);

            Assert.Equal(1, model.Id);
            Assert.Equal("Test User", model.FullName);
            Assert.Equal("en", model.Language);
            Assert.True((bool)controller.ViewBag.IsMyProfile);
            Assert.Equal(1, await db.UserProfiles.CountAsync());
        }

        [Fact]
        public async Task MyProfile_Post_WhenProfileDoesNotExist_CreatesNewProfile_SavesFields_AndRedirects()
        {
            using var db = CreateDbContext();
            var controller = CreateController(db, "user-1");

            var input = new UserProfile
            {
                FullName = "John Doe",
                Phone = "123456",
                CarModel = "Tesla Model 3",
                City = "Sofia",
                Language = "EN",
                Bio = "Bio text",
                VehicleType = "EV",
                VehicleBrand = "Tesla",
                VehicleModel = "Model 3",
                VehicleYear = 2022,
                VehicleTrim = "Long Range"
            };

            var result = await controller.MyProfile(
                input,
                new[] { "CCS", "Type2", "CCS" },
                null,
                false);

            var redirect = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("MyProfile", redirect.ActionName);

            var profile = await db.UserProfiles.SingleAsync();
            Assert.Equal("user-1", profile.ApplicationUserId);
            Assert.Equal("John Doe", profile.FullName);
            Assert.Equal("123456", profile.Phone);
            Assert.Equal("Tesla Model 3", profile.CarModel);
            Assert.Equal("Sofia", profile.City);
            Assert.Equal("en", profile.Language);
            Assert.Equal("Bio text", profile.Bio);
            Assert.Equal("EV", profile.VehicleType);
            Assert.Equal("Tesla", profile.VehicleBrand);
            Assert.Equal("Model 3", profile.VehicleModel);
            Assert.Equal(2022, profile.VehicleYear);
            Assert.Equal("Long Range", profile.VehicleTrim);
            Assert.Equal("CCS,Type2", profile.PreferredConnectorsCsv);

            Assert.Equal("Профилът беше запазен успешно ✅", controller.TempData["Info"]);
        }

        [Fact]
        public async Task MyProfile_Post_WhenProfileExists_UpdatesExistingProfile()
        {
            using var db = CreateDbContext();

            db.UserProfiles.Add(new UserProfile
            {
                Id = 1,
                ApplicationUserId = "user-1",
                FullName = "Old Name",
                Language = "bg",
                PreferredConnectorsCsv = "Old"
            });
            await db.SaveChangesAsync();

            var controller = CreateController(db, "user-1");

            var input = new UserProfile
            {
                FullName = "New Name",
                Phone = "999",
                CarModel = "BMW i4",
                City = "Burgas",
                Language = "de",
                Bio = "Updated bio",
                VehicleType = "EV",
                VehicleBrand = "BMW",
                VehicleModel = "i4",
                VehicleYear = 2024,
                VehicleTrim = "M50"
            };

            var result = await controller.MyProfile(
                input,
                new[] { "Type2" },
                null,
                false);

            var redirect = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("MyProfile", redirect.ActionName);

            var profile = await db.UserProfiles.SingleAsync();
            Assert.Equal(1, profile.Id);
            Assert.Equal("New Name", profile.FullName);
            Assert.Equal("999", profile.Phone);
            Assert.Equal("BMW i4", profile.CarModel);
            Assert.Equal("Burgas", profile.City);
            Assert.Equal("de", profile.Language);
            Assert.Equal("Updated bio", profile.Bio);
            Assert.Equal("EV", profile.VehicleType);
            Assert.Equal("BMW", profile.VehicleBrand);
            Assert.Equal("i4", profile.VehicleModel);
            Assert.Equal(2024, profile.VehicleYear);
            Assert.Equal("M50", profile.VehicleTrim);
            Assert.Equal("Type2", profile.PreferredConnectorsCsv);
        }

        [Fact]
        public async Task MyProfile_Post_WhenLanguageIsBlank_DefaultsToBg()
        {
            using var db = CreateDbContext();
            var controller = CreateController(db, "user-1");

            var input = new UserProfile
            {
                FullName = "User",
                Language = "   "
            };

            var result = await controller.MyProfile(input, null, null, false);

            Assert.IsType<RedirectToActionResult>(result);

            var profile = await db.UserProfiles.SingleAsync();
            Assert.Equal("bg", profile.Language);
        }

        [Fact]
        public async Task MyProfile_Post_WhenConnectorsNull_ClearsPreferredConnectorsCsv()
        {
            using var db = CreateDbContext();

            db.UserProfiles.Add(new UserProfile
            {
                Id = 1,
                ApplicationUserId = "user-1",
                PreferredConnectorsCsv = "CCS,Type2"
            });
            await db.SaveChangesAsync();

            var controller = CreateController(db, "user-1");

            var input = new UserProfile
            {
                FullName = "User"
            };

            var result = await controller.MyProfile(input, null, null, false);

            Assert.IsType<RedirectToActionResult>(result);

            var profile = await db.UserProfiles.SingleAsync();
            Assert.Null(profile.PreferredConnectorsCsv);
        }

        [Fact]
        public async Task MyProfile_Post_WhenRemovePhotoTrue_RemovesExistingPhoto()
        {
            using var db = CreateDbContext();

            db.UserProfiles.Add(new UserProfile
            {
                Id = 1,
                ApplicationUserId = "user-1",
                FullName = "User",
                ProfilePhotoData = new byte[] { 1, 2, 3 },
                ProfilePhotoContentType = "image/png",
                ProfilePhotoFileName = "old.png",
                ProfilePhotoUploadedUtc = DateTime.UtcNow.AddDays(-1)
            });
            await db.SaveChangesAsync();

            var controller = CreateController(db, "user-1");

            var input = new UserProfile
            {
                FullName = "User"
            };

            var result = await controller.MyProfile(input, null, null, true);

            Assert.IsType<RedirectToActionResult>(result);

            var profile = await db.UserProfiles.SingleAsync();
            Assert.Null(profile.ProfilePhotoData);
            Assert.Null(profile.ProfilePhotoContentType);
            Assert.Null(profile.ProfilePhotoFileName);
            Assert.Null(profile.ProfilePhotoUploadedUtc);
        }

        [Fact]
        public async Task MyProfile_Post_WhenPhotoIsInvalidType_RedirectsWithoutSavingPhoto()
        {
            using var db = CreateDbContext();
            var controller = CreateController(db, "user-1");

            var input = new UserProfile
            {
                FullName = "User"
            };

            var file = CreateFormFile(new byte[] { 1, 2, 3 }, "doc.pdf", "application/pdf");

            var result = await controller.MyProfile(input, null, file, false);

            var redirect = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("MyProfile", redirect.ActionName);

            Assert.Equal("Невалиден файл. Качи снимка (PNG/JPG/WebP).", controller.TempData["Info"]);
            Assert.Empty(db.UserProfiles);
        }

        [Fact]
        public async Task MyProfile_Post_WhenPhotoIsTooLarge_RedirectsWithoutSavingPhoto()
        {
            using var db = CreateDbContext();
            var controller = CreateController(db, "user-1");

            var input = new UserProfile
            {
                FullName = "User"
            };

            var file = CreateFormFile(new byte[2 * 1024 * 1024 + 1], "big.jpg", "image/jpeg");

            var result = await controller.MyProfile(input, null, file, false);

            var redirect = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("MyProfile", redirect.ActionName);

            Assert.Equal("Снимката е твърде голяма. Максимум 2MB.", controller.TempData["Info"]);
            Assert.Empty(db.UserProfiles);
        }

        [Fact]
        public async Task MyProfile_Post_WhenPhotoValid_SavesPhoto()
        {
            using var db = CreateDbContext();
            var controller = CreateController(db, "user-1");

            var input = new UserProfile
            {
                FullName = "User"
            };

            var file = CreateFormFile(new byte[] { 10, 20, 30 }, "avatar.png", "image/png");

            var before = DateTime.UtcNow;
            var result = await controller.MyProfile(input, null, file, false);
            var after = DateTime.UtcNow;

            Assert.IsType<RedirectToActionResult>(result);

            var profile = await db.UserProfiles.SingleAsync();
            Assert.Equal(new byte[] { 10, 20, 30 }, profile.ProfilePhotoData);
            Assert.Equal("image/png", profile.ProfilePhotoContentType);
            Assert.Equal("avatar.png", profile.ProfilePhotoFileName);
            Assert.NotNull(profile.ProfilePhotoUploadedUtc);
            Assert.True(profile.ProfilePhotoUploadedUtc >= before.AddSeconds(-2));
            Assert.True(profile.ProfilePhotoUploadedUtc <= after.AddSeconds(2));
        }

        [Fact]
        public async Task ProfilePhoto_WhenAnonymousAndNoUserId_ReturnsNotFound()
        {
            using var db = CreateDbContext();
            var controller = CreateAnonymousController(db);

            var result = await controller.ProfilePhoto(null);

            Assert.IsType<NotFoundResult>(result);
        }

        [Fact]
        public async Task ProfilePhoto_WhenProfileMissing_ReturnsNotFound()
        {
            using var db = CreateDbContext();
            var controller = CreateController(db, "user-1");

            var result = await controller.ProfilePhoto("missing-user");

            Assert.IsType<NotFoundResult>(result);
        }

        [Fact]
        public async Task ProfilePhoto_WhenPhotoMissing_ReturnsNotFound()
        {
            using var db = CreateDbContext();

            db.UserProfiles.Add(new UserProfile
            {
                Id = 1,
                ApplicationUserId = "user-1",
                FullName = "User",
                ProfilePhotoData = null
            });
            await db.SaveChangesAsync();

            var controller = CreateController(db, "user-1");

            var result = await controller.ProfilePhoto("user-1");

            Assert.IsType<NotFoundResult>(result);
        }

        [Fact]
        public async Task ProfilePhoto_WhenUserIdNotProvided_UsesCurrentUser_AndReturnsFile()
        {
            using var db = CreateDbContext();

            db.UserProfiles.Add(new UserProfile
            {
                Id = 1,
                ApplicationUserId = "user-1",
                FullName = "User",
                ProfilePhotoData = new byte[] { 1, 2, 3 },
                ProfilePhotoContentType = "image/png"
            });
            await db.SaveChangesAsync();

            var controller = CreateController(db, "user-1");

            var result = await controller.ProfilePhoto(null);

            var file = Assert.IsType<FileContentResult>(result);
            Assert.Equal("image/png", file.ContentType);
            Assert.Equal(new byte[] { 1, 2, 3 }, file.FileContents);
        }

        [Fact]
        public async Task ProfilePhoto_WhenContentTypeMissing_DefaultsToImageJpeg()
        {
            using var db = CreateDbContext();

            db.UserProfiles.Add(new UserProfile
            {
                Id = 1,
                ApplicationUserId = "user-1",
                ProfilePhotoData = new byte[] { 7, 8, 9 },
                ProfilePhotoContentType = null
            });
            await db.SaveChangesAsync();

            var controller = CreateController(db, "user-1");

            var result = await controller.ProfilePhoto("user-1");

            var file = Assert.IsType<FileContentResult>(result);
            Assert.Equal("image/jpeg", file.ContentType);
            Assert.Equal(new byte[] { 7, 8, 9 }, file.FileContents);
        }

        [Fact]
        public async Task Index_ReturnsAllProfiles()
        {
            using var db = CreateDbContext();

            db.UserProfiles.AddRange(
                new UserProfile { Id = 1, ApplicationUserId = "u1", FullName = "User 1" },
                new UserProfile { Id = 2, ApplicationUserId = "u2", FullName = "User 2" });
            await db.SaveChangesAsync();

            var controller = CreateController(db, "user-1");

            var result = await controller.Index();

            var viewResult = Assert.IsType<ViewResult>(result);
            var model = Assert.IsAssignableFrom<IEnumerable<UserProfile>>(viewResult.Model).ToList();

            Assert.Equal(2, model.Count);
        }

        [Fact]
        public async Task Details_WhenIdNull_ReturnsNotFound()
        {
            using var db = CreateDbContext();
            var controller = CreateController(db, "user-1");

            var result = await controller.Details(null);

            Assert.IsType<NotFoundResult>(result);
        }

        [Fact]
        public async Task Details_WhenProfileMissing_ReturnsNotFound()
        {
            using var db = CreateDbContext();
            var controller = CreateController(db, "user-1");

            var result = await controller.Details(123);

            Assert.IsType<NotFoundResult>(result);
        }

        [Fact]
        public async Task Details_WhenProfileExists_ReturnsView()
        {
            using var db = CreateDbContext();

            db.UserProfiles.Add(new UserProfile
            {
                Id = 1,
                ApplicationUserId = "u1",
                FullName = "User 1"
            });
            await db.SaveChangesAsync();

            var controller = CreateController(db, "user-1");

            var result = await controller.Details(1);

            var viewResult = Assert.IsType<ViewResult>(result);
            var model = Assert.IsType<UserProfile>(viewResult.Model);
            Assert.Equal(1, model.Id);
        }

        [Fact]
        public void Create_Get_ReturnsView()
        {
            using var db = CreateDbContext();
            var controller = CreateController(db, "user-1");

            var result = controller.Create();

            Assert.IsType<ViewResult>(result);
        }

        [Fact]
        public async Task Create_Post_WhenModelStateValid_SavesAndRedirects()
        {
            using var db = CreateDbContext();
            var controller = CreateController(db, "user-1");

            var profile = new UserProfile
            {
                Id = 1,
                ApplicationUserId = "u1",
                FullName = "User 1",
                Phone = "123",
                CarModel = "BMW"
            };

            var result = await controller.Create(profile);

            var redirect = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Index", redirect.ActionName);

            var saved = await db.UserProfiles.SingleAsync();
            Assert.Equal("u1", saved.ApplicationUserId);
            Assert.Equal("User 1", saved.FullName);
        }

        [Fact]
        public async Task Create_Post_WhenModelStateInvalid_ReturnsView()
        {
            using var db = CreateDbContext();
            var controller = CreateController(db, "user-1");
            controller.ModelState.AddModelError("FullName", "Required");

            var profile = new UserProfile
            {
                ApplicationUserId = "u1",
                FullName = "User 1"
            };

            var result = await controller.Create(profile);

            var viewResult = Assert.IsType<ViewResult>(result);
            Assert.Same(profile, viewResult.Model);
            Assert.Empty(db.UserProfiles);
        }

        [Fact]
        public async Task Edit_Get_WhenIdNull_ReturnsNotFound()
        {
            using var db = CreateDbContext();
            var controller = CreateController(db, "user-1");

            var result = await controller.Edit(null);

            Assert.IsType<NotFoundResult>(result);
        }

        [Fact]
        public async Task Edit_Get_WhenProfileMissing_ReturnsNotFound()
        {
            using var db = CreateDbContext();
            var controller = CreateController(db, "user-1");

            var result = await controller.Edit(999);

            Assert.IsType<NotFoundResult>(result);
        }

        [Fact]
        public async Task Edit_Get_WhenProfileExists_ReturnsView()
        {
            using var db = CreateDbContext();

            db.UserProfiles.Add(new UserProfile
            {
                Id = 1,
                ApplicationUserId = "u1",
                FullName = "User 1"
            });
            await db.SaveChangesAsync();

            var controller = CreateController(db, "user-1");

            var result = await controller.Edit(1);

            var viewResult = Assert.IsType<ViewResult>(result);
            var model = Assert.IsType<UserProfile>(viewResult.Model);
            Assert.Equal(1, model.Id);
        }

        [Fact]
        public async Task Edit_Post_WhenIdMismatch_ReturnsNotFound()
        {
            using var db = CreateDbContext();
            var controller = CreateController(db, "user-1");

            var profile = new UserProfile
            {
                Id = 5,
                ApplicationUserId = "u1",
                FullName = "User 1"
            };

            var result = await controller.Edit(7, profile);

            Assert.IsType<NotFoundResult>(result);
        }

        [Fact]
        public async Task Edit_Post_WhenModelStateInvalid_ReturnsView()
        {
            using var db = CreateDbContext();

            db.UserProfiles.Add(new UserProfile
            {
                Id = 1,
                ApplicationUserId = "u1",
                FullName = "Old"
            });
            await db.SaveChangesAsync();

            var controller = CreateController(db, "user-1");
            controller.ModelState.AddModelError("FullName", "Required");

            var profile = new UserProfile
            {
                Id = 1,
                ApplicationUserId = "u1",
                FullName = "New"
            };

            var result = await controller.Edit(1, profile);

            var viewResult = Assert.IsType<ViewResult>(result);
            Assert.Same(profile, viewResult.Model);
        }

        [Fact]
        public async Task Edit_Post_WhenModelStateValid_UpdatesAndRedirects()
        {
            using var db = CreateDbContext();

            db.UserProfiles.Add(new UserProfile
            {
                Id = 1,
                ApplicationUserId = "u1",
                FullName = "Old",
                Phone = "111",
                CarModel = "Old Car"
            });
            await db.SaveChangesAsync();

            db.ChangeTracker.Clear();

            var controller = CreateController(db, "user-1");

            var profile = new UserProfile
            {
                Id = 1,
                ApplicationUserId = "u1",
                FullName = "New Name",
                Phone = "222",
                CarModel = "New Car"
            };

            var result = await controller.Edit(1, profile);

            var redirect = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Index", redirect.ActionName);

            var saved = await db.UserProfiles.SingleAsync();
            Assert.Equal("New Name", saved.FullName);
            Assert.Equal("222", saved.Phone);
            Assert.Equal("New Car", saved.CarModel);
        }

        [Fact]
        public async Task Delete_Get_WhenIdNull_ReturnsNotFound()
        {
            using var db = CreateDbContext();
            var controller = CreateController(db, "user-1");

            var result = await controller.Delete(null);

            Assert.IsType<NotFoundResult>(result);
        }

        [Fact]
        public async Task Delete_Get_WhenProfileMissing_ReturnsNotFound()
        {
            using var db = CreateDbContext();
            var controller = CreateController(db, "user-1");

            var result = await controller.Delete(123);

            Assert.IsType<NotFoundResult>(result);
        }

        [Fact]
        public async Task Delete_Get_WhenProfileExists_ReturnsView()
        {
            using var db = CreateDbContext();

            db.UserProfiles.Add(new UserProfile
            {
                Id = 1,
                ApplicationUserId = "u1",
                FullName = "User 1"
            });
            await db.SaveChangesAsync();

            var controller = CreateController(db, "user-1");

            var result = await controller.Delete(1);

            var viewResult = Assert.IsType<ViewResult>(result);
            var model = Assert.IsType<UserProfile>(viewResult.Model);
            Assert.Equal(1, model.Id);
        }

        [Fact]
        public async Task DeleteConfirmed_WhenProfileExists_RemovesAndRedirects()
        {
            using var db = CreateDbContext();

            db.UserProfiles.Add(new UserProfile
            {
                Id = 1,
                ApplicationUserId = "u1",
                FullName = "User 1"
            });
            await db.SaveChangesAsync();

            var controller = CreateController(db, "user-1");

            var result = await controller.DeleteConfirmed(1);

            var redirect = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Index", redirect.ActionName);
            Assert.Empty(db.UserProfiles);
        }

        [Fact]
        public async Task DeleteConfirmed_WhenProfileMissing_StillRedirects()
        {
            using var db = CreateDbContext();
            var controller = CreateController(db, "user-1");

            var result = await controller.DeleteConfirmed(123);

            var redirect = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Index", redirect.ActionName);
        }

        private static UserProfilesController CreateController(ApplicationDbContext db, string userId)
        {
            var controller = new UserProfilesController(db);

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

        private static UserProfilesController CreateAnonymousController(ApplicationDbContext db)
        {
            var controller = new UserProfilesController(db);

            controller.ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity())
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

        private static ApplicationDbContext CreateDbContext()
        {
            var options = new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options;

            return new ApplicationDbContext(options);
        }

        private static IFormFile CreateFormFile(byte[] bytes, string fileName, string contentType)
        {
            var stream = new MemoryStream(bytes);

            return new FormFile(stream, 0, bytes.Length, "profilePhoto", fileName)
            {
                Headers = new HeaderDictionary(),
                ContentType = contentType
            };
        }
    }
}