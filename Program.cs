using Microsoft.EntityFrameworkCore;
using Npgsql;
using bot_net.Services;

AppContext.SetSwitch("Npgsql.EnableLegacyTimestampBehavior", true);

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllersWithViews();
builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromMinutes(20);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
});

builder.Services.AddDbContext<bot_net.Data.ApplicationDbContext>(options =>
    options.UseNpgsql(GetPostgresConnectionString(builder.Configuration.GetConnectionString("DefaultConnection"))));

builder.Services.Configure<bot_net.Services.GmailOptions>(
    builder.Configuration.GetSection(bot_net.Services.GmailOptions.SectionName));
builder.Services.AddScoped<bot_net.Services.IGmailService, bot_net.Services.GmailService>();

builder.Services.Configure<GoogleSheetOptions>(builder.Configuration.GetSection(GoogleSheetOptions.SectionName));
builder.Services.AddHttpClient<GoogleSheetService>();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
}

app.UseStaticFiles();
app.UseRouting();
app.UseSession();
app.UseAuthorization();
app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

// Configuración correcta del puerto para Railway
var port = Environment.GetEnvironmentVariable("PORT") ?? "8080";
app.Run($"http://0.0.0.0:{port}");

static string GetPostgresConnectionString(string? configuredConnectionString)
{
    if (string.IsNullOrWhiteSpace(configuredConnectionString))
    {
        throw new InvalidOperationException(
            "ConnectionStrings:DefaultConnection no está configurada. Define una cadena PostgreSQL o la URL postgresql:// de Railway.");
    }

    if (!Uri.TryCreate(configuredConnectionString, UriKind.Absolute, out var connectionUri) ||
        (!string.Equals(connectionUri.Scheme, "postgres", StringComparison.OrdinalIgnoreCase) &&
         !string.Equals(connectionUri.Scheme, "postgresql", StringComparison.OrdinalIgnoreCase)))
    {
        return configuredConnectionString;
    }

    var userInfo = connectionUri.UserInfo.Split(':', 2);
    if (userInfo.Length != 2 || string.IsNullOrWhiteSpace(connectionUri.Host))
    {
        throw new InvalidOperationException("La URL de PostgreSQL configurada no contiene usuario, contraseña y host válidos.");
    }

    var connectionBuilder = new NpgsqlConnectionStringBuilder
    {
        Host = connectionUri.Host,
        Port = connectionUri.Port > 0 ? connectionUri.Port : 5432,
        Database = connectionUri.AbsolutePath.Trim('/'),
        Username = Uri.UnescapeDataString(userInfo[0]),
        Password = Uri.UnescapeDataString(userInfo[1]),
        SslMode = SslMode.Require
    };

    return connectionBuilder.ConnectionString;
}