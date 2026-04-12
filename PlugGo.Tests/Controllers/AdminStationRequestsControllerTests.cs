using System;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using PlugGo.Data;
using PlugGo.Models;
using PlugGo.Tests.Common;
using Xunit;

namespace PlugGo.Tests.Controllers
{
    public class AdminStationRequestsControllerTests
    {
        private static AdminStationRequestsController CreateController(
            ApplicationDbContext db,
            string userId = "admin1",
            params string[] roles)
        {
            var userManager = UserManagerFactory.Create();
            var controller = new AdminStationRequestsController(db, userManager);
            ControllerTestHelper.SetUser(controller, userId, roles.Length > 0 ? roles : new[] { "Admin" });
            return controller;
        }

        private static StationRequest CreatePendingRequest(
            int id,
            StationRequestAction action = StationRequestAction.Create,
            int? chargingStationId = null,
            string userId = "user1")
        {
            return new StationRequest
            {
                Id = id,
                UserId = userId,
                ChargingStationId = chargingStationId,
                Name = $"Request {id}",
                Address = $"Address {id}",
                Lat = 42.6977,
                Lng = 23.3219,
                OpeningHours = "{\"is247\":true}",
                ConnectorTypesCsv = "Type 2, CCS",
                Description = $"Description {id}",
                PriceEurPerKwh = 0.55m,
                Action = action,
                Status = StationRequestStatus.Pending,
                CreatedAt = DateTime.UtcNow.AddMinutes(-id)
            };
        }

        private static ChargingStation CreateStation(int id, string ownerId = "user1")
        {
            return new ChargingStation
            {
                Id = id,
                Name = $"Station {id}",
                Address = $"Station address {id}",
                Lat = 42.6977,
                Lng = 23.3219,
                OpeningHours = "{\"is247\":true}",
                ConnectorTypesCsv = "Type 2, CCS",
                Description = $"Station description {id}",
                PriceEurPerKwh = 0.49m,
                Source = StationSource.App,
                OwnerId = ownerId,
                IsApproved = true,
                CreatedAt = DateTime.UtcNow.AddDays(-1)
            };
        }

        [Fact]
        public async Task Index_ReturnsOnlyPendingRequests()
        {
            using var db = TestDbFactory.CreateDbContext();

            db.StationRequests.AddRange(
                CreatePendingRequest(1),
                new StationRequest
                {
                    Id = 2,
                    UserId = "user2",
                    Name = "Approved request",
                    Address = "Addr",
                    Lat = 1,
                    Lng = 1,
                    Action = StationRequestAction.Create,
                    Status = StationRequestStatus.Approved
                },
                new StationRequest
                {
                    Id = 3,
                    UserId = "user3",
                    Name = "Rejected request",
                    Address = "Addr",
                    Lat = 1,
                    Lng = 1,
                    Action = StationRequestAction.Create,
                    Status = StationRequestStatus.Rejected
                });

            await db.SaveChangesAsync();

            var controller = CreateController(db);

            var result = await controller.Index();

            var view = Assert.IsType<ViewResult>(result);
            var model = Assert.IsAssignableFrom<System.Collections.Generic.List<StationRequest>>(view.Model);

            Assert.Single(model);
            Assert.Equal(StationRequestStatus.Pending, model[0].Status);
        }

        [Fact]
        public async Task Details_WhenRequestDoesNotExist_ReturnsNotFound()
        {
            using var db = TestDbFactory.CreateDbContext();
            var controller = CreateController(db);

            var result = await controller.Details(123);

            Assert.IsType<NotFoundResult>(result);
        }

        [Fact]
        public async Task Details_WhenUpdateRequestWithChargingStation_SetsCurrentStationInViewBag()
        {
            using var db = TestDbFactory.CreateDbContext();

            var station = CreateStation(1);
            db.ChargingStations.Add(station);

            var request = CreatePendingRequest(10, StationRequestAction.Update, station.Id);
            db.StationRequests.Add(request);

            await db.SaveChangesAsync();

            var controller = CreateController(db);

            var result = await controller.Details(10);

            var view = Assert.IsType<ViewResult>(result);
            var model = Assert.IsType<StationRequest>(view.Model);

            Assert.Equal(10, model.Id);
            Assert.NotNull(controller.ViewBag.CurrentStation);
            Assert.Equal(station.Id, ((ChargingStation)controller.ViewBag.CurrentStation).Id);
        }

        [Fact]
        public async Task Details_WhenCreateRequest_SetsCurrentStationToNull()
        {
            using var db = TestDbFactory.CreateDbContext();

            var request = CreatePendingRequest(11, StationRequestAction.Create, null);
            db.StationRequests.Add(request);

            await db.SaveChangesAsync();

            var controller = CreateController(db);

            var result = await controller.Details(11);

            var view = Assert.IsType<ViewResult>(result);
            var model = Assert.IsType<StationRequest>(view.Model);

            Assert.Equal(11, model.Id);
            Assert.Null(controller.ViewBag.CurrentStation);
        }

