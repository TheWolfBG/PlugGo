// ▼ Добавки за форума
using Microsoft.AspNetCore.Http.Features;         // за лимити на upload (по избор)
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using PlugGo.Data;
using PlugGo.Hubs;
using PlugGo.Infrastructure.Auth;
using PlugGo.Services;
using PlugGo.Services.Forums;
using PlugGo.Services.AiAssistant;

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

            // ============================
            // ▶▶ ДОБАВКИ ЗА ФОРУМА
            // ============================

            // 1) Политики за форума
            builder.Services.AddAuthorization(options =>
            {
                // Модерация (както си го имаш)
                options.AddPolicy("CanModerateForum", policy =>
                    policy.RequireRole(ForumRoles.Admin, ForumRoles.ForumModerator, ForumRoles.Owner));

                // ✅ Управление на забранени думи
                // Само: Owner, Admin, ForumModerator (по твое изискване)
                options.AddPolicy("CanManageForbiddenWords", policy =>
                    policy.RequireRole(ForumRoles.Owner, ForumRoles.Admin, ForumRoles.ForumModerator));
            });

            // 2) Регистрация на Forum Service (DI)
            // ✅ Пълен namespace, за да няма ambiguous reference
            builder.Services.AddScoped<IForumService, PlugGo.Services.Forums.ForumService>();

            // ✅ Content censor service (динамична цензура / маркиране за модератори)
            builder.Services.AddScoped<IContentCensorService, ContentCensorService>();

            // 3) SignalR за чат-изираните теми
            builder.Services.AddSignalR();

            // 4) (По избор) лимит за качване на файлове в постовете (напр. 15 MB)
            builder.Services.Configure<FormOptions>(o =>
            {
                o.MultipartBodyLengthLimit = 15 * 1024 * 1024; // 15 MB
            });

            // ============================
            // ▶▶ ДОБАВКИ ЗА AI ASSISTANT (ChatGPT + KB)
            // ============================

            builder.Services.AddHttpClient();   // ✅ нужно за OpenAI API
            builder.Services.AddMemoryCache();  // ✅ нужно за кеширане

            // ❗ Смяна: Singleton -> Scoped (по-правилно)
            builder.Services.AddScoped<IAiAssistantService, AiAssistantService>();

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

            // ▶ Map-ване на SignalR хъба за форума
            app.MapHub<ForumHub>("/hubs/forum");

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
