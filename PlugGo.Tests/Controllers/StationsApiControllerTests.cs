using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PlugGo.Data;
using PlugGo.Models;
using Xunit;

namespace PlugGo.Tests.Controllers
{
    public class StationsApiControllerTests
    {
        [Fact]
        public async Task Get_ReturnsOnlyStationsWithinBounds_WhenSourceIsBoth()
        {
            using var db = CreateDbContext();

            db.ChargingStations.AddRange(
                new ChargingStation
                {
                    Id = 1,
                    Name = "App In Bounds",
                    Address = "Address 1",
                    Lat = 42.6500,
                    Lng = 23.3000,
                    OpeningHours = "24/7",
                    ConnectorTypesCsv = "CCS,Type2",
                    Source = StationSource.App
                },
                new ChargingStation
                {
                    Id = 2,
                    Name = "Google In Bounds",
                    Address = "Address 2",
                    Lat = 42.6600,
                    Lng = 23.3100,
                    OpeningHours = "08:00-20:00",
                    ConnectorTypesCsv = "Type2",
                    Source = StationSource.Google
                },
                new ChargingStation
                {
                    Id = 3,
                    Name = "Out Of Bounds",
                    Address = "Address 3",
                    Lat = 43.1000,
                    Lng = 24.1000,
                    OpeningHours = "24/7",
                    ConnectorTypesCsv = "CCS",
                    Source = StationSource.App
                });

            await db.SaveChangesAsync();

            var controller = new StationsApiController(db);

            var result = await controller.Get(
                north: 42.7000,
                south: 42.6000,
                east: 23.4000,
                west: 23.2000,
                source: "both");

            var okResult = Assert.IsType<OkObjectResult>(result);
            var items = ToObjectList(okResult.Value);

            Assert.Equal(2, items.Count);

            Assert.Contains(items, x => GetPropertyValue<int>(x, "id") == 1);
            Assert.Contains(items, x => GetPropertyValue<int>(x, "id") == 2);
            Assert.DoesNotContain(items, x => GetPropertyValue<int>(x, "id") == 3);
        }

        [Fact]
        public async Task Get_WhenSourceIsApp_ReturnsOnlyAppStationsInBounds()
        {
            using var db = CreateDbContext();

            db.ChargingStations.AddRange(
                new ChargingStation
                {
                    Id = 1,
                    Name = "App In Bounds",
                    Address = "Address 1",
                    Lat = 42.6500,
                    Lng = 23.3000,
                    OpeningHours = "24/7",
                    ConnectorTypesCsv = "CCS",
                    Source = StationSource.App
                },
                new ChargingStation
                {
                    Id = 2,
                    Name = "Google In Bounds",
                    Address = "Address 2",
                    Lat = 42.6600,
                    Lng = 23.3100,
                    OpeningHours = "24/7",
                    ConnectorTypesCsv = "Type2",
                    Source = StationSource.Google
                },
                new ChargingStation
                {
                    Id = 3,
                    Name = "App Out Of Bounds",
                    Address = "Address 3",
                    Lat = 43.2000,
                    Lng = 23.3000,
                    OpeningHours = "24/7",
                    ConnectorTypesCsv = "CCS,CHAdeMO",
                    Source = StationSource.App
                });

            await db.SaveChangesAsync();

            var controller = new StationsApiController(db);

            var result = await controller.Get(
                north: 42.7000,
                south: 42.6000,
                east: 23.4000,
                west: 23.2000,
                source: "app");

            var okResult = Assert.IsType<OkObjectResult>(result);
            var items = ToObjectList(okResult.Value);

            Assert.Single(items);

            var item = items[0];
            Assert.Equal(1, GetPropertyValue<int>(item, "id"));
            Assert.Equal("App In Bounds", GetPropertyValue<string>(item, "name"));
            Assert.Equal(StationSource.App, GetPropertyValue<StationSource>(item, "source"));
        }

