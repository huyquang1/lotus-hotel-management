using HotelManagement.Domain;

namespace HotelManagement.Application;

public sealed class AuthService(IHotelRepository repository)
{
    private const int Iterations = 210_000;

    public async Task<HotelUser> AuthenticateAsync(string username, string password, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrEmpty(password))
            throw new ArgumentException("Nhập tên đăng nhập và mật khẩu.");
        var user = await repository.FindUserByUsernameAsync(username.Trim(), ct);
        if (user is null || !user.IsActive || !VerifyPassword(password, user.PasswordSalt, user.PasswordHash))
            throw new InvalidOperationException("Tên đăng nhập hoặc mật khẩu không đúng.");
        return user;
    }

    private static bool VerifyPassword(string password, string saltText, string hashText)
    {
        try
        {
            var salt = Convert.FromBase64String(saltText);
            var expected = Convert.FromBase64String(hashText);
            var actual = System.Security.Cryptography.Rfc2898DeriveBytes.Pbkdf2(
                password, salt, Iterations, System.Security.Cryptography.HashAlgorithmName.SHA256, expected.Length);
            return System.Security.Cryptography.CryptographicOperations.FixedTimeEquals(actual, expected);
        }
        catch (FormatException) { return false; }
    }
}

public sealed class CatalogService(IHotelRepository repository)
{
    public Task<IReadOnlyList<RoomType>> GetRoomTypesAsync(CancellationToken ct = default) => repository.GetRoomTypesAsync(ct);

    public async Task UpdateRoomTypePriceAsync(int id, decimal basePrice, CancellationToken ct = default)
    {
        if (basePrice < 0) throw new ArgumentException("Giá phòng không được âm.");
        await repository.UpdateRoomTypePriceAsync(id, basePrice, ct);
    }

    public async Task<int> CreateRoomAsync(CreateRoomRequest request, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.RoomNumber)) throw new ArgumentException("Số phòng không được để trống.");
        if (request.Capacity < 1) throw new ArgumentException("Sức chứa phải lớn hơn 0.");
        return await repository.CreateRoomAsync(request with { RoomNumber = request.RoomNumber.Trim() }, ct);
    }

    public Task SetRoomStatusAsync(int id, RoomStatus status, CancellationToken ct = default) => repository.SetRoomStatusAsync(id, status, ct);

    public async Task<int> SaveServiceItemAsync(SaveServiceItemRequest request, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.Name)) throw new ArgumentException("Tên dịch vụ không được để trống.");
        if (request.CurrentPrice < 0) throw new ArgumentException("Giá dịch vụ không được âm.");
        return await repository.SaveServiceItemAsync(request with { Name = request.Name.Trim() }, ct);
    }
}

public sealed class RoomService(IHotelRepository repository)
{
    public Task<IReadOnlyList<Room>> GetAllAsync(CancellationToken ct = default) => repository.GetRoomsAsync(ct);
    public Task<IReadOnlyList<Room>> FindAvailableAsync(DateOnly from, DateOnly to, int guests, CancellationToken ct = default)
    {
        if (from < DateOnly.FromDateTime(DateTime.Today)) throw new ArgumentException("Ngày nhận phòng không được ở trong quá khứ.");
        if (to <= from) throw new ArgumentException("Ngày trả phòng phải sau ngày nhận phòng.");
        if (guests <= 0) throw new ArgumentException("Số khách phải lớn hơn 0.");
        return repository.GetAvailableRoomsAsync(from, to, guests, ct);
    }
}

public sealed class GuestService(IHotelRepository repository)
{
    public Task<IReadOnlyList<Guest>> GetAllAsync(CancellationToken ct = default) => repository.GetGuestsAsync(ct);
    public async Task<int> SaveAsync(string name, string phone, string? email, string? identity, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("Họ tên khách không được để trống.");
        if (string.IsNullOrWhiteSpace(phone)) throw new ArgumentException("Số điện thoại không được để trống.");
        return await repository.SaveGuestAsync(new Guest(0, name.Trim(), phone.Trim(), email?.Trim(), identity?.Trim()), ct);
    }
}

public sealed class ReservationService(IHotelRepository repository)
{
    public Task<IReadOnlyList<Reservation>> GetAllAsync(CancellationToken ct = default) => repository.GetReservationsAsync(ct);

