using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.EntityFrameworkCore;
using Moq;
using PlugGo.Data;
using PlugGo.Models;
using PlugGo.Web.Controllers;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Png;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;
using System;
using System.IO;
using System.Threading.Tasks;
using Xunit;

namespace PlugGo.Tests.Controllers
{
    public class AssetsControllerTests
    {
        [Fact]
        public async Task Logo_WhenAssetDoesNotExist_ReturnsFallbackPng()
        {
            using var db = CreateDbContext();
            var controller = CreateController(db);

            var result = await controller.Logo();

            var fileResult = Assert.IsType<FileContentResult>(result);
            Assert.Equal("image/png", fileResult.ContentType);
            Assert.NotNull(fileResult.FileContents);
            Assert.NotEmpty(fileResult.FileContents);
        }

        [Fact]
        public async Task Logo_WhenAssetDataIsEmpty_ReturnsFallbackPng()
        {
            using var db = CreateDbContext();

            db.AppAssets.Add(new AppAsset
            {
                Key = "logo",
                FileName = "logo.png",
                ContentType = "image/png",
                Data = Array.Empty<byte>()
            });

            await db.SaveChangesAsync();

            var controller = CreateController(db);

            var result = await controller.Logo();

            var fileResult = Assert.IsType<FileContentResult>(result);
            Assert.Equal("image/png", fileResult.ContentType);
            Assert.NotNull(fileResult.FileContents);
            Assert.NotEmpty(fileResult.FileContents);
        }

        [Fact]
        public async Task Logo_WhenAssetExists_ReturnsStoredFile()
        {
            using var db = CreateDbContext();

            var bytes = new byte[] { 1, 2, 3, 4, 5 };

            db.AppAssets.Add(new AppAsset
            {
                Key = "logo",
                FileName = "logo.webp",
                ContentType = "image/webp",
                Data = bytes
            });

            await db.SaveChangesAsync();

            var controller = CreateController(db);

            var result = await controller.Logo();

            var fileResult = Assert.IsType<FileContentResult>(result);
            Assert.Equal("image/webp", fileResult.ContentType);
            Assert.Equal(bytes, fileResult.FileContents);
        }

        [Fact]
        public async Task LogoConventional_ReturnsSameAsLogo()
        {
            using var db = CreateDbContext();

            var bytes = new byte[] { 11, 22, 33 };

            db.AppAssets.Add(new AppAsset
            {
                Key = "logo",
                FileName = "logo.png",
                ContentType = "image/png",
                Data = bytes
            });

            await db.SaveChangesAsync();

            var controller = CreateController(db);

            var result = await controller.LogoConventional();

            var fileResult = Assert.IsType<FileContentResult>(result);
            Assert.Equal("image/png", fileResult.ContentType);
            Assert.Equal(bytes, fileResult.FileContents);
        }

        [Fact]
        public async Task ManageLogo_Get_WhenLogoDoesNotExist_SetsHasLogoFalse_AndReturnsView()
        {
            using var db = CreateDbContext();
            var controller = CreateController(db);

            var result = await controller.ManageLogo();

            var viewResult = Assert.IsType<ViewResult>(result);
            Assert.False((bool)controller.ViewBag.HasLogo);
            Assert.Null(viewResult.ViewName);
        }

        [Fact]
        public async Task ManageLogo_Get_WhenLogoExists_SetsHasLogoTrue_AndReturnsView()
        {
            using var db = CreateDbContext();

            db.AppAssets.Add(new AppAsset
            {
                Key = "logo",
                FileName = "logo.png",
                ContentType = "image/png",
                Data = new byte[] { 1 }
            });

            await db.SaveChangesAsync();

            var controller = CreateController(db);

            var result = await controller.ManageLogo();

            var viewResult = Assert.IsType<ViewResult>(result);
            Assert.True((bool)controller.ViewBag.HasLogo);
            Assert.Null(viewResult.ViewName);
        }

