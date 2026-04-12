using System;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using PlugGo.Controllers;
using PlugGo.Models;
using PlugGo.Tests.Common;
using Xunit;

namespace PlugGo.Tests.Controllers
{
    public class ChargingStationsControllerTests
    {
        private static ChargingStation CreateStation(
            int id,
            string ownerId,
            bool isApproved = true,
            StationSource source = StationSource.App)
        {
            return new ChargingStation
            {
                Id = id,
                Name = $"Station {id}",
                Address = $"Address {id}",
                Description = $"Description {id}",
                OwnerId = ownerId,
                IsApproved = isApproved,
                Source = source,
                Lat = 42.6977,
                Lng = 23.3219,
                OpeningHours = "{\"is247\":true}",
                ConnectorTypesCsv = "Type 2, CCS",
                PriceEurPerKwh = 0.50m,
                CreatedAt = DateTime.UtcNow.AddMinutes(-id)
            };
        }

        private static ChargingStationsController CreateController(
            PlugGo.Data.ApplicationDbContext db,
            string userId = "user1",
            params string[] roles)
        {
            var userManager = UserManagerFactory.Create();
            var controller = new ChargingStationsController(db, userManager);
            ControllerTestHelper.SetUser(controller, userId, roles);
            return controller;
        }

        [Fact]
        public async Task Index_WhenUserIsNotAdmin_ReturnsOnlyOwnApprovedStations()
        {
            using var db = TestDbFactory.CreateDbContext();

            db.ChargingStations.AddRange(
                CreateStation(1, "user1", true),
                CreateStation(2, "user1", false),
                CreateStation(3, "user2", true));

            await db.SaveChangesAsync();

            var controller = CreateController(db, "user1");

            var result = await controller.Index();

            var view = Assert.IsType<ViewResult>(result);
            var model = Assert.IsAssignableFrom<System.Collections.Generic.List<ChargingStation>>(view.Model);

            Assert.Single(model);
            Assert.Equal("user1", model[0].OwnerId);
            Assert.True(model[0].IsApproved);
        }

        [Fact]
        public async Task Index_WhenUserIsAdmin_ReturnsAllApprovedStations()
        {
            using var db = TestDbFactory.CreateDbContext();

            db.ChargingStations.AddRange(
                CreateStation(1, "user1", true),
                CreateStation(2, "user2", true),
                CreateStation(3, "user3", false));

            await db.SaveChangesAsync();

            var controller = CreateController(db, "admin1", "Admin");

            var result = await controller.Index();

            var view = Assert.IsType<ViewResult>(result);
            var model = Assert.IsAssignableFrom<System.Collections.Generic.List<ChargingStation>>(view.Model);

            Assert.Equal(2, model.Count);
            Assert.All(model, s => Assert.True(s.IsApproved));
        }

        [Fact]
        public async Task Reservations_WhenIdIsNull_ReturnsNotFound()
        {
            using var db = TestDbFactory.CreateDbContext();
            var controller = CreateController(db, "user1");

            var result = await controller.Reservations(null);

            Assert.IsType<NotFoundResult>(result);
        }

        [Fact]
        public async Task Reservations_WhenStationDoesNotExist_ReturnsNotFound()
        {
            using var db = TestDbFactory.CreateDbContext();
            var controller = CreateController(db, "user1");

            var result = await controller.Reservations(123);

            Assert.IsType<NotFoundResult>(result);
        }

        [Fact]
        public async Task Reservations_WhenUserIsNotOwnerAndNotAdmin_ReturnsForbid()
        {
            using var db = TestDbFactory.CreateDbContext();

            db.ChargingStations.Add(CreateStation(1, "owner1"));
            await db.SaveChangesAsync();

            var controller = CreateController(db, "user2");

            var result = await controller.Reservations(1);

            Assert.IsType<ForbidResult>(result);
        }

        [Fact]
        public async Task Reservations_WhenOwner_ReturnsReservationsView()
        {
            using var db = TestDbFactory.CreateDbContext();

            var station = CreateStation(1, "owner1");
            db.ChargingStations.Add(station);

            db.Users.Add(new Microsoft.AspNetCore.Identity.IdentityUser
            {
                Id = "res-user-1",
                Email = "test@example.com",
                UserName = "test@example.com"
            });

            db.Reservations.Add(new Reservation
            {
                Id = 1,
                UserId = "res-user-1",
                StationId = station.Id,
                Station = station,
                StartTime = DateTime.Now.AddDays(1),
                EndTime = DateTime.Now.AddDays(1).AddHours(1),
                Status = ReservationStatus.Confirmed
            });

            await db.SaveChangesAsync();

            var controller = CreateController(db, "owner1");

            var result = await controller.Reservations(1);

            var view = Assert.IsType<ViewResult>(result);
            var model = Assert.IsAssignableFrom<System.Collections.Generic.List<Reservation>>(view.Model);

            Assert.Single(model);
            Assert.NotNull(controller.ViewBag.Station);
            Assert.NotNull(controller.ViewBag.UserEmails);
        }

