using HotelManagement.Application;
using MySqlConnector;
using HotelManagement.Domain;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using System.Security.Claims;

namespace HotelManagement.Web;

public static class ApiEndpoints
{
    public static void Map(WebApplication app)
    {
        app.MapGet("/api/health", () => Results.Ok(new { status = "ok" }));
        app.MapPost("/api/auth/login", Login);
        app.MapGet("/api/auth/me", CurrentUser).RequireAuthorization();
        app.MapPost("/api/auth/logout", (Delegate)Logout).RequireAuthorization();

        var api = app.MapGroup("/api").RequireAuthorization();
        api.MapGet("/rooms", GetRooms);
        api.MapGet("/guests", GetGuests);
        api.MapPost("/guests", SaveGuest);
        api.MapGet("/reservations", GetReservations);
        api.MapGet("/invoices", GetInvoiceHistory);
        api.MapPost("/reservations", CreateReservation);
        api.MapPost("/reservations/{id:int}/cancel", CancelReservation);
        api.MapPost("/reservations/{id:int}/check-in", CheckIn);
        api.MapPost("/reservations/{id:int}/check-out", CheckOut);
        api.MapGet("/service-items", GetServiceItems);
        api.MapGet("/reservations/{id:int}/services", GetServiceOrders);
        api.MapPost("/reservations/{id:int}/services", AddServiceOrder);

        var manager = api.MapGroup("/manager").RequireAuthorization(policy => policy.RequireRole(UserRole.Manager.ToString()));
        manager.MapGet("/room-types", GetRoomTypes);
        manager.MapPatch("/room-types/{id:int}/price", UpdateRoomTypePrice);
        manager.MapGet("/service-items", GetAllServiceItems);
        manager.MapPost("/rooms", CreateRoom);
        manager.MapPatch("/rooms/{id:int}/status", SetRoomStatus);
        manager.MapPost("/service-items", SaveServiceItem);
    }

