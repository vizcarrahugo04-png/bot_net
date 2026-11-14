using Microsoft.EntityFrameworkCore;
using bot_net.Services;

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
    options.UseSqlServer(builder.ConnectionStrings.DefaultConnection)); // O GetConnectionString("DefaultConnection")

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