        [Fact]
        public async Task Details_WhenIdIsNull_ReturnsNotFound()
        {
            using var db = TestDbFactory.CreateDbContext();
            var controller = CreateController(db, "user1");

            var result = await controller.Details(null);

            Assert.IsType<NotFoundResult>(result);
        }

        [Fact]
        public async Task Details_WhenStationDoesNotExist_ReturnsNotFound()
        {
            using var db = TestDbFactory.CreateDbContext();
            var controller = CreateController(db, "user1");

            var result = await controller.Details(999);

            Assert.IsType<NotFoundResult>(result);
        }

        [Fact]
        public async Task Details_WhenUserIsNotOwnerAndNotAdmin_ReturnsForbid()
        {
            using var db = TestDbFactory.CreateDbContext();

            db.ChargingStations.Add(CreateStation(1, "owner1"));
            await db.SaveChangesAsync();

            var controller = CreateController(db, "user2");

            var result = await controller.Details(1);

            Assert.IsType<ForbidResult>(result);
        }

        [Fact]
        public async Task Details_WhenOwner_ReturnsView()
        {
            using var db = TestDbFactory.CreateDbContext();

            db.ChargingStations.Add(CreateStation(1, "user1"));
            await db.SaveChangesAsync();

            var controller = CreateController(db, "user1");

            var result = await controller.Details(1);

            var view = Assert.IsType<ViewResult>(result);
            var model = Assert.IsType<ChargingStation>(view.Model);
            Assert.Equal(1, model.Id);
        }

        [Fact]
        public void Create_RedirectsToStationRequestsCreate()
        {
            using var db = TestDbFactory.CreateDbContext();
            var controller = CreateController(db, "user1");

            var result = controller.Create();

            var redirect = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Create", redirect.ActionName);
            Assert.Equal("StationRequests", redirect.ControllerName);
        }

        [Fact]
        public async Task EditGet_WhenIdIsNull_ReturnsNotFound()
        {
            using var db = TestDbFactory.CreateDbContext();
            var controller = CreateController(db, "user1");

            var result = await controller.Edit(null);

            Assert.IsType<NotFoundResult>(result);
        }

        [Fact]
        public async Task EditGet_WhenStationDoesNotExist_ReturnsNotFound()
        {
            using var db = TestDbFactory.CreateDbContext();
            var controller = CreateController(db, "user1");

            var result = await controller.Edit(123);

            Assert.IsType<NotFoundResult>(result);
        }

        [Fact]
        public async Task EditGet_WhenUserIsNotOwnerAndNotAdmin_ReturnsForbid()
        {
            using var db = TestDbFactory.CreateDbContext();

            db.ChargingStations.Add(CreateStation(1, "owner1"));
            await db.SaveChangesAsync();

            var controller = CreateController(db, "user2");

            var result = await controller.Edit(1);

            Assert.IsType<ForbidResult>(result);
        }

        [Fact]
        public async Task EditGet_WhenOwner_ReturnsViewAndSetsHasPending()
        {
            using var db = TestDbFactory.CreateDbContext();

            var station = CreateStation(1, "user1");
            db.ChargingStations.Add(station);

            db.StationRequests.Add(new StationRequest
            {
                ChargingStationId = 1,
                UserId = "user1",
                Status = StationRequestStatus.Pending,
                Action = StationRequestAction.Update,
                Name = station.Name,
                Address = station.Address,
                Lat = station.Lat,
                Lng = station.Lng
            });

            await db.SaveChangesAsync();

            var controller = CreateController(db, "user1");

            var result = await controller.Edit(1);

            var view = Assert.IsType<ViewResult>(result);
            var model = Assert.IsType<ChargingStation>(view.Model);
            Assert.Equal(1, model.Id);
            Assert.True((bool)controller.ViewBag.HasPending);
        }

        [Fact]
        public async Task EditPost_WhenIdMismatch_ReturnsNotFound()
        {
            using var db = TestDbFactory.CreateDbContext();
            var controller = CreateController(db, "user1");

            var form = new ChargingStation { Id = 2 };

            var result = await controller.Edit(1, form, null);

            Assert.IsType<NotFoundResult>(result);
        }

