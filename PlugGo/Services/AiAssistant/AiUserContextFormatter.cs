using System.Linq;
using System.Text;
using PlugGo.Models.AiAssistant;

namespace PlugGo.Services.AiAssistant
{
    public static class AiUserContextFormatter
    {
        public static string BuildContextText(AiUserContext ctx)
        {
            var sb = new StringBuilder();

            if (!string.IsNullOrWhiteSpace(ctx.FullName))
                sb.AppendLine("User name: " + ctx.FullName);

            if (!string.IsNullOrWhiteSpace(ctx.City))
                sb.AppendLine("User city: " + ctx.City);

            if (!string.IsNullOrWhiteSpace(ctx.Language))
                sb.AppendLine("User language: " + ctx.Language);

            if (ctx.HasAnyVehicleData())
            {
                sb.AppendLine("User vehicle:");

                if (!string.IsNullOrWhiteSpace(ctx.VehicleType))
                    sb.AppendLine("- Type: " + ctx.VehicleType);

                if (!string.IsNullOrWhiteSpace(ctx.VehicleBrand))
                    sb.AppendLine("- Brand: " + ctx.VehicleBrand);

                if (!string.IsNullOrWhiteSpace(ctx.VehicleModel))
                    sb.AppendLine("- Model: " + ctx.VehicleModel);

                if (ctx.VehicleYear.HasValue)
                    sb.AppendLine("- Year: " + ctx.VehicleYear.Value);

                if (!string.IsNullOrWhiteSpace(ctx.VehicleTrim))
                    sb.AppendLine("- Trim: " + ctx.VehicleTrim);

                if (ctx.PreferredConnectors.Count > 0)
                    sb.AppendLine("- Preferred connectors: " + string.Join(", ", ctx.PreferredConnectors));
            }

            return sb.ToString().Trim();
        }
    }
}