    public async Task<int> CreateAsync(CreateReservationRequest request, CancellationToken ct = default)
    {
        if (request.GuestId <= 0) throw new ArgumentException("Vui lòng chọn khách hàng.");
        if (request.RoomId <= 0) throw new ArgumentException("Vui lòng chọn phòng.");
        if (request.CheckInDate < DateOnly.FromDateTime(DateTime.Today)) throw new ArgumentException("Ngày nhận phòng không được ở trong quá khứ.");
        if (request.CheckOutDate <= request.CheckInDate) throw new ArgumentException("Ngày trả phòng phải sau ngày nhận phòng.");
        if (request.GuestCount < 1) throw new ArgumentException("Số khách phải lớn hơn 0.");
        var room = await repository.GetRoomAsync(request.RoomId, ct) ?? throw new InvalidOperationException("Không tìm thấy phòng.");
        if (room.Status != RoomStatus.Available) throw new InvalidOperationException("Phòng không ở trạng thái sẵn sàng.");
        if (request.GuestCount > room.Capacity) throw new InvalidOperationException("Số khách vượt sức chứa phòng.");
        if (await repository.HasReservationConflictAsync(request.RoomId, request.CheckInDate, request.CheckOutDate, ct))
            throw new InvalidOperationException("Phòng đã được đặt trong khoảng ngày này.");
        return await repository.InsertReservationAsync(request, room.BasePrice, ct);
    }

    public async Task CancelAsync(int id, CancellationToken ct = default)
    {
        var reservation = await repository.GetReservationAsync(id, ct) ?? throw new InvalidOperationException("Không tìm thấy đặt phòng.");
        await repository.UpdateReservationStatusAsync(id, ReservationStatus.Cancelled, ReservationStatus.Confirmed, ct);
    }
}

public sealed class CheckInOutProcessor(IHotelRepository repository)
{
    public async Task CheckInAsync(int id, CancellationToken ct = default)
    {
        var reservation = await repository.GetReservationAsync(id, ct) ?? throw new InvalidOperationException("Không tìm thấy đặt phòng.");
        var today = DateOnly.FromDateTime(DateTime.Today);
        if (today < reservation.CheckInDate) throw new InvalidOperationException("Chưa đến ngày nhận phòng đã đặt.");
        if (today >= reservation.CheckOutDate) throw new InvalidOperationException("Thời gian đặt phòng đã kết thúc.");
        await repository.CheckInReservationAsync(id, ct);
    }

    public async Task<Invoice> CheckOutAsync(int id, CancellationToken ct = default)
    {
        var reservation = await repository.GetReservationAsync(id, ct) ?? throw new InvalidOperationException("Không tìm thấy đặt phòng.");
        if (reservation.Status != ReservationStatus.CheckedIn) throw new InvalidOperationException("Chỉ có thể trả phòng cho khách đang lưu trú.");
        return await repository.CompleteCheckOutAsync(reservation, ct);
    }
}

public sealed class RoomServiceOrderService(IHotelRepository repository)
{
    public Task<IReadOnlyList<ServiceItem>> GetItemsAsync(CancellationToken ct = default) => repository.GetServiceItemsAsync(ct);
    public Task<IReadOnlyList<ServiceItem>> GetAllItemsAsync(CancellationToken ct = default) => repository.GetAllServiceItemsAsync(ct);
    public Task<IReadOnlyList<RoomServiceOrder>> GetOrdersAsync(int reservationId, CancellationToken ct = default) => repository.GetServiceOrdersAsync(reservationId, ct);
    public async Task AddAsync(int reservationId, int serviceItemId, int quantity, CancellationToken ct = default)
    {
        if (quantity <= 0) throw new ArgumentException("Số lượng phải lớn hơn 0.");
        var reservation = await repository.GetReservationAsync(reservationId, ct) ?? throw new InvalidOperationException("Không tìm thấy đặt phòng.");
        if (reservation.Status != ReservationStatus.CheckedIn) throw new InvalidOperationException("Chỉ ghi dịch vụ cho khách đang lưu trú.");
        await repository.AddServiceOrderAsync(reservationId, serviceItemId, quantity, ct);
    }
}

public sealed class InvoiceHistoryService(IHotelRepository repository)
{
    public Task<IReadOnlyList<InvoiceHistoryItem>> GetAllAsync(CancellationToken ct = default) => repository.GetInvoiceHistoryAsync(ct);
}
