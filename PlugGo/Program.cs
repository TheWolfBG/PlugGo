using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using PlugGo.Data;

namespace PlugGo
{
    // Опция за Google Maps ключа
    public class GoogleMapsOptions
    {
        public string ApiKey { get; set; } = string.Empty;
    }

    public class Program
    {
        public static async Task Main(string[] args)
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

            // ============================
            // Identity + Roles
            // ============================
            builder.Services
                .AddDefaultIdentity<IdentityUser>(options =>
                {
                    options.SignIn.RequireConfirmedAccount = false;
                    options.User.RequireUniqueEmail = true;

                    options.Password.RequiredLength = 6;
                    options.Password.RequireDigit = true;
                    options.Password.RequireLowercase = true;
                    options.Password.RequireUppercase = false;
                    options.Password.RequireNonAlphanumeric = false;

                    options.Lockout.MaxFailedAccessAttempts = 5;
                    options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
                })
                .AddRoles<IdentityRole>() // ✅ ДОБАВЕНО - задължително за Roles
                .AddEntityFrameworkStores<ApplicationDbContext>();

            // Cookie настройки (Login/AccessDenied/Logout)
            builder.Services.ConfigureApplicationCookie(opt =>
            {
                opt.LoginPath = "/Account/Login";
                opt.LogoutPath = "/Account/Logout";
                opt.AccessDeniedPath = "/Account/AccessDenied";
                opt.Cookie.HttpOnly = true;
                opt.SlidingExpiration = true;
                opt.ExpireTimeSpan = TimeSpan.FromDays(14);
            });

            builder.Services.AddControllersWithViews();
            builder.Services.AddRazorPages();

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
            app.UseStaticFiles();
            app.UseRouting();
            app.UseAuthentication();
            app.UseAuthorization();

            // ============================
            // ROUTING
            // ============================
            app.MapControllers();

            app.MapControllerRoute(
                name: "default",
                pattern: "{controller=Home}/{action=Index}/{id?}");

            app.MapRazorPages();

            // ============================
            // ROLE SEEDING (Admin)
            // ============================
            await SeedAdminAsync(app);

            app.Run();
        }

        // ============================
        // AUTO-SEED за Admin роля
        // ============================
        private static async Task SeedAdminAsync(IApplicationBuilder app)
        {
            using var scope = app.ApplicationServices.CreateScope();
            var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();

            const string adminRole = "Admin";
            const string adminEmail = "teo@aitos.bg"; // смени при нужда

            // 1. Създаване на роля, ако липсва
            if (!await roleManager.RoleExistsAsync(adminRole))
                await roleManager.CreateAsync(new IdentityRole(adminRole));

            // 2. Намиране на потребителя по имейл
            var user = await userManager.FindByEmailAsync(adminEmail);
            if (user != null && !await userManager.IsInRoleAsync(user, adminRole))
            {
                await userManager.AddToRoleAsync(user, adminRole);
                Console.WriteLine($"✅ Ролята '{adminRole}' е дадена на {adminEmail}");
            }
        }
    }
}