    private static async Task<IResult> Login(LoginRequest request, AuthService auth, HttpContext context)
    {
        try
        {
            var user = await auth.AuthenticateAsync(request.Username, request.Password, context.RequestAborted);
            var claims = new[]
            {
                new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
                new Claim(ClaimTypes.Name, user.DisplayName),
                new Claim(ClaimTypes.Role, user.Role),
                new Claim("username", user.Username)
            };
            var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
            await context.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(identity),
                new AuthenticationProperties { IsPersistent = request.RememberMe });
            return Results.Ok(new { username = user.Username, displayName = user.DisplayName, role = user.Role });
        }
        catch (Exception ex) { return Error(ex); }
    }

    private static IResult CurrentUser(HttpContext context) => Results.Ok(new
    {
        username = context.User.FindFirstValue("username"),
        displayName = context.User.Identity?.Name,
        role = context.User.FindFirstValue(ClaimTypes.Role)
    });

    private static async Task<IResult> Logout(HttpContext context)
    {
        await context.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return Results.Ok(new { message = "Đã đăng xuất." });
    }

    private static async Task<IResult> GetRoomTypes(CatalogService catalog)
    {
        try { return Results.Ok(await catalog.GetRoomTypesAsync()); }
        catch (Exception ex) { return Error(ex); }
    }

    private static async Task<IResult> GetAllServiceItems(RoomServiceOrderService service)
    {
        try { return Results.Ok(await service.GetAllItemsAsync()); }
        catch (Exception ex) { return Error(ex); }
    }

    private static async Task<IResult> UpdateRoomTypePrice(int id, UpdateRoomTypePriceRequest request, CatalogService catalog)
    {
        try { await catalog.UpdateRoomTypePriceAsync(id, request.BasePrice); return Results.Ok(new { message = "Đã cập nhật giá hạng phòng." }); }
        catch (Exception ex) { return Error(ex); }
    }

    private static async Task<IResult> CreateRoom(CreateRoomRequest request, CatalogService catalog)
    {
        try { return Results.Ok(new { id = await catalog.CreateRoomAsync(request) }); }
        catch (Exception ex) { return Error(ex); }
    }

    private static async Task<IResult> SetRoomStatus(int id, SetRoomStatusRequest request, CatalogService catalog)
    {
        try { await catalog.SetRoomStatusAsync(id, request.Status); return Results.Ok(new { message = "Đã cập nhật trạng thái phòng." }); }
        catch (Exception ex) { return Error(ex); }
    }

    private static async Task<IResult> SaveServiceItem(SaveServiceItemRequest request, CatalogService catalog)
    {
        try { return Results.Ok(new { id = await catalog.SaveServiceItemAsync(request) }); }
        catch (Exception ex) { return Error(ex); }
    }

    private static async Task<IResult> GetRooms(DateOnly? from, DateOnly? to, int? guests, RoomService service)
    {
        try
        {
            if (from.HasValue || to.HasValue || guests.HasValue)
            {
                if (!from.HasValue || !to.HasValue || !guests.HasValue)
                    return Results.BadRequest(new { message = "Cần nhập đủ ngày nhận, ngày trả và số khách để tìm phòng." });
                return Results.Ok(await service.FindAvailableAsync(from.Value, to.Value, guests.Value));
            }
            return Results.Ok(await service.GetAllAsync());
        }
        catch (Exception ex) { return Error(ex); }
    }

    private static async Task<IResult> GetGuests(GuestService service)
    {
        try { return Results.Ok(await service.GetAllAsync()); }
        catch (Exception ex) { return Error(ex); }
    }

    private static async Task<IResult> SaveGuest(SaveGuestRequest request, GuestService service)
    {
        try
        {
            var id = await service.SaveAsync(request.FullName, request.Phone, request.Email, request.IdentityNumber);
            return Results.Ok(new { id });
        }
        catch (Exception ex) { return Error(ex); }
    }

    private static async Task<IResult> GetReservations(ReservationService service)
    {
        try { return Results.Ok(await service.GetAllAsync()); }
        catch (Exception ex) { return Error(ex); }
    }

    private static async Task<IResult> GetInvoiceHistory(InvoiceHistoryService service)
    {
        try { return Results.Ok(await service.GetAllAsync()); }
        catch (Exception ex) { return Error(ex); }
    }

    private static async Task<IResult> CreateReservation(CreateReservationRequest request, ReservationService service)
    {
        try
        {
            var id = await service.CreateAsync(request);
            return Results.Ok(new { id });
        }
        catch (Exception ex) { return Error(ex); }
    }

    private static async Task<IResult> CancelReservation(int id, ReservationService service)
    {
        try { await service.CancelAsync(id); return Results.Ok(new { message = "Đã hủy đặt phòng." }); }
        catch (Exception ex) { return Error(ex); }
    }

    private static async Task<IResult> CheckIn(int id, CheckInOutProcessor processor)
    {
        try { await processor.CheckInAsync(id); return Results.Ok(new { message = "Đã nhận phòng." }); }
        catch (Exception ex) { return Error(ex); }
    }

    private static async Task<IResult> CheckOut(int id, CheckInOutProcessor processor)
    {
        try { return Results.Ok(await processor.CheckOutAsync(id)); }
        catch (Exception ex) { return Error(ex); }
    }

    private static async Task<IResult> GetServiceItems(RoomServiceOrderService service)
    {
        try { return Results.Ok(await service.GetItemsAsync()); }
        catch (Exception ex) { return Error(ex); }
    }

    private static async Task<IResult> GetServiceOrders(int id, RoomServiceOrderService service)
    {
        try { return Results.Ok(await service.GetOrdersAsync(id)); }
        catch (Exception ex) { return Error(ex); }
    }

    private static async Task<IResult> AddServiceOrder(int id, AddServiceOrderRequest request, RoomServiceOrderService service)
    {
        try
        {
            await service.AddAsync(id, request.ServiceItemId, request.Quantity);
            return Results.Ok(new { message = "Đã ghi nhận dịch vụ." });
        }
        catch (Exception ex) { return Error(ex); }
    }

    private static IResult Error(Exception ex) => ex switch
    {
        ArgumentException or InvalidOperationException =>
            Results.BadRequest(new { message = ex.Message }),
        MySqlException =>
            Results.Problem("Không thể kết nối cơ sở dữ liệu. Kiểm tra MySQL và cấu hình HOTEL_DB.", statusCode: StatusCodes.Status503ServiceUnavailable),
        _ => Results.Problem("Đã xảy ra lỗi khi xử lý yêu cầu.", statusCode: StatusCodes.Status500InternalServerError)
    };

    public sealed record SaveGuestRequest(string FullName, string Phone, string? Email, string? IdentityNumber);
    public sealed record AddServiceOrderRequest(int ServiceItemId, int Quantity);
    public sealed record LoginRequest(string Username, string Password, bool RememberMe = false);
    public sealed record SetRoomStatusRequest(RoomStatus Status);
    public sealed record UpdateRoomTypePriceRequest(decimal BasePrice);
}