        [Fact]
        public async Task Photo_WhenPhotoDoesNotExist_ReturnsNotFound()
        {
            using var db = TestDbFactory.CreateDbContext();
            var controller = CreateController(db);

            var result = await controller.Photo(999);

            Assert.IsType<NotFoundResult>(result);
        }

        [Fact]
        public async Task Photo_WhenPhotoExists_ReturnsFile()
        {
            using var db = TestDbFactory.CreateDbContext();

            var request = CreatePendingRequest(1);
            request.Photos.Add(new StationRequestPhoto
            {
                Id = 5,
                FileName = "photo.jpg",
                ContentType = "image/jpeg",
                ImageData = Encoding.UTF8.GetBytes("fake-image"),
                UploadedAt = DateTime.UtcNow
            });

            db.StationRequests.Add(request);
            await db.SaveChangesAsync();

            var controller = CreateController(db);

            var result = await controller.Photo(5);

            var file = Assert.IsType<FileContentResult>(result);
            Assert.Equal("image/jpeg", file.ContentType);
            Assert.NotEmpty(file.FileContents);
        }

        [Fact]
        public async Task PendingCount_ReturnsJsonWithOnlyPendingCount()
        {
            using var db = TestDbFactory.CreateDbContext();

            db.StationRequests.AddRange(
                CreatePendingRequest(1),
                CreatePendingRequest(2),
                new StationRequest
                {
                    Id = 3,
                    UserId = "user3",
                    Name = "Approved request",
                    Address = "Addr",
                    Lat = 1,
                    Lng = 1,
                    Action = StationRequestAction.Create,
                    Status = StationRequestStatus.Approved
                });

            await db.SaveChangesAsync();

            var controller = CreateController(db);

            var result = await controller.PendingCount();

            var json = Assert.IsType<JsonResult>(result);
            Assert.NotNull(json.Value);

            var valueType = json.Value!.GetType();
            var countProp = valueType.GetProperty("count");
            Assert.NotNull(countProp);
            Assert.Equal(2, (int)countProp!.GetValue(json.Value)!);
        }

        [Fact]
        public async Task Approve_WhenRequestDoesNotExist_ReturnsNotFound()
        {
            using var db = TestDbFactory.CreateDbContext();
            var controller = CreateController(db);

            var result = await controller.Approve(404);

            Assert.IsType<NotFoundResult>(result);
        }

        [Fact]
        public async Task Approve_WhenRequestIsNotPending_ReturnsNotFound()
        {
            using var db = TestDbFactory.CreateDbContext();

            var request = CreatePendingRequest(1);
            request.Status = StationRequestStatus.Approved;
            db.StationRequests.Add(request);
            await db.SaveChangesAsync();

            var controller = CreateController(db);

            var result = await controller.Approve(1);

            Assert.IsType<NotFoundResult>(result);
        }

        [Fact]
        public async Task Approve_CreateAction_CreatesChargingStation_AndMarksRequestApproved()
        {
            using var db = TestDbFactory.CreateDbContext();

            var request = CreatePendingRequest(1, StationRequestAction.Create);
            request.Photos.Add(new StationRequestPhoto
            {
                FileName = "cover.jpg",
                ContentType = "image/jpeg",
                ImageData = Encoding.UTF8.GetBytes("cover"),
                UploadedAt = DateTime.UtcNow
            });

            db.StationRequests.Add(request);
            await db.SaveChangesAsync();

            var controller = CreateController(db, "admin1", "Admin");

            var result = await controller.Approve(1);

            var redirect = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Index", redirect.ActionName);

            var station = db.ChargingStations.Single();
            Assert.Equal(request.Name, station.Name);
            Assert.Equal(request.UserId, station.OwnerId);
            Assert.True(station.IsApproved);
            Assert.Equal(StationSource.App, station.Source);
            Assert.Equal("image/jpeg", station.PhotoContentType);
            Assert.NotNull(station.PhotoImageData);

            var savedRequest = await db.StationRequests.FindAsync(1);
            Assert.Equal(StationRequestStatus.Approved, savedRequest!.Status);
            Assert.NotNull(savedRequest.ReviewedAt);
        }

        [Fact]
        public async Task Approve_UpdateAction_WhenChargingStationIdMissing_ReturnsBadRequest()
        {
            using var db = TestDbFactory.CreateDbContext();

            var request = CreatePendingRequest(2, StationRequestAction.Update, null);
            db.StationRequests.Add(request);
            await db.SaveChangesAsync();

            var controller = CreateController(db);

            var result = await controller.Approve(2);

            Assert.IsType<BadRequestObjectResult>(result);
        }

        [Fact]
        public async Task Approve_UpdateAction_WhenStationMissing_ReturnsNotFound()
        {
            using var db = TestDbFactory.CreateDbContext();

            var request = CreatePendingRequest(3, StationRequestAction.Update, 777);
            db.StationRequests.Add(request);
            await db.SaveChangesAsync();

            var controller = CreateController(db);

            var result = await controller.Approve(3);

            Assert.IsType<NotFoundObjectResult>(result);
        }

