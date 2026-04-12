using System.Collections.Generic;
using PlugGo.Models.AiAssistant;
using Xunit;

namespace PlugGo.Tests.Services
{
    public class AiUserContextTests
    {
        [Fact]
        public void HasAnyVehicleData_WhenEverythingIsEmpty_ReturnsFalse()
        {
            var ctx = new AiUserContext();

            var result = ctx.HasAnyVehicleData();

            Assert.False(result);
        }

        [Fact]
        public void HasAnyVehicleData_WhenVehicleTypeExists_ReturnsTrue()
        {
            var ctx = new AiUserContext
            {
                VehicleType = "EV"
            };

            var result = ctx.HasAnyVehicleData();

            Assert.True(result);
        }

        [Fact]
        public void HasAnyVehicleData_WhenVehicleBrandExists_ReturnsTrue()
        {
            var ctx = new AiUserContext
            {
                VehicleBrand = "Tesla"
            };

            var result = ctx.HasAnyVehicleData();

            Assert.True(result);
        }

        [Fact]
        public void HasAnyVehicleData_WhenVehicleModelExists_ReturnsTrue()
        {
            var ctx = new AiUserContext
            {
                VehicleModel = "Model 3"
            };

            var result = ctx.HasAnyVehicleData();

            Assert.True(result);
        }

        [Fact]
        public void HasAnyVehicleData_WhenVehicleYearExists_ReturnsTrue()
        {
            var ctx = new AiUserContext
            {
                VehicleYear = 2022
            };

            var result = ctx.HasAnyVehicleData();

            Assert.True(result);
        }

        [Fact]
        public void HasAnyVehicleData_WhenVehicleTrimExists_ReturnsTrue()
        {
            var ctx = new AiUserContext
            {
                VehicleTrim = "Long Range"
            };

            var result = ctx.HasAnyVehicleData();

            Assert.True(result);
        }

        [Fact]
        public void HasAnyVehicleData_WhenPreferredConnectorsExist_ReturnsTrue()
        {
            var ctx = new AiUserContext
            {
                PreferredConnectors = new List<string> { "CCS" }
            };

            var result = ctx.HasAnyVehicleData();

            Assert.True(result);
        }
    }
}