        [Fact]
        public async Task Get_WhenSourceIsGoogle_ReturnsOnlyGoogleStationsInBounds()
        {
            using var db = CreateDbContext();

            db.ChargingStations.AddRange(
                new ChargingStation
                {
                    Id = 1,
                    Name = "App In Bounds",
                    Address = "Address 1",
                    Lat = 42.6500,
                    Lng = 23.3000,
                    OpeningHours = "24/7",
                    ConnectorTypesCsv = "CCS",
                    Source = StationSource.App
                },
                new ChargingStation
                {
                    Id = 2,
                    Name = "Google In Bounds",
                    Address = "Address 2",
                    Lat = 42.6600,
                    Lng = 23.3100,
                    OpeningHours = "24/7",
                    ConnectorTypesCsv = "Type2",
                    Source = StationSource.Google
                });

            await db.SaveChangesAsync();

            var controller = new StationsApiController(db);

            var result = await controller.Get(
                north: 42.7000,
                south: 42.6000,
                east: 23.4000,
                west: 23.2000,
                source: "google");

            var okResult = Assert.IsType<OkObjectResult>(result);
            var items = ToObjectList(okResult.Value);

            Assert.Single(items);

            var item = items[0];
            Assert.Equal(2, GetPropertyValue<int>(item, "id"));
            Assert.Equal("Google In Bounds", GetPropertyValue<string>(item, "name"));
            Assert.Equal(StationSource.Google, GetPropertyValue<StationSource>(item, "source"));
        }

        [Fact]
        public async Task Get_WhenSourceIsNull_TreatsItAsBoth()
        {
            using var db = CreateDbContext();

            db.ChargingStations.AddRange(
                new ChargingStation
                {
                    Id = 1,
                    Name = "App In Bounds",
                    Address = "Address 1",
                    Lat = 42.6500,
                    Lng = 23.3000,
                    OpeningHours = "24/7",
                    ConnectorTypesCsv = "CCS",
                    Source = StationSource.App
                },
                new ChargingStation
                {
                    Id = 2,
                    Name = "Google In Bounds",
                    Address = "Address 2",
                    Lat = 42.6600,
                    Lng = 23.3100,
                    OpeningHours = "24/7",
                    ConnectorTypesCsv = "Type2",
                    Source = StationSource.Google
                });

            await db.SaveChangesAsync();

            var controller = new StationsApiController(db);

            var result = await controller.Get(
                north: 42.7000,
                south: 42.6000,
                east: 23.4000,
                west: 23.2000,
                source: null!);

            var okResult = Assert.IsType<OkObjectResult>(result);
            var items = ToObjectList(okResult.Value);

            Assert.Equal(2, items.Count);
        }

        [Fact]
        public async Task Get_WhenSourceIsUnknown_TreatsItAsBoth()
        {
            using var db = CreateDbContext();

            db.ChargingStations.AddRange(
                new ChargingStation
                {
                    Id = 1,
                    Name = "App In Bounds",
                    Address = "Address 1",
                    Lat = 42.6500,
                    Lng = 23.3000,
                    OpeningHours = "24/7",
                    ConnectorTypesCsv = "CCS",
                    Source = StationSource.App
                },
                new ChargingStation
                {
                    Id = 2,
                    Name = "Google In Bounds",
                    Address = "Address 2",
                    Lat = 42.6600,
                    Lng = 23.3100,
                    OpeningHours = "24/7",
                    ConnectorTypesCsv = "Type2",
                    Source = StationSource.Google
                });

            await db.SaveChangesAsync();

            var controller = new StationsApiController(db);

            var result = await controller.Get(
                north: 42.7000,
                south: 42.6000,
                east: 23.4000,
                west: 23.2000,
                source: "weird-source");

            var okResult = Assert.IsType<OkObjectResult>(result);
            var items = ToObjectList(okResult.Value);

            Assert.Equal(2, items.Count);
        }

