using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using PlugGo.Controllers;
using PlugGo.Models;
using PlugGo.Tests.Common;
using Xunit;

namespace PlugGo.Tests.Controllers
{
    public class MapControllerTests
    {
        private static ChargingStation CreateStation(
            int id,
            bool isApproved = true,
            StationSource source = StationSource.App,
            double lat = 42.6977,
            double lng = 23.3219,
            bool hasPhoto = false,
            string? openingHours = "{\"is247\":true}")
        {
            return new ChargingStation
            {
                Id = id,
                Name = $"Station {id}",
                Address = $"Address {id}",
                Lat = lat,
                Lng = lng,
                Description = $"Description {id}",
                OpeningHours = openingHours,
                ConnectorTypesCsv = "Type 2, CCS",
                PriceEurPerKwh = 0.55m,
                Source = source,
                IsApproved = isApproved,
                OwnerId = "user1",
                PhotoContentType = hasPhoto ? "image/jpeg" : null,
                PhotoImageData = hasPhoto ? Encoding.UTF8.GetBytes("fake-image") : null
            };
        }

        private static MapController CreateController(PlugGo.Data.ApplicationDbContext db)
        {
            var controller = new MapController(db);
            ControllerTestHelper.SetUser(controller, "user1");
            return controller;
        }

        [Fact]
        public async Task Index_ReturnsView_AndSetsApprovedAppStationsInViewBag()
        {
            using var db = TestDbFactory.CreateDbContext();

            db.ChargingStations.AddRange(
                CreateStation(1, isApproved: true, source: StationSource.App),
                CreateStation(2, isApproved: false, source: StationSource.App),
                CreateStation(3, isApproved: true, source: StationSource.Google)
            );

            await db.SaveChangesAsync();

            var controller = CreateController(db);

            var result = await controller.Index();

            var view = Assert.IsType<ViewResult>(result);
            Assert.NotNull(view);

            var list = Assert.IsAssignableFrom<System.Collections.IEnumerable>((object)controller.ViewBag.AppStationsApproved);
            Assert.Single(list.Cast<object>());
        }

        [Fact]
        public async Task GetAppStations_ReturnsOnlyApprovedAppStations()
        {
            using var db = TestDbFactory.CreateDbContext();

            db.ChargingStations.AddRange(
                CreateStation(1, isApproved: true, source: StationSource.App),
                CreateStation(2, isApproved: false, source: StationSource.App),
                CreateStation(3, isApproved: true, source: StationSource.Google),
                CreateStation(4, isApproved: true, source: StationSource.App, lat: 0, lng: 0)
            );

            await db.SaveChangesAsync();

            var controller = CreateController(db);

            var result = await controller.GetAppStations();

            var ok = Assert.IsType<OkObjectResult>(result);
            var list = Assert.IsAssignableFrom<System.Collections.IEnumerable>(ok.Value).Cast<object>().ToList();

            Assert.Single(list);
        }

        [Fact]
        public async Task ApiStations_WhenSourceIsGoogle_ReturnsEmptyArray()
        {
            using var db = TestDbFactory.CreateDbContext();
            var controller = CreateController(db);

            var result = await controller.ApiStations(50, 40, 30, 20, "google");

            var ok = Assert.IsType<OkObjectResult>(result);
            var enumerable = Assert.IsAssignableFrom<System.Collections.IEnumerable>(ok.Value);
            Assert.Empty(enumerable.Cast<object>());
        }

        [Fact]
        public async Task ApiStations_ReturnsOnlyStationsInsideBoundingBox()
        {
            using var db = TestDbFactory.CreateDbContext();

            db.ChargingStations.AddRange(
                CreateStation(1, lat: 42.70, lng: 23.32),
                CreateStation(2, lat: 43.90, lng: 26.10),
                CreateStation(3, isApproved: false, lat: 42.71, lng: 23.33),
                CreateStation(4, source: StationSource.Google, lat: 42.70, lng: 23.31)
            );

            await db.SaveChangesAsync();

            var controller = CreateController(db);

            var result = await controller.ApiStations(
                north: 43.00,
                south: 42.00,
                east: 24.00,
                west: 23.00,
                source: "both");

            var ok = Assert.IsType<OkObjectResult>(result);
            var list = Assert.IsAssignableFrom<System.Collections.IEnumerable>(ok.Value).Cast<object>().ToList();

            Assert.Single(list);
        }