        [Fact]
        public async Task ManageLogo_Post_WhenFileIsNull_SetsErrorAndRedirects()
        {
            using var db = CreateDbContext();
            var controller = CreateController(db);

            var result = await controller.ManageLogo((IFormFile)null!);

            var redirectResult = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("ManageLogo", redirectResult.ActionName);
            Assert.Equal("Моля, избери изображение.", controller.TempData["Error"]);
        }

        [Fact]
        public async Task ManageLogo_Post_WhenFileLengthIsZero_SetsErrorAndRedirects()
        {
            using var db = CreateDbContext();
            var controller = CreateController(db);

            var file = CreateFormFile(
                Array.Empty<byte>(),
                "empty.png",
                "image/png");

            var result = await controller.ManageLogo(file);

            var redirectResult = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("ManageLogo", redirectResult.ActionName);
            Assert.Equal("Моля, избери изображение.", controller.TempData["Error"]);
        }

        [Fact]
        public async Task ManageLogo_Post_WhenContentTypeIsInvalid_SetsErrorAndRedirects()
        {
            using var db = CreateDbContext();
            var controller = CreateController(db);

            var file = CreateFormFile(
                new byte[] { 1, 2, 3 },
                "bad.gif",
                "image/gif");

            var result = await controller.ManageLogo(file);

            var redirectResult = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("ManageLogo", redirectResult.ActionName);
            Assert.Equal("Невалиден формат. Разрешени: PNG, JPG, WEBP, SVG.", controller.TempData["Error"]);
        }

        [Fact]
        public async Task ManageLogo_Post_WhenFileIsTooLarge_SetsErrorAndRedirects()
        {
            using var db = CreateDbContext();
            var controller = CreateController(db);

            var bytes = new byte[8 * 1024 * 1024 + 1];
            var file = CreateFormFile(bytes, "big.png", "image/png");

            var result = await controller.ManageLogo(file);

            var redirectResult = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("ManageLogo", redirectResult.ActionName);
            Assert.Equal("Файлът е твърде голям (макс. 8MB).", controller.TempData["Error"]);
        }

        [Fact]
        public async Task ManageLogo_Post_WithSvg_WhenNoExistingLogo_CreatesAsset_StoresSvgAndRedirects()
        {
            using var db = CreateDbContext();
            var controller = CreateController(db);

            var svgBytes = System.Text.Encoding.UTF8.GetBytes(
                "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"100\" height=\"50\"><rect width=\"100\" height=\"50\" fill=\"red\"/></svg>");

            var file = CreateFormFile(svgBytes, "logo.svg", "image/svg+xml");

            var result = await controller.ManageLogo(file);

            var redirectResult = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("ManageLogo", redirectResult.ActionName);
            Assert.Equal("Логото е нормализирано и запазено.", controller.TempData["Message"]);

            var asset = await db.AppAssets.FirstOrDefaultAsync(x => x.Key == "logo");
            Assert.NotNull(asset);
            Assert.Equal("logo.svg", asset!.FileName);
            Assert.Equal("image/svg+xml", asset.ContentType);
            Assert.Equal(svgBytes, asset.Data);
            Assert.True(asset.UpdatedAt <= DateTime.UtcNow);
        }

        [Fact]
        public async Task ManageLogo_Post_WithSvg_WhenLogoExists_UpdatesExistingAsset()
        {
            using var db = CreateDbContext();

            db.AppAssets.Add(new AppAsset
            {
                Key = "logo",
                FileName = "old.png",
                ContentType = "image/png",
                Data = new byte[] { 1, 2, 3 },
                UpdatedAt = DateTime.UtcNow.AddDays(-1)
            });

            await db.SaveChangesAsync();

            var existingBefore = await db.AppAssets.FirstAsync(x => x.Key == "logo");
            var previousUpdatedAt = existingBefore.UpdatedAt;

            var controller = CreateController(db);

            var svgBytes = System.Text.Encoding.UTF8.GetBytes(
                "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"120\" height=\"40\"><circle cx=\"20\" cy=\"20\" r=\"20\" fill=\"blue\"/></svg>");

            var file = CreateFormFile(svgBytes, "new-logo.svg", "image/svg+xml");

            var result = await controller.ManageLogo(file);

            var redirectResult = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("ManageLogo", redirectResult.ActionName);

            var assetsCount = await db.AppAssets.CountAsync(x => x.Key == "logo");
            Assert.Equal(1, assetsCount);

            var asset = await db.AppAssets.FirstAsync(x => x.Key == "logo");
            Assert.Equal("new-logo.svg", asset.FileName);
            Assert.Equal("image/svg+xml", asset.ContentType);
            Assert.Equal(svgBytes, asset.Data);
            Assert.True(asset.UpdatedAt >= previousUpdatedAt);
        }

