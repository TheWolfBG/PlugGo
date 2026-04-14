using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PlugGo.Controllers.Api;
using PlugGo.Data;
using PlugGo.Models;
using Xunit;

namespace PlugGo.Tests.Controllers
{
    public class StationsControllerTests
    {
        [Fact]
        public async Task GetInBounds_WithBothSource_ReturnsStationsWithinBounds_FromAllSources_OrderedByName()
        {
            using var db = CreateDbContext();

            db.ChargingStations.AddRange(
                new ChargingStation
                {
                    Id = 1,
                    Name = "Zeta Station",
                    Lat = 42.7000,
                    Lng = 23.3000,
                    Address = "Address 1",
                    OpeningHours = "24/7",
                    ConnectorTypesCsv = "CCS,Type2",
                    Description = "Google station",
                    Source = StationSource.Google,
                    PhotoImageData = new byte[] { 1, 2, 3 },
                    PhotoContentType = "image/jpeg"
                },
                new ChargingStation
                {
                    Id = 2,
                    Name = "Alpha Station",
                    Lat = 42.7100,
                    Lng = 23.3100,
                    Address = "Address 2",
                    OpeningHours = "09:00-18:00",
                    ConnectorTypesCsv = "Type2",
                    Description = "App station",
                    Source = StationSource.App,
                    PhotoImageData = Array.Empty<byte>(),
                    PhotoContentType = "image/png"
                },
                new ChargingStation
                {
                    Id = 3,
                    Name = "Outside Station",
                    Lat = 43.9000,
                    Lng = 25.0000,
                    Address = "Outside",
                    OpeningHours = "24/7",
                    ConnectorTypesCsv = "CHAdeMO",
                    Description = "Outside bounds",
                    Source = StationSource.Google
                });

            await db.SaveChangesAsync();

            var controller = new StationsController(db);

            var result = await controller.GetInBounds(
                north: 42.8000,
                south: 42.6000,
                east: 23.4000,
                west: 23.2000,
                source: "both");

            var okResult = Assert.IsType<OkObjectResult>(result);
            var items = ToObjectList(okResult.Value);

            Assert.Equal(2, items.Count);

            Assert.Equal("Alpha Station", GetPropertyValue<string>(items[0], "name"));
            Assert.Equal("Zeta Station", GetPropertyValue<string>(items[1], "name"));

            Assert.Equal(2, GetPropertyValue<int>(items[0], "id"));
            Assert.Equal(1, GetPropertyValue<int>(items[1], "id"));

            Assert.Equal(42.7100, GetPropertyValue<double>(items[0], "lat"));
            Assert.Equal(23.3100, GetPropertyValue<double>(items[0], "lng"));
            Assert.Equal("Address 2", GetPropertyValue<string>(items[0], "addr"));
            Assert.Equal("09:00-18:00", GetPropertyValue<string>(items[0], "opening"));
            Assert.Equal("Type2", GetPropertyValue<string>(items[0], "connectors"));
            Assert.Equal("App station", GetPropertyValue<string>(items[0], "desc"));
            Assert.False(GetPropertyValue<bool>(items[0], "hasPhoto"));

            Assert.Equal("Address 1", GetPropertyValue<string>(items[1], "addr"));
            Assert.Equal("24/7", GetPropertyValue<string>(items[1], "opening"));
            Assert.Equal("CCS,Type2", GetPropertyValue<string>(items[1], "connectors"));
            Assert.Equal("Google station", GetPropertyValue<string>(items[1], "desc"));
            Assert.True(GetPropertyValue<bool>(items[1], "hasPhoto"));
        }

        [Fact]
        public async Task GetInBounds_WithGoogleSource_ReturnsOnlyGoogleStations()
        {
            using var db = CreateDbContext();

            db.ChargingStations.AddRange(
                new ChargingStation
                {
                    Id = 1,
                    Name = "Google One",
                    Lat = 42.7000,
                    Lng = 23.3000,
                    Source = StationSource.Google
                },
                new ChargingStation
                {
                    Id = 2,
                    Name = "App One",
                    Lat = 42.7100,
                    Lng = 23.3100,
                    Source = StationSource.App
                });

            await db.SaveChangesAsync();

            var controller = new StationsController(db);

            var result = await controller.GetInBounds(
                north: 42.8000,
                south: 42.6000,
                east: 23.4000,
                west: 23.2000,
                source: "google");

            var okResult = Assert.IsType<OkObjectResult>(result);
            var items = ToObjectList(okResult.Value);

            Assert.Single(items);
            Assert.Equal("Google One", GetPropertyValue<string>(items[0], "name"));
            Assert.Equal(1, GetPropertyValue<int>(items[0], "id"));
        }

