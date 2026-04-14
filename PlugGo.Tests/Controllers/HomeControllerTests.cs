using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Moq;
using PlugGo.Controllers;
using PlugGo.Data;
using PlugGo.Models;
using Xunit;

namespace PlugGo.Tests.Controllers
{
    public class HomeControllerTests
    {
        [Fact]
        public async Task Index_ReturnsView_WithCorrectHomeStats()
        {
            using var db = CreateDbContext();

            db.ChargingStations.AddRange(
                new ChargingStation
                {
                    Id = 1,
                    Name = "App Station 1",
                    Lat = 42.6977,
                    Lng = 23.3219,
                    Address = "Address 1",
                    Source = StationSource.App
                },
                new ChargingStation
                {
                    Id = 2,
                    Name = "App Station 2",
                    Lat = 42.7000,
                    Lng = 23.3300,
                    Address = "Address 2",
                    Source = StationSource.App
                },
                new ChargingStation
                {
                    Id = 3,
                    Name = "Google Station",
                    Lat = 42.7100,
                    Lng = 23.3400,
                    Address = "Address 3",
                    Source = StationSource.Google
                });

            db.Reservations.AddRange(
                new Reservation
                {
                    Id = 1,
                    UserId = "user-1",
                    Status = ReservationStatus.Completed
                },
                new Reservation
                {
                    Id = 2,
                    UserId = "user-2",
                    Status = ReservationStatus.Pending
                },
                new Reservation
                {
                    Id = 3,
                    UserId = "user-3",
                    Status = ReservationStatus.Completed
                });

            db.Users.AddRange(
                new IdentityUser
                {
                    Id = "user-1",
                    UserName = "user1@test.com",
                    Email = "user1@test.com"
                },
                new IdentityUser
                {
                    Id = "user-2",
                    UserName = "user2@test.com",
                    Email = "user2@test.com"
                },
                new IdentityUser
                {
                    Id = "user-3",
                    UserName = "user3@test.com",
                    Email = "user3@test.com"
                });

            db.ForumTopics.AddRange(
                new Models.Forum.ForumTopic
                {
                    Id = 1,
                    Title = "Approved Topic 1",
                    Body = "Body 1",
                    AuthorId = "user-1",
                    AuthorDisplayName = "User 1",
                    CreatedUtc = DateTime.UtcNow.AddDays(-2),
                    IsApproved = true,
                    IsDeleted = false
                },
                new Models.Forum.ForumTopic
                {
                    Id = 2,
                    Title = "Approved Topic 2",
                    Body = "Body 2",
                    AuthorId = "user-2",
                    AuthorDisplayName = "User 2",
                    CreatedUtc = DateTime.UtcNow.AddDays(-1),
                    IsApproved = true,
                    IsDeleted = false
                },
                new Models.Forum.ForumTopic
                {
                    Id = 3,
                    Title = "Pending Topic",
                    Body = "Body 3",
                    AuthorId = "user-3",
                    AuthorDisplayName = "User 3",
                    CreatedUtc = DateTime.UtcNow,
                    IsApproved = false,
                    IsDeleted = false
                },
                new Models.Forum.ForumTopic
                {
                    Id = 4,
                    Title = "Deleted Topic",
                    Body = "Body 4",
                    AuthorId = "user-1",
                    AuthorDisplayName = "User 1",
                    CreatedUtc = DateTime.UtcNow,
                    IsApproved = true,
                    IsDeleted = true
                });

            await db.SaveChangesAsync();

            var controller = CreateController(db);

            var result = await controller.Index();

            var viewResult = Assert.IsType<ViewResult>(result);
            var model = Assert.IsType<HomeStatsViewModel>(viewResult.Model);

            Assert.Equal(2, model.StationsCreated);
            Assert.Equal(2, model.SuccessfulReservations);
            Assert.Equal(3, model.RegisteredUsers);
            Assert.Equal(2, model.ForumTopics);
        }

        [Fact]
        public async Task Index_WhenDatabaseIsEmpty_ReturnsZeroStats()
        {
            using var db = CreateDbContext();
            var controller = CreateController(db);

            var result = await controller.Index();

            var viewResult = Assert.IsType<ViewResult>(result);
            var model = Assert.IsType<HomeStatsViewModel>(viewResult.Model);

            Assert.Equal(0, model.StationsCreated);
            Assert.Equal(0, model.SuccessfulReservations);
            Assert.Equal(0, model.RegisteredUsers);
            Assert.Equal(0, model.ForumTopics);
        }

