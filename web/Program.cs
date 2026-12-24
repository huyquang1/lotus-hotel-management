using HotelManagement.Application;
using HotelManagement.Infrastructure;
using HotelManagement.Web;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http.Json;
using MySqlConnector;
using System.Text.Json.Serialization;

var builder = WebApplication.CreateBuilder(args);
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddCors(options => options.AddPolicy("LiveServer", policy =>
    policy.WithOrigins(
            "http://localhost:5500", "http://127.0.0.1:5500", "http://[::1]:5500",
            "http://localhost:5501", "http://127.0.0.1:5501", "http://[::1]:5501")
        .AllowAnyHeader()
        .AllowAnyMethod()
        .AllowCredentials()));
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.Cookie.Name = "Lotus.Hotel.Session";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
        options.Events.OnRedirectToLogin = context =>
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return Task.CompletedTask;
        };
        options.Events.OnRedirectToAccessDenied = context =>
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return Task.CompletedTask;
        };
    });
builder.Services.AddAuthorization();

var connectionString = builder.Configuration.GetConnectionString("Hotel")
    ?? Environment.GetEnvironmentVariable("HOTEL_DB");
if (connectionString is null && Environment.GetEnvironmentVariable("HOTEL_DB_PASSWORD") is { } databasePassword)
{
    connectionString = new MySqlConnectionStringBuilder
    {
        Server = "localhost",
        Port = 3306,
        Database = "hotel_management",
        UserID = "root",
        Password = databasePassword,
        CharacterSet = "utf8mb4"
    }.ConnectionString;
}
connectionString ??= "Server=localhost;Port=3306;Database=hotel_management;User ID=root;Password=;CharSet=utf8mb4;";

builder.Services.AddSingleton<IHotelRepository>(_ => new MySqlHotelRepository(connectionString));
builder.Services.AddSingleton<AuthService>();
builder.Services.AddSingleton<CatalogService>();
builder.Services.AddSingleton<RoomService>();
builder.Services.AddSingleton<GuestService>();
builder.Services.AddSingleton<ReservationService>();
builder.Services.AddSingleton<CheckInOutProcessor>();
builder.Services.AddSingleton<RoomServiceOrderService>();
builder.Services.AddSingleton<InvoiceHistoryService>();

var app = builder.Build();
app.UseDefaultFiles();
app.UseStaticFiles();
app.UseCors("LiveServer");
app.UseAuthentication();
app.UseAuthorization();
ApiEndpoints.Map(app);
app.Run();