        [Fact]
        public async Task StationRequestPhoto_WhenPhotoDoesNotExist_ReturnsNotFound()
        {
            using var db = TestDbFactory.CreateDbContext();
            var controller = CreateController(db);

            var result = await controller.StationRequestPhoto(999);

            Assert.IsType<NotFoundResult>(result);
        }

        [Fact]
        public async Task StationRequestPhoto_WhenPhotoExists_ReturnsFile()
        {
            using var db = TestDbFactory.CreateDbContext();

            var request = new StationRequest
            {
                Id = 1,
                UserId = "user1",
                Name = "Request",
                Address = "Address",
                Lat = 42.6977,
                Lng = 23.3219,
                Action = StationRequestAction.Create,
                Status = StationRequestStatus.Pending
            };

            request.Photos.Add(new StationRequestPhoto
            {
                Id = 5,
                FileName = "photo.jpg",
                ContentType = "image/jpeg",
                ImageData = Encoding.UTF8.GetBytes("fake-image")
            });

            db.StationRequests.Add(request);
            await db.SaveChangesAsync();

            var controller = CreateController(db);

            var result = await controller.StationRequestPhoto(5);

            var file = Assert.IsType<FileContentResult>(result);
            Assert.Equal("image/jpeg", file.ContentType);
            Assert.NotEmpty(file.FileContents);
        }

        [Fact]
        public async Task PhotoCs_WhenStationDoesNotExist_ReturnsNotFound()
        {
            using var db = TestDbFactory.CreateDbContext();
            var controller = CreateController(db);

            var result = await controller.PhotoCs(123);

            Assert.IsType<NotFoundResult>(result);
        }

        [Fact]
        public async Task PhotoCs_WhenStationHasNoPhoto_ReturnsNotFound()
        {
            using var db = TestDbFactory.CreateDbContext();

            db.ChargingStations.Add(CreateStation(1, hasPhoto: false));
            await db.SaveChangesAsync();

            var controller = CreateController(db);

            var result = await controller.PhotoCs(1);

            Assert.IsType<NotFoundResult>(result);
        }

        [Fact]
        public async Task PhotoCs_WhenStationHasPhoto_ReturnsFile()
        {
            using var db = TestDbFactory.CreateDbContext();

            db.ChargingStations.Add(CreateStation(1, hasPhoto: true));
            await db.SaveChangesAsync();

            var controller = CreateController(db);

            var result = await controller.PhotoCs(1);

            var file = Assert.IsType<FileContentResult>(result);
            Assert.Equal("image/jpeg", file.ContentType);
            Assert.NotEmpty(file.FileContents);
        }

        [Fact]
        public void NormalizeOpeningHours_WhenInputIsNull_ReturnsNull()
        {
            var method = typeof(MapController)
                .GetMethod("NormalizeOpeningHours", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);

            var result = method!.Invoke(null, new object?[] { null }) as string;

            Assert.Null(result);
        }

        [Fact]
        public void NormalizeOpeningHours_WhenInputIs247_Returns247Json()
        {
            var method = typeof(MapController)
                .GetMethod("NormalizeOpeningHours", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);

            var result = method!.Invoke(null, new object[] { "24/7" }) as string;

            Assert.Equal("{\"is247\":true}", result);
        }

        [Fact]
        public void NormalizeOpeningHours_WhenInputIsValidPlainText_ReturnsNormalizedJson()
        {
            var method = typeof(MapController)
                .GetMethod("NormalizeOpeningHours", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);

            var result = method!.Invoke(null, new object[] { "Mon-Fri 9-18; Sat 10-16" }) as string;

            Assert.NotNull(result);
            Assert.Contains("mon", result!);
            Assert.Contains("fri", result);
            Assert.Contains("sat", result);
        }

        [Fact]
        public void FormatOpeningHoursCompact_WhenInputIs247_Returns247()
        {
            var method = typeof(MapController)
                .GetMethod("FormatOpeningHoursCompact", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);

            var result = method!.Invoke(null, new object[] { "{\"is247\":true}" }) as string;

            Assert.Equal("24/7", result);
        }

        [Fact]
        public void FormatOpeningHoursCompact_WhenInputIsInvalid_ReturnsOriginalInput()
        {
            var method = typeof(MapController)
                .GetMethod("FormatOpeningHoursCompact", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);

            var input = "not-json";
            var result = method!.Invoke(null, new object[] { input }) as string;

            Assert.Equal(input, result);
        }
    }
}