using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

using POS_System.Data;
using POS_System.Middleware;
using POS_System.Models;
using POS_System.Service;
using POS_System.Services;


var builder = WebApplication.CreateBuilder(args);
builder.Services.AddControllersWithViews(options =>
{
    // Every POST form must come from our own pages
    options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
    options.Filters.Add<POS_System.Helpers.ActivityFilter>(); // writes the Activity log
});
builder.Services.AddMemoryCache();

var connectionString = builder.Configuration.GetConnectionString("MyConnection");
builder.Services.AddDbContext<EntityConntext>(options =>
{
    options.UseSqlServer(connectionString);
});
builder.Services.AddScoped<DapperConnection>();
builder.Services.AddScoped<ICateogyRepository, CategoryService>();
builder.Services.AddScoped<ICustomerRepository, CustomerService>();
builder.Services.AddScoped<IProductRepository, ProductService>();
builder.Services.AddScoped<ISupplierRepository, SupplierService>();
builder.Services.AddScoped<IInventoryRepository, InventoryService>();
builder.Services.AddScoped<ICashShiftRepository, CashShiftService>();
builder.Services.AddScoped<IPosRepository, PosService>();
builder.Services.AddScoped<IDebtRepository, DebtService>();
builder.Services.AddScoped<ISettingRepository, SettingService>();
builder.Services.AddScoped<IImageRepository, ImageService>();
builder.Services.AddScoped<ISmartRepository, SmartService>();
builder.Services.AddSingleton<IKhqrRepository, KhqrService>();
builder.Services.AddSingleton<TelegramService>();
builder.Services.AddSingleton<ITelegramRepository>(s => s.GetRequiredService<TelegramService>());
builder.Services.AddHostedService(s => s.GetRequiredService<TelegramService>());
builder.Services.AddScoped<ICurrencyRepository, CurrencyService>();
// Used on every page
builder.Services.AddScoped<ICurrentUserRepository, CurrentUserService>();
builder.Services.AddScoped<ISearchRepository, SearchService>();
builder.Services.AddScoped<IExportRepository, ExportService>();
builder.Services.AddScoped<IActivityRepository, ActivityService>();
builder.Services.AddScoped<IReportRepository, ReportService>();
builder.Services.AddHostedService<DailyReportService>(); // the report of the day on Telegram
builder.Services.AddScoped<IApplicationRoleRepository, ApplicationRoleService>();
builder.Services.AddScoped<IApplyPermissionRepository, ApplyPermissionService>();
builder.Services.AddScoped<IPermissionRepository, PermissionService>();
builder.Services.AddSingleton<IAuthorizationPolicyProvider, DynamicAuthorizationPolicyProvider>();
builder.Services.AddScoped<IAuthorizationHandler, PermissionAuthorizationHandler>();
builder.Services.AddSingleton<IPolicyRepositovy, PolicyService>();


builder.Services.AddHttpContextAccessor();


builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options =>
{
    options.Password.RequireDigit = true;
    options.Password.RequiredLength = 6;
    options.Password.RequireNonAlphanumeric = false;
    options.Password.RequireUppercase = false;
    options.User.RequireUniqueEmail = true;
    options.User.AllowedUserNameCharacters = ""; // Remove restrictions on username characters

    // 5 wrong passwords = wait 10 minutes
    options.Lockout.MaxFailedAccessAttempts = 5;
    options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(10);
})
.AddEntityFrameworkStores<EntityConntext>()
.AddDefaultTokenProviders();

builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Account/Login";
    options.AccessDeniedPath = "/Account/AccessDenied";
    options.LogoutPath = "/Account/Logout";
    options.ExpireTimeSpan = TimeSpan.FromHours(12);
});

// Deleted users and changed roles take effect within 1 minute
builder.Services.Configure<SecurityStampValidatorOptions>(options => options.ValidationInterval = TimeSpan.FromMinutes(1));

builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromMinutes(30);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
});
var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/Home/Status/{0}"); // a friendly page for a wrong address
app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRouting();

app.UseSession();

app.UseAuthentication();
app.UseAuthorization();
app.UseAuthorizationLogging();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Account}/{action=Login}/{id?}")
    .RequireAuthorization(); // every page needs login, except [AllowAnonymous]

app.Run();
