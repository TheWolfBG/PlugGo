using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using PlugGo.Controllers;
using PlugGo.Data;
using PlugGo.Models;
using Xunit;

namespace PlugGo.Tests.Controllers
{
    public class ConnectorsControllerTests
    {
        [Fact]
        public async Task Index_ReturnsView_WithAllConnectorsIncludingStation()
        {
            using var db = CreateDbContext();

            var station1 = CreateStation(1, "Station A");
            var station2 = CreateStation(2, "Station B");

            db.ChargingStations.AddRange(station1, station2);
            db.Connectors.AddRange(
                CreateConnector(1, station1.Id, "CCS", 150m),
                CreateConnector(2, station2.Id, "Type2", 22m));

            await db.SaveChangesAsync();

            var controller = new ConnectorsController(db);

            var result = await controller.Index();

            var viewResult = Assert.IsType<ViewResult>(result);
            var model = Assert.IsAssignableFrom<IEnumerable<Connector>>(viewResult.Model);
            var list = model.ToList();

            Assert.Equal(2, list.Count);
            Assert.Contains(list, x => x.Id == 1);
            Assert.Contains(list, x => x.Id == 2);
            Assert.All(list, x => Assert.NotNull(x.Station));
        }

        [Fact]
        public async Task Details_WhenIdIsNull_ReturnsNotFound()
        {
            using var db = CreateDbContext();
            var controller = new ConnectorsController(db);

            var result = await controller.Details(null);

            Assert.IsType<NotFoundResult>(result);
        }

        [Fact]
        public async Task Details_WhenConnectorDoesNotExist_ReturnsNotFound()
        {
            using var db = CreateDbContext();
            var controller = new ConnectorsController(db);

            var result = await controller.Details(999);

            Assert.IsType<NotFoundResult>(result);
        }

        [Fact]
        public async Task Details_WhenConnectorExists_ReturnsView_WithConnector()
        {
            using var db = CreateDbContext();

            var station = CreateStation(1, "Station A");
            var connector = CreateConnector(5, station.Id, "CCS", 120m);

            db.ChargingStations.Add(station);
            db.Connectors.Add(connector);
            await db.SaveChangesAsync();

            var controller = new ConnectorsController(db);

            var result = await controller.Details(5);

            var viewResult = Assert.IsType<ViewResult>(result);
            var model = Assert.IsType<Connector>(viewResult.Model);

            Assert.Equal(5, model.Id);
            Assert.Equal(station.Id, model.StationId);
            Assert.NotNull(model.Station);
            Assert.Equal("Station A", model.Station.Name);
        }

        [Fact]
        public void Create_Get_ReturnsView_AndSetsStationSelectList()
        {
            using var db = CreateDbContext();

            db.ChargingStations.AddRange(
                CreateStation(1, "Station A"),
                CreateStation(2, "Station B"));
            db.SaveChanges();

            var controller = new ConnectorsController(db);

            var result = controller.Create();

            var viewResult = Assert.IsType<ViewResult>(result);
            Assert.Null(viewResult.Model);

            var selectList = Assert.IsType<SelectList>(controller.ViewData["StationId"]);
            var items = selectList.Items.Cast<ChargingStation>().ToList();

            Assert.Equal(2, items.Count);
            Assert.Contains(items, x => x.Id == 1 && x.Name == "Station A");
            Assert.Contains(items, x => x.Id == 2 && x.Name == "Station B");
        }

        [Fact]
        public async Task Create_Post_WhenModelStateIsValid_AddsConnector_AndRedirectsToIndex()
        {
            using var db = CreateDbContext();

            db.ChargingStations.Add(CreateStation(1, "Station A"));
            await db.SaveChangesAsync();

            var controller = new ConnectorsController(db);

            var connector = CreateConnector(10, 1, "CCS", 150m);

            var result = await controller.Create(connector);

            var redirectResult = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Index", redirectResult.ActionName);

            var saved = await db.Connectors.SingleAsync();
            Assert.Equal(10, saved.Id);
            Assert.Equal(1, saved.StationId);
            Assert.Equal(ParseConnectorType("CCS"), saved.Type);
            Assert.Equal(150m, saved.PowerKW);
        }