        [Fact]
        public async Task EditPost_WhenStationDoesNotExist_ReturnsNotFound()
        {
            using var db = TestDbFactory.CreateDbContext();
            var controller = CreateController(db, "user1");

            var form = new ChargingStation { Id = 1 };

            var result = await controller.Edit(1, form, null);

            Assert.IsType<NotFoundResult>(result);
        }

        [Fact]
        public async Task EditPost_WhenUserIsNotOwnerAndNotAdmin_ReturnsForbid()
        {
            using var db = TestDbFactory.CreateDbContext();

            db.ChargingStations.Add(CreateStation(1, "owner1"));
            await db.SaveChangesAsync();

            var controller = CreateController(db, "user2");

            var form = new ChargingStation
            {
                Id = 1,
                Name = "Updated"
            };

            var result = await controller.Edit(1, form, null);

            Assert.IsType<ForbidResult>(result);
        }

        [Fact]
        public async Task EditPost_WhenPendingRequestAlreadyExists_RedirectsBackToEdit()
        {
            using var db = TestDbFactory.CreateDbContext();

            var station = CreateStation(1, "user1");
            db.ChargingStations.Add(station);

            db.StationRequests.Add(new StationRequest
            {
                ChargingStationId = 1,
                UserId = "user1",
                Status = StationRequestStatus.Pending,
                Action = StationRequestAction.Update,
                Name = station.Name,
                Address = station.Address,
                Lat = station.Lat,
                Lng = station.Lng
            });

            await db.SaveChangesAsync();

            var controller = CreateController(db, "user1");

            var form = new ChargingStation
            {
                Id = 1,
                Name = "Updated name"
            };

            var result = await controller.Edit(1, form, null);

            var redirect = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Edit", redirect.ActionName);
        }

        [Fact]
        public async Task EditPost_WhenNoChanges_RedirectsBackToEdit()
        {
            using var db = TestDbFactory.CreateDbContext();

            var station = CreateStation(1, "user1");
            db.ChargingStations.Add(station);
            await db.SaveChangesAsync();

            var controller = CreateController(db, "user1");

            var form = new ChargingStation
            {
                Id = station.Id,
                Name = station.Name,
                Address = station.Address,
                Description = station.Description,
                OpeningHours = station.OpeningHours,
                ConnectorTypesCsv = station.ConnectorTypesCsv,
                Lat = station.Lat,
                Lng = station.Lng
            };

            var result = await controller.Edit(station.Id, form, null);

            var redirect = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Edit", redirect.ActionName);
        }

        [Fact]
        public async Task EditPost_WhenValidChanges_CreatesPendingUpdateRequest()
        {
            using var db = TestDbFactory.CreateDbContext();

            var station = CreateStation(1, "user1");
            db.ChargingStations.Add(station);
            await db.SaveChangesAsync();

            var controller = CreateController(db, "user1");

            var form = new ChargingStation
            {
                Id = station.Id,
                Name = "Updated Station",
                Address = station.Address,
                Description = "Updated description",
                OpeningHours = "{\"is247\":true}",
                ConnectorTypesCsv = station.ConnectorTypesCsv,
                Lat = station.Lat,
                Lng = station.Lng
            };

            var result = await controller.Edit(station.Id, form, null);

            var redirect = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Index", redirect.ActionName);

            var request = db.StationRequests.Single();
            Assert.Equal(StationRequestAction.Update, request.Action);
            Assert.Equal(StationRequestStatus.Pending, request.Status);
            Assert.Equal("Updated Station", request.Name);
            Assert.Equal("Updated description", request.Description);
        }

        [Fact]
        public async Task DeleteGet_WhenIdIsNull_ReturnsNotFound()
        {
            using var db = TestDbFactory.CreateDbContext();
            var controller = CreateController(db, "user1");

            var result = await controller.Delete(null);

            Assert.IsType<NotFoundResult>(result);
        }

        [Fact]
        public async Task DeleteGet_WhenStationDoesNotExist_ReturnsNotFound()
        {
            using var db = TestDbFactory.CreateDbContext();
            var controller = CreateController(db, "user1");

            var result = await controller.Delete(77);

            Assert.IsType<NotFoundResult>(result);
        }

        [Fact]
        public async Task DeleteGet_WhenUserIsNotOwnerAndNotAdmin_ReturnsForbid()
        {
            using var db = TestDbFactory.CreateDbContext();

            db.ChargingStations.Add(CreateStation(1, "owner1"));
            await db.SaveChangesAsync();

            var controller = CreateController(db, "user2");

            var result = await controller.Delete(1);

            Assert.IsType<ForbidResult>(result);
        }

