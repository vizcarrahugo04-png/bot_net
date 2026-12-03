using System.Threading.RateLimiting;
using bot_net.Services;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using Npgsql;

AppContext.SetSwitch("Npgsql.EnableLegacyTimestampBehavior", true);

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllersWithViews();
builder.Services.AddDistributedMemoryCache();
builder.Services.AddMemoryCache();
builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromMinutes(20);
    options.Cookie.Name = "njh.sesion";
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
});

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.ForwardLimit = 1;
    options.KnownNetworks.Clear();
    options.KnownProxies.Clear();
});

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("consultas", context =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: context.Connection.RemoteIpAddress?.ToString() ?? "anonimo",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 15,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
                AutoReplenishment = true
            }));
});

builder.Services.AddHealthChecks();

builder.Services.AddDbContext<bot_net.Data.ApplicationDbContext>(options =>
    options.UseNpgsql(GetPostgresConnectionString(builder.Configuration.GetConnectionString("DefaultConnection"))));

builder.Services.AddScoped<bot_net.Services.IGmailService, bot_net.Services.GmailService>();

builder.Services.Configure<GoogleSheetOptions>(builder.Configuration.GetSection(GoogleSheetOptions.SectionName));
builder.Services.AddHttpClient<GoogleSheetService>(client =>
{
    client.Timeout = TimeSpan.FromSeconds(10);
});

var app = builder.Build();

// Railway termina TLS en su proxy: hay que confiar en X-Forwarded-* para
// obtener el esquema y la IP reales del cliente.
app.UseForwardedHeaders();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
    app.UseHttpsRedirection();
}
else
{
    app.UseDeveloperExceptionPage();
}

app.Use(async (context, next) =>
{
    context.Response.Headers["X-Content-Type-Options"] = "nosniff";
    context.Response.Headers["Referrer-Policy"] = "no-referrer";
    context.Response.Headers["X-Frame-Options"] = "DENY";
    context.Response.Headers["Permissions-Policy"] = "geolocation=(), microphone=(), camera=()";
    await next();
});

app.UseStaticFiles();
app.UseRouting();
app.UseRateLimiter();
app.UseSession();
app.UseAuthorization();
app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.MapHealthChecks("/health");

var port = Environment.GetEnvironmentVariable("PORT");
if (!string.IsNullOrEmpty(port))
{
    app.Run($"http://0.0.0.0:{port}");
}
else
{
    app.Run();
}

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