        [Fact]
        public async Task Create_Post_WhenModelStateIsInvalid_ReturnsView_WithModel_AndStationSelectList()
        {
            using var db = CreateDbContext();

            db.ChargingStations.AddRange(
                CreateStation(1, "Station A"),
                CreateStation(2, "Station B"));
            await db.SaveChangesAsync();

            var controller = new ConnectorsController(db);
            controller.ModelState.AddModelError("Type", "Required");

            var connector = CreateConnector(10, 2, "Type2", 22m);

            var result = await controller.Create(connector);

            var viewResult = Assert.IsType<ViewResult>(result);
            var model = Assert.IsType<Connector>(viewResult.Model);

            Assert.Same(connector, model);
            Assert.Empty(db.Connectors);

            var selectList = Assert.IsType<SelectList>(controller.ViewData["StationId"]);
            Assert.Equal(2, selectList.SelectedValue);
        }

        [Fact]
        public async Task Edit_Get_WhenIdIsNull_ReturnsNotFound()
        {
            using var db = CreateDbContext();
            var controller = new ConnectorsController(db);

            var result = await controller.Edit(null);

            Assert.IsType<NotFoundResult>(result);
        }

        [Fact]
        public async Task Edit_Get_WhenConnectorDoesNotExist_ReturnsNotFound()
        {
            using var db = CreateDbContext();
            var controller = new ConnectorsController(db);

            var result = await controller.Edit(999);

            Assert.IsType<NotFoundResult>(result);
        }

        [Fact]
        public async Task Edit_Get_WhenConnectorExists_ReturnsView_WithConnector_AndStationSelectList()
        {
            using var db = CreateDbContext();

            db.ChargingStations.AddRange(
                CreateStation(1, "Station A"),
                CreateStation(2, "Station B"));

            db.Connectors.Add(CreateConnector(7, 2, "Type2", 22m));
            await db.SaveChangesAsync();

            var controller = new ConnectorsController(db);

            var result = await controller.Edit(7);

            var viewResult = Assert.IsType<ViewResult>(result);
            var model = Assert.IsType<Connector>(viewResult.Model);

            Assert.Equal(7, model.Id);
            Assert.Equal(2, model.StationId);

            var selectList = Assert.IsType<SelectList>(controller.ViewData["StationId"]);
            Assert.Equal(2, selectList.SelectedValue);
        }

        [Fact]
        public async Task Edit_Post_WhenIdDoesNotMatchConnectorId_ReturnsNotFound()
        {
            using var db = CreateDbContext();
            var controller = new ConnectorsController(db);

            var connector = CreateConnector(5, 1, "CCS", 100m);

            var result = await controller.Edit(999, connector);

            Assert.IsType<NotFoundResult>(result);
        }

        [Fact]
        public async Task Edit_Post_WhenModelStateIsInvalid_ReturnsView_WithModel_AndStationSelectList()
        {
            using var db = CreateDbContext();

            db.ChargingStations.AddRange(
                CreateStation(1, "Station A"),
                CreateStation(2, "Station B"));
            db.Connectors.Add(CreateConnector(5, 1, "CCS", 100m));
            await db.SaveChangesAsync();

            var controller = new ConnectorsController(db);
            controller.ModelState.AddModelError("Type", "Required");

            var editedConnector = CreateConnector(5, 2, "Type2", 22m);

            var result = await controller.Edit(5, editedConnector);

            var viewResult = Assert.IsType<ViewResult>(result);
            var model = Assert.IsType<Connector>(viewResult.Model);

            Assert.Same(editedConnector, model);

            var selectList = Assert.IsType<SelectList>(controller.ViewData["StationId"]);
            Assert.Equal(2, selectList.SelectedValue);

            var stillInDb = await db.Connectors.SingleAsync();
            Assert.Equal(1, stillInDb.StationId);
            Assert.Equal(ParseConnectorType("CCS"), stillInDb.Type);
            Assert.Equal(100m, stillInDb.PowerKW);
        }