        [Fact]
        public async Task Approve_UpdateAction_UpdatesExistingStation_AndApprovesRequest()
        {
            using var db = TestDbFactory.CreateDbContext();

            var station = CreateStation(1, "user1");
            db.ChargingStations.Add(station);

            var request = CreatePendingRequest(4, StationRequestAction.Update, station.Id);
            request.Name = "Updated Station";
            request.Description = "Updated description";
            request.PriceEurPerKwh = 0.88m;
            request.Photos.Add(new StationRequestPhoto
            {
                FileName = "new-cover.jpg",
                ContentType = "image/jpeg",
                ImageData = Encoding.UTF8.GetBytes("updated-image"),
                UploadedAt = DateTime.UtcNow
            });

            db.StationRequests.Add(request);
            await db.SaveChangesAsync();

            var controller = CreateController(db, "admin1", "Admin");

            var result = await controller.Approve(4);

            var redirect = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Index", redirect.ActionName);

            var updatedStation = await db.ChargingStations.FindAsync(station.Id);
            Assert.NotNull(updatedStation);
            Assert.Equal("Updated Station", updatedStation!.Name);
            Assert.Equal("Updated description", updatedStation.Description);
            Assert.Equal(0.88m, updatedStation.PriceEurPerKwh);
            Assert.True(updatedStation.IsApproved);
            Assert.Equal("image/jpeg", updatedStation.PhotoContentType);

            var savedRequest = await db.StationRequests.FindAsync(4);
            Assert.Equal(StationRequestStatus.Approved, savedRequest!.Status);
        }

        [Fact]
        public async Task Approve_DeleteAction_WhenChargingStationIdMissing_ReturnsBadRequest()
        {
            using var db = TestDbFactory.CreateDbContext();

            var request = CreatePendingRequest(5, StationRequestAction.Delete, null);
            db.StationRequests.Add(request);
            await db.SaveChangesAsync();

            var controller = CreateController(db);

            var result = await controller.Approve(5);

            Assert.IsType<BadRequestObjectResult>(result);
        }

        [Fact]
        public async Task Approve_DeleteAction_WhenStationMissing_ReturnsNotFound()
        {
            using var db = TestDbFactory.CreateDbContext();

            var request = CreatePendingRequest(6, StationRequestAction.Delete, 555);
            db.StationRequests.Add(request);
            await db.SaveChangesAsync();

            var controller = CreateController(db);

            var result = await controller.Approve(6);

            Assert.IsType<NotFoundObjectResult>(result);
        }

        [Fact]
        public async Task Approve_DeleteAction_SoftDeletesStation_AndApprovesRequest()
        {
            using var db = TestDbFactory.CreateDbContext();

            var station = CreateStation(2, "user1");
            station.IsApproved = true;
            db.ChargingStations.Add(station);

            var request = CreatePendingRequest(7, StationRequestAction.Delete, station.Id);
            db.StationRequests.Add(request);

            await db.SaveChangesAsync();

            var controller = CreateController(db, "admin1", "Admin");

            var result = await controller.Approve(7);

            var redirect = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Index", redirect.ActionName);

            var updatedStation = await db.ChargingStations.FindAsync(station.Id);
            Assert.NotNull(updatedStation);
            Assert.False(updatedStation!.IsApproved);

            var savedRequest = await db.StationRequests.FindAsync(7);
            Assert.Equal(StationRequestStatus.Approved, savedRequest!.Status);
        }

        [Fact]
        public async Task Reject_WhenRequestDoesNotExist_ReturnsNotFound()
        {
            using var db = TestDbFactory.CreateDbContext();
            var controller = CreateController(db);

            var result = await controller.Reject(404, "note");

            Assert.IsType<NotFoundResult>(result);
        }

        [Fact]
        public async Task Reject_WhenRequestIsNotPending_ReturnsNotFound()
        {
            using var db = TestDbFactory.CreateDbContext();

            var request = CreatePendingRequest(8);
            request.Status = StationRequestStatus.Approved;
            db.StationRequests.Add(request);
            await db.SaveChangesAsync();

            var controller = CreateController(db);

            var result = await controller.Reject(8, "note");

            Assert.IsType<NotFoundResult>(result);
        }

        [Fact]
        public async Task Reject_WhenPendingRequestExists_MarksItRejected_AndStoresNote()
        {
            using var db = TestDbFactory.CreateDbContext();

            var request = CreatePendingRequest(9);
            db.StationRequests.Add(request);
            await db.SaveChangesAsync();

            var controller = CreateController(db);

            var result = await controller.Reject(9, "Rejected for test");

            var redirect = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Index", redirect.ActionName);

            var savedRequest = await db.StationRequests.FindAsync(9);
            Assert.NotNull(savedRequest);
            Assert.Equal(StationRequestStatus.Rejected, savedRequest!.Status);
            Assert.Equal("Rejected for test", savedRequest.AdminNote);
            Assert.NotNull(savedRequest.ReviewedAt);
        }
    }
}