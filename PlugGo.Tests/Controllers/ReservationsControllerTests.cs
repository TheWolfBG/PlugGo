using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using PlugGo.Controllers;
using PlugGo.Models;
using PlugGo.Tests.Common;
using PlugGo.ViewModels;
using Xunit;

namespace PlugGo.Tests.Controllers
{
    public class ReservationsControllerTests
    {
        private static ChargingStation CreateApprovedAppStation(int id = 1, string openingHours = "{\"is247\":true}")
        {
            return new ChargingStation
            {
                Id = id,
                Name = "Station 1",
                Address = "Test address",
                Description = "Test description",
                OpeningHours = openingHours,
                ConnectorTypesCsv = "Type 2, CCS",
                PriceEurPerKwh = 0.49m,
                IsApproved = true,
                Source = StationSource.App,
                OwnerId = "owner1"
            };
        }

        private static ReservationsController CreateController(
            PlugGo.Data.ApplicationDbContext db,
            string userId = "user1",
            params string[] roles)
        {
            var userManager = UserManagerFactory.Create();
            var controller = new ReservationsController(db, userManager);
            ControllerTestHelper.SetUser(controller, userId, roles);
            return controller;
        }

        [Fact]
        public async Task Index_MarksExpiredReservationsAsCompleted_AndReturnsCurrentUsersReservations()
        {
            using var db = TestDbFactory.CreateDbContext();

            var station = CreateApprovedAppStation();
            db.ChargingStations.Add(station);

            db.Reservations.AddRange(
                new Reservation
                {
                    Id = 1,
                    UserId = "user1",
                    StationId = station.Id,
                    Station = station,
                    StartTime = DateTime.Now.AddHours(-3),
                    EndTime = DateTime.Now.AddHours(-1),
                    Status = ReservationStatus.Confirmed
                },
                new Reservation
                {
                    Id = 2,
                    UserId = "user1",
                    StationId = station.Id,
                    Station = station,
                    StartTime = DateTime.Now.AddHours(2),
                    EndTime = DateTime.Now.AddHours(3),
                    Status = ReservationStatus.Confirmed
                },
                new Reservation
                {
                    Id = 3,
                    UserId = "another-user",
                    StationId = station.Id,
                    Station = station,
                    StartTime = DateTime.Now.AddHours(1),
                    EndTime = DateTime.Now.AddHours(2),
                    Status = ReservationStatus.Confirmed
                });

            await db.SaveChangesAsync();

            var controller = CreateController(db, "user1");

            var result = await controller.Index();

            var view = Assert.IsType<ViewResult>(result);
            var model = Assert.IsAssignableFrom<List<Reservation>>(view.Model);

            Assert.Equal(2, model.Count);
            Assert.All(model, r => Assert.Equal("user1", r.UserId));

            var expired = await db.Reservations.FindAsync(1);
            Assert.Equal(ReservationStatus.Completed, expired!.Status);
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
        public async Task Details_WhenReservationBelongsToAnotherUser_ReturnsForbid()
        {
            using var db = TestDbFactory.CreateDbContext();

            var station = CreateApprovedAppStation();
            db.ChargingStations.Add(station);

            db.Reservations.Add(new Reservation
            {
                Id = 1,
                UserId = "owner-user",
                StationId = station.Id,
                Station = station,
                StartTime = DateTime.Now.AddDays(1),
                EndTime = DateTime.Now.AddDays(1).AddHours(1),
                Status = ReservationStatus.Confirmed
            });

            await db.SaveChangesAsync();

            var controller = CreateController(db, "different-user");

            var result = await controller.Details(1);

            Assert.IsType<ForbidResult>(result);
        }

        [Fact]
        public async Task CreateGet_WhenStationIdIsNull_RedirectsToMapIndex()
        {
            using var db = TestDbFactory.CreateDbContext();
            var controller = CreateController(db, "user1");

            var result = await controller.Create(null, null);

            var redirect = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Index", redirect.ActionName);
            Assert.Equal("Map", redirect.ControllerName);
        }

        [Fact]
        public async Task CreateGet_WhenStationDoesNotExist_ReturnsNotFound()
        {
            using var db = TestDbFactory.CreateDbContext();
            var controller = CreateController(db, "user1");

            var result = await controller.Create(123, DateTime.Today.AddDays(1));

            Assert.IsType<NotFoundResult>(result);
        }

        [Fact]
        public async Task CreateGet_WhenStationIsValid_ReturnsViewModel()
        {
            using var db = TestDbFactory.CreateDbContext();

            var station = CreateApprovedAppStation(5);
            db.ChargingStations.Add(station);
            await db.SaveChangesAsync();

            var controller = CreateController(db, "user1");

            var result = await controller.Create(5, DateTime.Today.AddDays(2));

            var view = Assert.IsType<ViewResult>(result);
            var model = Assert.IsType<ReservationCreateViewModel>(view.Model);

            Assert.Equal(5, model.StationId);
            Assert.Equal("Station 1", model.StationName);
            Assert.True(model.IsOpenOnSelectedDate);
            Assert.NotNull(model.AvailableSlots);
        }

        [Fact]
        public async Task CreatePost_WhenStationDoesNotExist_ReturnsNotFound()
        {
            using var db = TestDbFactory.CreateDbContext();
            var controller = CreateController(db, "user1");

            var model = new ReservationCreateViewModel
            {
                StationId = 555,
                SelectedDate = DateTime.Today.AddDays(1),
                StartHour = "10:00",
                EndHour = "11:00"
            };

            var result = await controller.Create(model);

            Assert.IsType<NotFoundResult>(result);
        }

        [Fact]
        public async Task CreatePost_WhenTimeRangeConflicts_ReturnsViewWithModelErrors()
        {
            using var db = TestDbFactory.CreateDbContext();

            var station = CreateApprovedAppStation(1);
            db.ChargingStations.Add(station);

            var date = DateTime.Today.AddDays(2);

            db.Reservations.Add(new Reservation
            {
                UserId = "other-user",
                StationId = station.Id,
                Station = station,
                StartTime = date.AddHours(10),
                EndTime = date.AddHours(11),
                Status = ReservationStatus.Confirmed
            });

            await db.SaveChangesAsync();

            var controller = CreateController(db, "user1");

            var model = new ReservationCreateViewModel
            {
                StationId = station.Id,
                SelectedDate = date,
                StartHour = "10:30",
                EndHour = "11:30"
            };

            var result = await controller.Create(model);

            var view = Assert.IsType<ViewResult>(result);
            var retryModel = Assert.IsType<ReservationCreateViewModel>(view.Model);

            Assert.False(controller.ModelState.IsValid);
            Assert.Equal(station.Id, retryModel.StationId);
            Assert.Contains(controller.ModelState, kvp =>
                kvp.Value!.Errors.Any(e => e.ErrorMessage.Contains("вече е зает")));
        }

        [Fact]
        public async Task CreatePost_WhenInputIsValid_CreatesReservationAndRedirects()
        {
            using var db = TestDbFactory.CreateDbContext();

            var station = CreateApprovedAppStation(1);
            db.ChargingStations.Add(station);
            await db.SaveChangesAsync();

            var controller = CreateController(db, "user1");

            var date = DateTime.Today.AddDays(2);

            var model = new ReservationCreateViewModel
            {
                StationId = station.Id,
                SelectedDate = date,
                StartHour = "10:00",
                EndHour = "11:00"
            };

            var result = await controller.Create(model);

            var redirect = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Index", redirect.ActionName);

            var reservation = db.Reservations.Single();
            Assert.Equal("user1", reservation.UserId);
            Assert.Equal(station.Id, reservation.StationId);
            Assert.Equal(ReservationStatus.Confirmed, reservation.Status);
            Assert.Equal(date.AddHours(10), reservation.StartTime);
            Assert.Equal(date.AddHours(11), reservation.EndTime);
        }

        [Fact]
        public async Task EditGet_WhenReservationBelongsToAnotherUser_ReturnsForbid()
        {
            using var db = TestDbFactory.CreateDbContext();

            var station = CreateApprovedAppStation(1);
            db.ChargingStations.Add(station);

            db.Reservations.Add(new Reservation
            {
                Id = 10,
                UserId = "owner-user",
                StationId = station.Id,
                Station = station,
                StartTime = DateTime.Now.AddDays(1),
                EndTime = DateTime.Now.AddDays(1).AddHours(1),
                Status = ReservationStatus.Confirmed
            });

            await db.SaveChangesAsync();

            var controller = CreateController(db, "another-user");

            var result = await controller.Edit(10);

            Assert.IsType<ForbidResult>(result);
        }

        [Fact]
        public async Task EditPost_WhenInputIsValid_UpdatesReservationAndRedirects()
        {
            using var db = TestDbFactory.CreateDbContext();

            var station = CreateApprovedAppStation(1);
            db.ChargingStations.Add(station);

            var reservation = new Reservation
            {
                Id = 15,
                UserId = "user1",
                StationId = station.Id,
                Station = station,
                StartTime = DateTime.Today.AddDays(3).AddHours(10),
                EndTime = DateTime.Today.AddDays(3).AddHours(11),
                Status = ReservationStatus.Confirmed
            };

            db.Reservations.Add(reservation);
            await db.SaveChangesAsync();

            var controller = CreateController(db, "user1");

            var updatedDate = DateTime.Today.AddDays(3);

            var model = new ReservationCreateViewModel
            {
                ReservationId = 15,
                StationId = station.Id,
                SelectedDate = updatedDate,
                StartHour = "12:00",
                EndHour = "13:00"
            };

            var result = await controller.Edit(15, model);

            var redirect = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Index", redirect.ActionName);

            var dbReservation = await db.Reservations.FindAsync(15);
            Assert.NotNull(dbReservation);
            Assert.Equal(updatedDate.AddHours(12), dbReservation!.StartTime);
            Assert.Equal(updatedDate.AddHours(13), dbReservation.EndTime);
            Assert.Equal(ReservationStatus.Confirmed, dbReservation.Status);
        }

        [Fact]
        public async Task Cancel_WhenReservationBelongsToDifferentUser_ReturnsForbid()
        {
            using var db = TestDbFactory.CreateDbContext();

            var station = CreateApprovedAppStation(1);
            db.ChargingStations.Add(station);

            db.Reservations.Add(new Reservation
            {
                Id = 20,
                UserId = "owner-user",
                StationId = station.Id,
                Station = station,
                StartTime = DateTime.Now.AddDays(1),
                EndTime = DateTime.Now.AddDays(1).AddHours(1),
                Status = ReservationStatus.Confirmed
            });

            await db.SaveChangesAsync();

            var controller = CreateController(db, "different-user");

            var result = await controller.Cancel(20);

            Assert.IsType<ForbidResult>(result);
        }

        [Fact]
        public async Task Cancel_WhenReservationCanBeCancelled_SetsStatusToCancelled()
        {
            using var db = TestDbFactory.CreateDbContext();

            var station = CreateApprovedAppStation(1);
            db.ChargingStations.Add(station);

            db.Reservations.Add(new Reservation
            {
                Id = 21,
                UserId = "user1",
                StationId = station.Id,
                Station = station,
                StartTime = DateTime.Now.AddDays(1),
                EndTime = DateTime.Now.AddDays(1).AddHours(1),
                Status = ReservationStatus.Confirmed
            });

            await db.SaveChangesAsync();

            var controller = CreateController(db, "user1");

            var result = await controller.Cancel(21);

            var redirect = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Index", redirect.ActionName);

            var reservation = await db.Reservations.FindAsync(21);
            Assert.Equal(ReservationStatus.Cancelled, reservation!.Status);
        }

        [Fact]
        public async Task DeleteConfirmed_WhenReservationBelongsToOwner_RemovesItAndRedirects()
        {
            using var db = TestDbFactory.CreateDbContext();

            var station = CreateApprovedAppStation(1);
            db.ChargingStations.Add(station);

            db.Reservations.Add(new Reservation
            {
                Id = 30,
                UserId = "user1",
                StationId = station.Id,
                Station = station,
                StartTime = DateTime.Now.AddDays(2),
                EndTime = DateTime.Now.AddDays(2).AddHours(1),
                Status = ReservationStatus.Confirmed
            });

            await db.SaveChangesAsync();

            var controller = CreateController(db, "user1");

            var result = await controller.DeleteConfirmed(30);

            var redirect = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Index", redirect.ActionName);
            Assert.Empty(db.Reservations);
        }

        [Fact]
        public async Task GetAvailability_WhenStationDoesNotExist_ReturnsNotFound()
        {
            using var db = TestDbFactory.CreateDbContext();
            var controller = CreateController(db, "user1");

            var result = await controller.GetAvailability(404, DateTime.Today.AddDays(1));

            Assert.IsType<NotFoundResult>(result);
        }

        [Fact]
        public async Task GetAvailability_WhenStationExists_ReturnsJsonResult()
        {
            using var db = TestDbFactory.CreateDbContext();

            var station = CreateApprovedAppStation(50);
            db.ChargingStations.Add(station);
            await db.SaveChangesAsync();

            var controller = CreateController(db, "user1");

            var result = await controller.GetAvailability(50, DateTime.Today.AddDays(1));

            var json = Assert.IsType<JsonResult>(result);
            Assert.NotNull(json.Value);
        }
    }
}