        [Fact]
        public async Task GetInBounds_WithAppSource_ReturnsOnlyAppStations()
        {
            using var db = CreateDbContext();

            db.ChargingStations.AddRange(
                new ChargingStation
                {
                    Id = 1,
                    Name = "Google One",
                    Lat = 42.7000,
                    Lng = 23.3000,
                    Source = StationSource.Google
                },
                new ChargingStation
                {
                    Id = 2,
                    Name = "App One",
                    Lat = 42.7100,
                    Lng = 23.3100,
                    Source = StationSource.App
                });

            await db.SaveChangesAsync();

            var controller = new StationsController(db);

            var result = await controller.GetInBounds(
                north: 42.8000,
                south: 42.6000,
                east: 23.4000,
                west: 23.2000,
                source: "app");

            var okResult = Assert.IsType<OkObjectResult>(result);
            var items = ToObjectList(okResult.Value);

            Assert.Single(items);
            Assert.Equal("App One", GetPropertyValue<string>(items[0], "name"));
            Assert.Equal(2, GetPropertyValue<int>(items[0], "id"));
        }

        [Fact]
        public async Task GetInBounds_WithNullSource_DefaultsToBoth()
        {
            using var db = CreateDbContext();

            db.ChargingStations.AddRange(
                new ChargingStation
                {
                    Id = 1,
                    Name = "Google One",
                    Lat = 42.7000,
                    Lng = 23.3000,
                    Source = StationSource.Google
                },
                new ChargingStation
                {
                    Id = 2,
                    Name = "App One",
                    Lat = 42.7100,
                    Lng = 23.3100,
                    Source = StationSource.App
                });

            await db.SaveChangesAsync();

            var controller = new StationsController(db);

            var result = await controller.GetInBounds(
                north: 42.8000,
                south: 42.6000,
                east: 23.4000,
                west: 23.2000,
                source: null);

            var okResult = Assert.IsType<OkObjectResult>(result);
            var items = ToObjectList(okResult.Value);

            Assert.Equal(2, items.Count);
        }

        [Fact]
        public async Task GetInBounds_WithUnknownSource_DefaultsToBoth()
        {
            using var db = CreateDbContext();

            db.ChargingStations.AddRange(
                new ChargingStation
                {
                    Id = 1,
                    Name = "Google One",
                    Lat = 42.7000,
                    Lng = 23.3000,
                    Source = StationSource.Google
                },
                new ChargingStation
                {
                    Id = 2,
                    Name = "App One",
                    Lat = 42.7100,
                    Lng = 23.3100,
                    Source = StationSource.App
                });

            await db.SaveChangesAsync();

            var controller = new StationsController(db);

            var result = await controller.GetInBounds(
                north: 42.8000,
                south: 42.6000,
                east: 23.4000,
                west: 23.2000,
                source: "something-else");

            var okResult = Assert.IsType<OkObjectResult>(result);
            var items = ToObjectList(okResult.Value);

            Assert.Equal(2, items.Count);
        }

        [Fact]
        public async Task GetInBounds_WhenNoStationsMatch_ReturnsEmptyList()
        {
            using var db = CreateDbContext();

            db.ChargingStations.Add(new ChargingStation
            {
                Id = 1,
                Name = "Far Away",
                Lat = 50.0000,
                Lng = 30.0000,
                Source = StationSource.Google
            });

            await db.SaveChangesAsync();

            var controller = new StationsController(db);

            var result = await controller.GetInBounds(
                north: 42.8000,
                south: 42.6000,
                east: 23.4000,
                west: 23.2000,
                source: "both");

            var okResult = Assert.IsType<OkObjectResult>(result);
            var items = ToObjectList(okResult.Value);

            Assert.Empty(items);
        }

        [Fact]
        public async Task Photo_WhenStationDoesNotExist_ReturnsFallbackPng()
        {
            using var db = CreateDbContext();
            var controller = new StationsController(db);

            var result = await controller.Photo(999);

            var fileResult = Assert.IsType<FileContentResult>(result);
            Assert.Equal("image/png", fileResult.ContentType);
            Assert.NotNull(fileResult.FileContents);
            Assert.NotEmpty(fileResult.FileContents);
        }

