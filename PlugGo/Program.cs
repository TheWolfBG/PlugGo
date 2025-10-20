using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using PlugGo.Data;

namespace PlugGo
{
    // ? Опция за Google Maps ключа (може и в отделен файл Options/GoogleMapsOptions.cs)
    public class GoogleMapsOptions
    {
        public string ApiKey { get; set; } = string.Empty;
    }

    public class Program
    {
        public static void Main(string[] args)
        {
            var builder = WebApplication.CreateBuilder(args);

            // ============================
            // Database & Identity
            // ============================
            var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
                ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");

            builder.Services.AddDbContext<ApplicationDbContext>(options =>
                options.UseSqlServer(connectionString));

            builder.Services.AddDatabaseDeveloperPageExceptionFilter();

            builder.Services.AddDefaultIdentity<IdentityUser>(options =>
                    options.SignIn.RequireConfirmedAccount = true)
                .AddEntityFrameworkStores<ApplicationDbContext>();

            builder.Services.AddControllersWithViews();

            // ============================
            // Google Maps конфигурация
            // ============================
            builder.Services.Configure<GoogleMapsOptions>(
                builder.Configuration.GetSection("GoogleMaps"));

            var app = builder.Build();

            // ============================
            // Middleware pipeline
            // ============================
            if (app.Environment.IsDevelopment())
            {
                app.UseMigrationsEndPoint();
            }
            else
            {
                app.UseExceptionHandler("/Home/Error");
                app.UseHsts();
            }

            app.UseHttpsRedirection();

            // ? За да зарежда статични файлове от wwwroot (Bootstrap, JS, CSS)
            app.UseStaticFiles();

            app.UseRouting();

            // ? Authentication преди Authorization
            app.UseAuthentication();
            app.UseAuthorization();

            // ============================
            // Routing
            // ============================

            // API контролери (например /api/stations)
            app.MapControllers();

            // Default MVC route
            app.MapControllerRoute(
                name: "default",
                pattern: "{controller=Home}/{action=Index}/{id?}");

            // Razor Pages (Identity UI)
            app.MapRazorPages();

            app.Run();
        }
    }
}