        [Fact]
        public async Task Index_CountsOnlyCompletedReservations()
        {
            using var db = CreateDbContext();

            db.Reservations.AddRange(
                new Reservation
                {
                    Id = 1,
                    UserId = "user-1",
                    Status = ReservationStatus.Completed
                },
                new Reservation
                {
                    Id = 2,
                    UserId = "user-2",
                    Status = ReservationStatus.Cancelled
                },
                new Reservation
                {
                    Id = 3,
                    UserId = "user-3",
                    Status = ReservationStatus.Pending
                });

            await db.SaveChangesAsync();

            var controller = CreateController(db);

            var result = await controller.Index();

            var viewResult = Assert.IsType<ViewResult>(result);
            var model = Assert.IsType<HomeStatsViewModel>(viewResult.Model);

            Assert.Equal(1, model.SuccessfulReservations);
        }

        [Fact]
        public async Task Index_CountsOnlyAppStations()
        {
            using var db = CreateDbContext();

            db.ChargingStations.AddRange(
                new ChargingStation
                {
                    Id = 1,
                    Name = "App Station",
                    Lat = 42.6977,
                    Lng = 23.3219,
                    Address = "Address 1",
                    Source = StationSource.App
                },
                new ChargingStation
                {
                    Id = 2,
                    Name = "Google Station 1",
                    Lat = 42.7000,
                    Lng = 23.3300,
                    Address = "Address 2",
                    Source = StationSource.Google
                },
                new ChargingStation
                {
                    Id = 3,
                    Name = "Google Station 2",
                    Lat = 42.7100,
                    Lng = 23.3400,
                    Address = "Address 3",
                    Source = StationSource.Google
                });

            await db.SaveChangesAsync();

            var controller = CreateController(db);

            var result = await controller.Index();

            var viewResult = Assert.IsType<ViewResult>(result);
            var model = Assert.IsType<HomeStatsViewModel>(viewResult.Model);

            Assert.Equal(1, model.StationsCreated);
        }

        [Fact]
        public async Task Index_CountsOnlyApprovedAndNotDeletedForumTopics()
        {
            using var db = CreateDbContext();

            db.ForumTopics.AddRange(
                new Models.Forum.ForumTopic
                {
                    Id = 1,
                    Title = "Approved visible",
                    Body = "Body 1",
                    AuthorId = "user-1",
                    AuthorDisplayName = "User 1",
                    CreatedUtc = DateTime.UtcNow.AddDays(-2),
                    IsApproved = true,
                    IsDeleted = false
                },
                new Models.Forum.ForumTopic
                {
                    Id = 2,
                    Title = "Pending",
                    Body = "Body 2",
                    AuthorId = "user-2",
                    AuthorDisplayName = "User 2",
                    CreatedUtc = DateTime.UtcNow.AddDays(-1),
                    IsApproved = false,
                    IsDeleted = false
                },
                new Models.Forum.ForumTopic
                {
                    Id = 3,
                    Title = "Deleted",
                    Body = "Body 3",
                    AuthorId = "user-3",
                    AuthorDisplayName = "User 3",
                    CreatedUtc = DateTime.UtcNow,
                    IsApproved = true,
                    IsDeleted = true
                });

            await db.SaveChangesAsync();

            var controller = CreateController(db);

            var result = await controller.Index();

            var viewResult = Assert.IsType<ViewResult>(result);
            var model = Assert.IsType<HomeStatsViewModel>(viewResult.Model);

            Assert.Equal(1, model.ForumTopics);
        }

        [Fact]
        public void Privacy_ReturnsView()
        {
            using var db = CreateDbContext();
            var controller = CreateController(db);

            var result = controller.Privacy();

            Assert.IsType<ViewResult>(result);
        }

        [Fact]
        public void Error_ReturnsView_WithErrorViewModel()
        {
            using var db = CreateDbContext();
            var controller = CreateController(db);

            controller.ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext()
            };
            controller.HttpContext.TraceIdentifier = "trace-123";

            var result = controller.Error();

            var viewResult = Assert.IsType<ViewResult>(result);
            var model = Assert.IsType<ErrorViewModel>(viewResult.Model);

            Assert.Equal("trace-123", model.RequestId);
        }

        private static HomeController CreateController(ApplicationDbContext db)
        {
            var loggerMock = new Mock<ILogger<HomeController>>();
            return new HomeController(loggerMock.Object, db);
        }

        private static ApplicationDbContext CreateDbContext()
        {
            var options = new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options;

            return new ApplicationDbContext(options);
        }
    }
}