        [Fact]
        public async Task ManageLogo_Post_WithRasterImage_WhenNoExistingLogo_CreatesPngAsset_AndRedirects()
        {
            using var db = CreateDbContext();
            var controller = CreateController(db);

            byte[] imageBytes;
            using (var image = new Image<Rgba32>(40, 20))
            {
                image.Mutate(x => x.BackgroundColor(new Rgba32(255, 0, 0, 255)));

                using var ms = new MemoryStream();
                await image.SaveAsPngAsync(ms, new PngEncoder());
                imageBytes = ms.ToArray();
            }

            var file = CreateFormFile(imageBytes, "logo-input.png", "image/png");

            var result = await controller.ManageLogo(file);

            var redirectResult = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("ManageLogo", redirectResult.ActionName);
            Assert.Equal("Логото е нормализирано и запазено.", controller.TempData["Message"]);

            var asset = await db.AppAssets.FirstOrDefaultAsync(x => x.Key == "logo");
            Assert.NotNull(asset);
            Assert.Equal("logo-input.png", asset!.FileName);
            Assert.Equal("image/png", asset.ContentType);
            Assert.NotNull(asset.Data);
            Assert.NotEmpty(asset.Data);

            using var normalizedImage = Image.Load<Rgba32>(asset.Data);
            Assert.True(normalizedImage.Height <= 80);
            Assert.True(normalizedImage.Width <= 320);
        }

        [Fact]
        public async Task ManageLogo_Post_WithRasterImage_WhenLogoExists_UpdatesExistingAssetAsPng()
        {
            using var db = CreateDbContext();

            db.AppAssets.Add(new AppAsset
            {
                Key = "logo",
                FileName = "old-logo.svg",
                ContentType = "image/svg+xml",
                Data = new byte[] { 9, 9, 9 },
                UpdatedAt = DateTime.UtcNow.AddHours(-5)
            });

            await db.SaveChangesAsync();

            var controller = CreateController(db);

            byte[] rasterInput;
            using (var image = new Image<Rgba32>(100, 50))
            {
                image.Mutate(x => x.BackgroundColor(new Rgba32(0, 128, 255, 255)));

                using var ms = new MemoryStream();
                await image.SaveAsPngAsync(ms, new PngEncoder());
                rasterInput = ms.ToArray();
            }

            var file = CreateFormFile(rasterInput, "updated-logo.jpg", "image/jpeg");

            var result = await controller.ManageLogo(file);

            var redirectResult = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("ManageLogo", redirectResult.ActionName);

            var asset = await db.AppAssets.FirstAsync(x => x.Key == "logo");
            Assert.Equal("updated-logo.jpg", asset.FileName);
            Assert.Equal("image/png", asset.ContentType);
            Assert.NotNull(asset.Data);
            Assert.NotEmpty(asset.Data);

            using var normalizedImage = Image.Load<Rgba32>(asset.Data);
            Assert.True(normalizedImage.Height <= 80);
            Assert.True(normalizedImage.Width <= 320);
        }

        private static AssetsController CreateController(ApplicationDbContext db)
        {
            var controller = new AssetsController(db);

            controller.ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext()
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

        private static IFormFile CreateFormFile(byte[] content, string fileName, string contentType)
        {
            var stream = new MemoryStream(content);

            var file = new FormFile(stream, 0, content.Length, "file", fileName)
            {
                Headers = new HeaderDictionary(),
                ContentType = contentType
            };

            return file;
        }
    }
}