        [Fact]
        public async Task Edit_Post_WhenModelStateIsValid_UpdatesConnector_AndRedirectsToIndex()
        {
            using var db = CreateDbContext();

            db.ChargingStations.AddRange(
                CreateStation(1, "Station A"),
                CreateStation(2, "Station B"));

            db.Connectors.Add(CreateConnector(5, 1, "CCS", 100m));
            await db.SaveChangesAsync();

            db.ChangeTracker.Clear();

            var controller = new ConnectorsController(db);

            var editedConnector = CreateConnector(5, 2, "Type2", 22m);
            editedConnector.Current = ParseCurrentType("AC");
            editedConnector.Quantity = 3;
            editedConnector.PricePerKWh = 0.79m;

            var result = await controller.Edit(5, editedConnector);

            var redirectResult = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Index", redirectResult.ActionName);

            var saved = await db.Connectors.SingleAsync(x => x.Id == 5);
            Assert.Equal(2, saved.StationId);
            Assert.Equal(ParseConnectorType("Type2"), saved.Type);
            Assert.Equal(ParseCurrentType("AC"), saved.Current);
            Assert.Equal(22m, saved.PowerKW);
            Assert.Equal(3, saved.Quantity);
            Assert.Equal(0.79m, saved.PricePerKWh);
        }

        [Fact]
        public async Task Delete_Get_WhenIdIsNull_ReturnsNotFound()
        {
            using var db = CreateDbContext();
            var controller = new ConnectorsController(db);

            var result = await controller.Delete(null);

            Assert.IsType<NotFoundResult>(result);
        }

        [Fact]
        public async Task Delete_Get_WhenConnectorDoesNotExist_ReturnsNotFound()
        {
            using var db = CreateDbContext();
            var controller = new ConnectorsController(db);

            var result = await controller.Delete(999);

            Assert.IsType<NotFoundResult>(result);
        }

        [Fact]
        public async Task Delete_Get_WhenConnectorExists_ReturnsView_WithConnector()
        {
            using var db = CreateDbContext();

            var station = CreateStation(1, "Station A");
            db.ChargingStations.Add(station);
            db.Connectors.Add(CreateConnector(3, station.Id, "CCS", 50m));
            await db.SaveChangesAsync();

            var controller = new ConnectorsController(db);

            var result = await controller.Delete(3);

            var viewResult = Assert.IsType<ViewResult>(result);
            var model = Assert.IsType<Connector>(viewResult.Model);

            Assert.Equal(3, model.Id);
            Assert.NotNull(model.Station);
            Assert.Equal("Station A", model.Station.Name);
        }

        [Fact]
        public async Task DeleteConfirmed_WhenConnectorExists_RemovesConnector_AndRedirectsToIndex()
        {
            using var db = CreateDbContext();

            db.ChargingStations.Add(CreateStation(1, "Station A"));
            db.Connectors.Add(CreateConnector(4, 1, "Type2", 11m));
            await db.SaveChangesAsync();

            var controller = new ConnectorsController(db);

            var result = await controller.DeleteConfirmed(4);

            var redirectResult = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Index", redirectResult.ActionName);
            Assert.Empty(db.Connectors);
        }

        [Fact]
        public async Task DeleteConfirmed_WhenConnectorDoesNotExist_StillRedirectsToIndex()
        {
            using var db = CreateDbContext();
            var controller = new ConnectorsController(db);

            var result = await controller.DeleteConfirmed(404);

            var redirectResult = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Index", redirectResult.ActionName);
            Assert.Empty(db.Connectors);
        }

        private static ApplicationDbContext CreateDbContext()
        {
            var options = new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options;

            return new ApplicationDbContext(options);
        }

        private static ChargingStation CreateStation(int id, string name)
        {
            return new ChargingStation
            {
                Id = id,
                Name = name,
                Lat = 42.6977,
                Lng = 23.3219,
                Address = "Test Address",
                Source = StationSource.App
            };
        }

        private static Connector CreateConnector(int id, int stationId, string typeName, decimal powerKw)
        {
            return new Connector
            {
                Id = id,
                StationId = stationId,
                Type = ParseConnectorType(typeName),
                Current = ParseCurrentType("DC"),
                PowerKW = powerKw,
                Quantity = 2,
                PricePerKWh = 0.69m
            };
        }

        private static ConnectorType ParseConnectorType(string name)
        {
            return Enum.Parse<ConnectorType>(name);
        }

        private static CurrentType ParseCurrentType(string name)
        {
            return Enum.Parse<CurrentType>(name);
        }
    }
}