        [Fact]
        public async Task Get_IncludesBoundaryValues()
        {
            using var db = CreateDbContext();

            db.ChargingStations.AddRange(
                new ChargingStation
                {
                    Id = 1,
                    Name = "North West Corner",
                    Address = "NW",
                    Lat = 42.7000,
                    Lng = 23.2000,
                    OpeningHours = "24/7",
                    ConnectorTypesCsv = "CCS",
                    Source = StationSource.App
                },
                new ChargingStation
                {
                    Id = 2,
                    Name = "South East Corner",
                    Address = "SE",
                    Lat = 42.6000,
                    Lng = 23.4000,
                    OpeningHours = "24/7",
                    ConnectorTypesCsv = "Type2",
                    Source = StationSource.Google
                });

            await db.SaveChangesAsync();

            var controller = new StationsApiController(db);

            var result = await controller.Get(
                north: 42.7000,
                south: 42.6000,
                east: 23.4000,
                west: 23.2000,
                source: "both");

            var okResult = Assert.IsType<OkObjectResult>(result);
            var items = ToObjectList(okResult.Value);

            Assert.Equal(2, items.Count);
            Assert.Contains(items, x => GetPropertyValue<int>(x, "id") == 1);
            Assert.Contains(items, x => GetPropertyValue<int>(x, "id") == 2);
        }

        [Fact]
        public async Task Get_ReturnsProjectedFields()
        {
            using var db = CreateDbContext();

            db.ChargingStations.Add(new ChargingStation
            {
                Id = 10,
                Name = "Projected Station",
                Address = "Projected Address",
                Lat = 42.654321,
                Lng = 23.345678,
                OpeningHours = "{\"mon\":\"24/7\"}",
                ConnectorTypesCsv = "CCS,Type2",
                Source = StationSource.App
            });

            await db.SaveChangesAsync();

            var controller = new StationsApiController(db);

            var result = await controller.Get(
                north: 42.7000,
                south: 42.6000,
                east: 23.4000,
                west: 23.2000,
                source: "app");

            var okResult = Assert.IsType<OkObjectResult>(result);
            var items = ToObjectList(okResult.Value);

            Assert.Single(items);

            var item = items[0];
            Assert.Equal(10, GetPropertyValue<int>(item, "id"));
            Assert.Equal("Projected Station", GetPropertyValue<string>(item, "name"));
            Assert.Equal("Projected Address", GetPropertyValue<string>(item, "addr"));
            Assert.Equal(42.654321, GetPropertyValue<double>(item, "lat"));
            Assert.Equal(23.345678, GetPropertyValue<double>(item, "lng"));
            Assert.Equal("{\"mon\":\"24/7\"}", GetPropertyValue<string>(item, "opening"));
            Assert.Equal("CCS,Type2", GetPropertyValue<string>(item, "connectors"));
            Assert.Equal(StationSource.App, GetPropertyValue<StationSource>(item, "source"));
        }

        [Fact]
        public async Task Get_WhenNoStationsMatch_ReturnsEmptyList()
        {
            using var db = CreateDbContext();

            db.ChargingStations.Add(new ChargingStation
            {
                Id = 1,
                Name = "Far Away Station",
                Address = "Far Away",
                Lat = 50.0000,
                Lng = 30.0000,
                OpeningHours = "24/7",
                ConnectorTypesCsv = "CCS",
                Source = StationSource.App
            });

            await db.SaveChangesAsync();

            var controller = new StationsApiController(db);

            var result = await controller.Get(
                north: 42.7000,
                south: 42.6000,
                east: 23.4000,
                west: 23.2000,
                source: "both");

            var okResult = Assert.IsType<OkObjectResult>(result);
            var items = ToObjectList(okResult.Value);

            Assert.Empty(items);
        }

        private static ApplicationDbContext CreateDbContext()
        {
            var options = new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseInMemoryDatabase(System.Guid.NewGuid().ToString())
                .Options;

            return new ApplicationDbContext(options);
        }

        private static List<object> ToObjectList(object? value)
        {
            Assert.NotNull(value);

            var enumerable = Assert.IsAssignableFrom<System.Collections.IEnumerable>(value);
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
            return Assert.IsType<T>(value);
        }
    }
}