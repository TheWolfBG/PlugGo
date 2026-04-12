using System.Collections.Generic;
using PlugGo.Models.AiAssistant;
using PlugGo.Services.AiAssistant;
using Xunit;

namespace PlugGo.Tests.Services
{
    public class AiUserContextFormatterTests
    {
        [Fact]
        public void BuildContextText_WhenContextIsEmpty_ReturnsEmptyString()
        {
            var ctx = new AiUserContext();

            var result = AiUserContextFormatter.BuildContextText(ctx);

            Assert.Equal(string.Empty, result);
        }

        [Fact]
        public void BuildContextText_WhenNameCityAndLanguageExist_IncludesThem()
        {
            var ctx = new AiUserContext
            {
                FullName = "Ivan Ivanov",
                City = "Burgas",
                Language = "bg"
            };

            var result = AiUserContextFormatter.BuildContextText(ctx);

            Assert.Contains("User name: Ivan Ivanov", result);
            Assert.Contains("User city: Burgas", result);
            Assert.Contains("User language: bg", result);
        }

        [Fact]
        public void BuildContextText_WhenVehicleDataExists_IncludesVehicleSection()
        {
            var ctx = new AiUserContext
            {
                VehicleType = "EV",
                VehicleBrand = "Tesla",
                VehicleModel = "Model 3",
                VehicleYear = 2022,
                VehicleTrim = "Long Range"
            };

            var result = AiUserContextFormatter.BuildContextText(ctx);

            Assert.Contains("User vehicle:", result);
            Assert.Contains("- Type: EV", result);
            Assert.Contains("- Brand: Tesla", result);
            Assert.Contains("- Model: Model 3", result);
            Assert.Contains("- Year: 2022", result);
            Assert.Contains("- Trim: Long Range", result);
        }

        [Fact]
        public void BuildContextText_WhenPreferredConnectorsExist_IncludesThem()
        {
            var ctx = new AiUserContext
            {
                PreferredConnectors = new List<string> { "CCS", "Type2" }
            };

            var result = AiUserContextFormatter.BuildContextText(ctx);

            Assert.Contains("- Preferred connectors: CCS, Type2", result);
        }

        [Fact]
        public void BuildContextText_WhenOnlyBasicFieldsExist_DoesNotAddVehicleSection()
        {
            var ctx = new AiUserContext
            {
                FullName = "Ivan Ivanov",
                City = "Aytos"
            };

            var result = AiUserContextFormatter.BuildContextText(ctx);

            Assert.Contains("User name: Ivan Ivanov", result);
            Assert.Contains("User city: Aytos", result);
            Assert.DoesNotContain("User vehicle:", result);
        }
    }
}