        [Fact]
        public async Task DeleteGet_WhenOwner_ReturnsView()
        {
            using var db = TestDbFactory.CreateDbContext();

            db.ChargingStations.Add(CreateStation(1, "user1"));
            await db.SaveChangesAsync();

            var controller = CreateController(db, "user1");

            var result = await controller.Delete(1);

            var view = Assert.IsType<ViewResult>(result);
            var model = Assert.IsType<ChargingStation>(view.Model);
            Assert.Equal(1, model.Id);
        }

        [Fact]
        public async Task DeleteConfirmed_WhenStationDoesNotExist_ReturnsNotFound()
        {
            using var db = TestDbFactory.CreateDbContext();
            var controller = CreateController(db, "user1");

            var result = await controller.DeleteConfirmed(404);

            Assert.IsType<NotFoundResult>(result);
        }

        [Fact]
        public async Task DeleteConfirmed_WhenUserIsNotOwnerAndNotAdmin_ReturnsForbid()
        {
            using var db = TestDbFactory.CreateDbContext();

            db.ChargingStations.Add(CreateStation(1, "owner1"));
            await db.SaveChangesAsync();

            var controller = CreateController(db, "user2");

            var result = await controller.DeleteConfirmed(1);

            Assert.IsType<ForbidResult>(result);
        }

        [Fact]
        public async Task DeleteConfirmed_WhenPendingExists_RedirectsBackToDelete()
        {
            using var db = TestDbFactory.CreateDbContext();

            var station = CreateStation(1, "user1");
            db.ChargingStations.Add(station);

            db.StationRequests.Add(new StationRequest
            {
                ChargingStationId = 1,
                UserId = "user1",
                Status = StationRequestStatus.Pending,
                Action = StationRequestAction.Delete,
                Name = station.Name,
                Address = station.Address,
                Lat = station.Lat,
                Lng = station.Lng
            });

            await db.SaveChangesAsync();

            var controller = CreateController(db, "user1");

            var result = await controller.DeleteConfirmed(1);

            var redirect = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Delete", redirect.ActionName);
        }

        [Fact]
        public async Task DeleteConfirmed_WhenValid_CreatesDeleteRequest()
        {
            using var db = TestDbFactory.CreateDbContext();

            var station = CreateStation(1, "user1");
            db.ChargingStations.Add(station);
            await db.SaveChangesAsync();

            var controller = CreateController(db, "user1");

            var result = await controller.DeleteConfirmed(1);

            var redirect = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Index", redirect.ActionName);

            var request = db.StationRequests.Single();
            Assert.Equal(StationRequestAction.Delete, request.Action);
            Assert.Equal(StationRequestStatus.Pending, request.Status);
            Assert.Equal(station.Name, request.Name);
        }

        [Fact]
        public async Task Photo_WhenStationDoesNotExist_ReturnsNotFound()
        {
            using var db = TestDbFactory.CreateDbContext();
            var controller = CreateController(db, "user1");

            var result = await controller.Photo(123);

            Assert.IsType<NotFoundResult>(result);
        }

        [Fact]
        public async Task Photo_WhenApprovedLinkedPhotoExists_ReturnsFile()
        {
            using var db = TestDbFactory.CreateDbContext();

            var station = CreateStation(1, "user1");
            db.ChargingStations.Add(station);

            var request = new StationRequest
            {
                ChargingStationId = station.Id,
                UserId = "user1",
                Status = StationRequestStatus.Approved,
                Action = StationRequestAction.Update,
                Name = station.Name,
                Address = station.Address,
                Lat = station.Lat,
                Lng = station.Lng,
                CreatedAt = DateTime.UtcNow
            };

            request.Photos.Add(new StationRequestPhoto
            {
                FileName = "photo.jpg",
                ContentType = "image/jpeg",
                ImageData = Encoding.UTF8.GetBytes("fake-image"),
                UploadedAt = DateTime.UtcNow
            });

            db.StationRequests.Add(request);
            await db.SaveChangesAsync();

            var controller = CreateController(db, "user1");

            var result = await controller.Photo(station.Id);

            var file = Assert.IsType<FileContentResult>(result);
            Assert.Equal("image/jpeg", file.ContentType);
            Assert.NotEmpty(file.FileContents);
        }

        [Fact]
        public async Task Photo_WhenNoPhotosExist_ReturnsNotFound()
        {
            using var db = TestDbFactory.CreateDbContext();

            db.ChargingStations.Add(CreateStation(1, "user1"));
            await db.SaveChangesAsync();

            var controller = CreateController(db, "user1");

            var result = await controller.Photo(1);

            Assert.IsType<NotFoundResult>(result);
        }
    }
}