using Anamnez.Web.Data;
using Anamnez.Web.Domain.Entities;
using Anamnez.Web.Infrastructure;
using Anamnez.Web.Mcp;
using Anamnez.Web.Mcp.Auth;
using Anamnez.Web.Services.Implementations;
using Anamnez.Web.Services.Interfaces;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

var connection = new SqliteConnectionStringBuilder(
    builder.Configuration.GetConnectionString("DefaultConnection") ?? "Data Source=anamnez.db");
if (connection.Mode != SqliteOpenMode.Memory && connection.DataSource is not ("" or ":memory:"))
    connection.DataSource = Path.GetFullPath(connection.DataSource, builder.Environment.ContentRootPath);

builder.Services.AddDbContext<ApplicationDbContext>(options => options.UseSqlite(connection.ToString()));

builder.Services
    .AddIdentity<ApplicationUser, IdentityRole>(options =>
    {
        options.Password.RequiredLength = 3;
        options.Password.RequireDigit = false;
        options.Password.RequireLowercase = false;
        options.Password.RequireUppercase = false;
        options.Password.RequireNonAlphanumeric = false;
        options.User.RequireUniqueEmail = true;
    })
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddDefaultTokenProviders();

builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Account/Login";
    options.AccessDeniedPath = "/Account/AccessDenied";
});

builder.Services.AddControllersWithViews(options =>
{
    options.ModelBinderProviders.Insert(0, new FlexibleDecimalModelBinder());
    options.ModelBindingMessageProvider.SetValueMustNotBeNullAccessor(_ => "Bu alanı doldurun.");
    options.ModelBindingMessageProvider.SetValueMustBeANumberAccessor(_ => "Geçerli bir sayısal değer giriniz.");
    options.ModelBindingMessageProvider.SetAttemptedValueIsInvalidAccessor((_, _) => "Girilen değer bu alan için geçerli değil.");
    options.ModelBindingMessageProvider.SetValueIsInvalidAccessor(_ => "Girilen değer geçersiz.");
    options.ModelBindingMessageProvider.SetMissingBindRequiredValueAccessor(_ => "Zorunlu alan eksik.");
});
builder.Services.AddProblemDetails();
builder.Services.AddHttpContextAccessor();
builder.Services.AddSingleton<IDateTimeProvider, SystemDateTimeProvider>();
builder.Services.AddScoped<IMcpTokenService, McpTokenService>();
builder.Services.AddScoped<IPetService, PetService>();
builder.Services.AddScoped<IAppointmentService, AppointmentService>();
builder.Services.AddAnamnezMcpInfrastructure(builder.Configuration);

var app = builder.Build();

if (!app.Environment.IsEnvironment("Testing"))
    await DbSeeder.SeedAsync(app.Services);

app.UseRequestLocalization("tr-TR");
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
}

app.UseWhen(
    ctx => !ctx.Request.Path.StartsWithSegments("/api") && !ctx.Request.Path.StartsWithSegments("/mcp"),
    branch => branch.UseStatusCodePagesWithReExecute("/Home/HttpStatus", "?code={0}"));

app.UseStaticFiles();
app.MapGet("/favicon.ico", () => Results.Redirect("/favicon.svg", permanent: true));
app.UseRouting();
app.UseCors();
app.UseAuthentication();
app.UseAuthorization();

app.MapMcp("/mcp")
    .RequireAuthorization(McpPersonalTokenDefaults.PolicyName)
    .RequireCors(McpServiceCollectionExtensions.InspectorCorsPolicy);

app.MapControllerRoute(
    name: "areas",
    pattern: "{area:exists}/{controller=Dashboard}/{action=Index}/{id?}");

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();

public partial class Program;