        [Fact]
        public async Task Photo_WhenStationHasNullPhoto_ReturnsFallbackPng()
        {
            using var db = CreateDbContext();

            db.ChargingStations.Add(new ChargingStation
            {
                Id = 1,
                Name = "No Photo Station",
                Lat = 42.7000,
                Lng = 23.3000,
                Source = StationSource.App,
                PhotoImageData = null,
                PhotoContentType = "image/jpeg"
            });

            await db.SaveChangesAsync();

            var controller = new StationsController(db);

            var result = await controller.Photo(1);

            var fileResult = Assert.IsType<FileContentResult>(result);
            Assert.Equal("image/png", fileResult.ContentType);
            Assert.NotNull(fileResult.FileContents);
            Assert.NotEmpty(fileResult.FileContents);
        }

        [Fact]
        public async Task Photo_WhenStationHasEmptyPhoto_ReturnsFallbackPng()
        {
            using var db = CreateDbContext();

            db.ChargingStations.Add(new ChargingStation
            {
                Id = 1,
                Name = "Empty Photo Station",
                Lat = 42.7000,
                Lng = 23.3000,
                Source = StationSource.App,
                PhotoImageData = Array.Empty<byte>(),
                PhotoContentType = "image/jpeg"
            });

            await db.SaveChangesAsync();

            var controller = new StationsController(db);

            var result = await controller.Photo(1);

            var fileResult = Assert.IsType<FileContentResult>(result);
            Assert.Equal("image/png", fileResult.ContentType);
            Assert.NotNull(fileResult.FileContents);
            Assert.NotEmpty(fileResult.FileContents);
        }

        [Fact]
        public async Task Photo_WhenStationHasPhotoAndContentType_ReturnsStoredFile()
        {
            using var db = CreateDbContext();

            var photoBytes = new byte[] { 10, 20, 30, 40 };

            db.ChargingStations.Add(new ChargingStation
            {
                Id = 1,
                Name = "Photo Station",
                Lat = 42.7000,
                Lng = 23.3000,
                Source = StationSource.Google,
                PhotoImageData = photoBytes,
                PhotoContentType = "image/webp"
            });

            await db.SaveChangesAsync();

            var controller = new StationsController(db);

            var result = await controller.Photo(1);

            var fileResult = Assert.IsType<FileContentResult>(result);
            Assert.Equal("image/webp", fileResult.ContentType);
            Assert.Equal(photoBytes, fileResult.FileContents);
        }

        [Fact]
        public async Task Photo_WhenStationHasPhotoButMissingContentType_DefaultsToJpeg()
        {
            using var db = CreateDbContext();

            var photoBytes = new byte[] { 1, 2, 3, 4, 5 };

            db.ChargingStations.Add(new ChargingStation
            {
                Id = 1,
                Name = "Photo Station",
                Lat = 42.7000,
                Lng = 23.3000,
                Source = StationSource.Google,
                PhotoImageData = photoBytes,
                PhotoContentType = null
            });

            await db.SaveChangesAsync();

            var controller = new StationsController(db);

            var result = await controller.Photo(1);

            var fileResult = Assert.IsType<FileContentResult>(result);
            Assert.Equal("image/jpeg", fileResult.ContentType);
            Assert.Equal(photoBytes, fileResult.FileContents);
        }

        [Fact]
        public async Task Photo_WhenStationHasWhitespaceContentType_DefaultsToJpeg()
        {
            using var db = CreateDbContext();

            var photoBytes = new byte[] { 7, 8, 9 };

            db.ChargingStations.Add(new ChargingStation
            {
                Id = 1,
                Name = "Whitespace ContentType",
                Lat = 42.7000,
                Lng = 23.3000,
                Source = StationSource.App,
                PhotoImageData = photoBytes,
                PhotoContentType = "   "
            });

            await db.SaveChangesAsync();

            var controller = new StationsController(db);

            var result = await controller.Photo(1);

            var fileResult = Assert.IsType<FileContentResult>(result);
            Assert.Equal("image/jpeg", fileResult.ContentType);
            Assert.Equal(photoBytes, fileResult.FileContents);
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
            Assert.NotNull(value);

            return Assert.IsType<T>(value);
        }
    }
}