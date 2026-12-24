using HotelManagement.Application;
using HotelManagement.Domain;
using MySqlConnector;

namespace HotelManagement.Infrastructure;

public sealed class MySqlHotelRepository(string connectionString) : IHotelRepository
{
    private MySqlConnection OpenConnection() => new(connectionString);
    private static string RoomStatusText(RoomStatus status) => status switch { RoomStatus.Available => "Available", RoomStatus.Maintenance => "Maintenance", _ => "Inactive" };
    private static RoomStatus ParseRoomStatus(string value) => Enum.Parse<RoomStatus>(value, true);
    private static ReservationStatus ParseReservationStatus(string value) => Enum.Parse<ReservationStatus>(value, true);

    private static Room ReadRoom(MySqlDataReader r) => new(r.GetInt32("id"), r.GetString("room_number"), r.GetInt32("room_type_id"), r.GetString("type_name"), r.GetInt32("capacity"), ParseRoomStatus(r.GetString("status")), r.GetDecimal("base_price"), r.GetBoolean("is_occupied"), r.GetBoolean("is_reserved_today"));
    private static Reservation ReadReservation(MySqlDataReader r) => new()
    {
        Id = r.GetInt32("id"), GuestId = r.GetInt32("guest_id"), GuestName = r.GetString("guest_name"),
        RoomId = r.GetInt32("room_id"), RoomNumber = r.GetString("room_number"),
        CheckInDate = DateOnly.FromDateTime(r.GetDateTime("check_in_date")), CheckOutDate = DateOnly.FromDateTime(r.GetDateTime("check_out_date")),
        GuestCount = r.GetInt32("guest_count"), RoomPricePerNight = r.GetDecimal("room_price_per_night"), Status = ParseReservationStatus(r.GetString("status"))
    };
    private const string RoomSelect = "SELECT r.id,r.room_number,r.room_type_id,t.name AS type_name,r.capacity,r.status,t.base_price,EXISTS(SELECT 1 FROM reservations active_stay WHERE active_stay.room_id=r.id AND active_stay.status='CheckedIn') AS is_occupied,EXISTS(SELECT 1 FROM reservations todays_hold WHERE todays_hold.room_id=r.id AND todays_hold.status='Confirmed' AND todays_hold.check_in_date<=CURRENT_DATE AND CURRENT_DATE<todays_hold.check_out_date) AS is_reserved_today FROM rooms r JOIN room_types t ON t.id=r.room_type_id";
    private const string ReservationSelect = "SELECT b.id,b.guest_id,g.full_name AS guest_name,b.room_id,r.room_number,b.check_in_date,b.check_out_date,b.guest_count,b.room_price_per_night,b.status FROM reservations b JOIN guests g ON g.id=b.guest_id JOIN rooms r ON r.id=b.room_id";

    public async Task<HotelUser?> FindUserByUsernameAsync(string username, CancellationToken ct = default)
    {
        await using var c = OpenConnection(); await c.OpenAsync(ct);
        await using var cmd = new MySqlCommand("SELECT id,username,display_name,role,password_salt,password_hash,is_active FROM users WHERE username=@username LIMIT 1", c);
        cmd.Parameters.AddWithValue("@username", username);
        await using var rd = await cmd.ExecuteReaderAsync(ct);
        return await rd.ReadAsync(ct) ? new HotelUser(rd.GetInt32("id"), rd.GetString("username"), rd.GetString("display_name"), rd.GetString("role"), rd.GetString("password_salt"), rd.GetString("password_hash"), rd.GetBoolean("is_active")) : null;
    }

    public async Task<IReadOnlyList<RoomType>> GetRoomTypesAsync(CancellationToken ct = default)
    {
        await using var c = OpenConnection(); await c.OpenAsync(ct);
        await using var cmd = new MySqlCommand("SELECT id,name,base_price,description FROM room_types ORDER BY base_price", c);
        await using var rd = await cmd.ExecuteReaderAsync(ct); var list = new List<RoomType>();
        while (await rd.ReadAsync(ct)) list.Add(new RoomType(rd.GetInt32("id"), rd.GetString("name"), rd.GetDecimal("base_price"), rd.IsDBNull(rd.GetOrdinal("description")) ? null : rd.GetString("description")));
        return list;
    }

    public async Task UpdateRoomTypePriceAsync(int id, decimal basePrice, CancellationToken ct = default)
    {
        await using var c = OpenConnection(); await c.OpenAsync(ct);
        await using var cmd = new MySqlCommand("UPDATE room_types SET base_price=@price WHERE id=@id", c);
        cmd.Parameters.AddWithValue("@price", basePrice); cmd.Parameters.AddWithValue("@id", id);
        if (await cmd.ExecuteNonQueryAsync(ct) == 0)
        {
            await using var exists = new MySqlCommand("SELECT EXISTS(SELECT 1 FROM room_types WHERE id=@id)", c);
            exists.Parameters.AddWithValue("@id", id);
            if (Convert.ToInt32(await exists.ExecuteScalarAsync(ct)) == 0) throw new InvalidOperationException("Không tìm thấy hạng phòng.");
        }
    }

    public async Task<int> CreateRoomAsync(CreateRoomRequest request, CancellationToken ct = default)
    {
        await using var c = OpenConnection(); await c.OpenAsync(ct);
        await using var cmd = new MySqlCommand("INSERT INTO rooms(room_number,room_type_id,capacity,status) VALUES(@number,@type,@capacity,'Available'); SELECT LAST_INSERT_ID();", c);
        cmd.Parameters.AddWithValue("@number", request.RoomNumber); cmd.Parameters.AddWithValue("@type", request.RoomTypeId); cmd.Parameters.AddWithValue("@capacity", request.Capacity);
        return Convert.ToInt32(await cmd.ExecuteScalarAsync(ct));
    }

    public async Task SetRoomStatusAsync(int id, RoomStatus status, CancellationToken ct = default)
    {
        await using var c = OpenConnection(); await c.OpenAsync(ct);
        await using var cmd = new MySqlCommand("UPDATE rooms SET status=@status WHERE id=@id", c);
        cmd.Parameters.AddWithValue("@status", RoomStatusText(status)); cmd.Parameters.AddWithValue("@id", id);
        if (await cmd.ExecuteNonQueryAsync(ct) == 0)
        {
            await using var exists = new MySqlCommand("SELECT EXISTS(SELECT 1 FROM rooms WHERE id=@id)", c);
            exists.Parameters.AddWithValue("@id", id);
            if (Convert.ToInt32(await exists.ExecuteScalarAsync(ct)) == 0) throw new InvalidOperationException("Không tìm thấy phòng.");
        }
    }

    public async Task<IReadOnlyList<Room>> GetRoomsAsync(CancellationToken ct = default)
    {
        await using var c = OpenConnection(); await c.OpenAsync(ct);
        await using var cmd = new MySqlCommand(RoomSelect + " ORDER BY r.room_number", c);
        await using var rd = await cmd.ExecuteReaderAsync(ct); var list = new List<Room>();
        while (await rd.ReadAsync(ct)) list.Add(ReadRoom(rd)); return list;
    }

    public async Task<IReadOnlyList<Room>> GetAvailableRoomsAsync(DateOnly from, DateOnly to, int guestCount, CancellationToken ct = default)
    {
        await using var c = OpenConnection(); await c.OpenAsync(ct);
        await using var cmd = new MySqlCommand(RoomSelect + " WHERE r.status=@available AND r.capacity>=@guests AND NOT EXISTS (SELECT 1 FROM reservations b WHERE b.room_id=r.id AND b.status IN ('Confirmed','CheckedIn') AND b.check_in_date<@to AND @from<b.check_out_date) ORDER BY r.room_number", c);
        cmd.Parameters.AddWithValue("@available", RoomStatusText(RoomStatus.Available)); cmd.Parameters.AddWithValue("@guests", guestCount);
        cmd.Parameters.AddWithValue("@from", from.ToDateTime(TimeOnly.MinValue)); cmd.Parameters.AddWithValue("@to", to.ToDateTime(TimeOnly.MinValue));
        await using var rd = await cmd.ExecuteReaderAsync(ct); var list = new List<Room>(); while (await rd.ReadAsync(ct)) list.Add(ReadRoom(rd)); return list;
    }

    public async Task<Room?> GetRoomAsync(int id, CancellationToken ct = default)
    {
        await using var c = OpenConnection(); await c.OpenAsync(ct); await using var cmd = new MySqlCommand(RoomSelect + " WHERE r.id=@id", c); cmd.Parameters.AddWithValue("@id", id);
        await using var rd = await cmd.ExecuteReaderAsync(ct); return await rd.ReadAsync(ct) ? ReadRoom(rd) : null;
    }

    public async Task<IReadOnlyList<Guest>> GetGuestsAsync(CancellationToken ct = default)
    {
        await using var c = OpenConnection(); await c.OpenAsync(ct); await using var cmd = new MySqlCommand("SELECT id,full_name,phone,email,identity_number FROM guests ORDER BY full_name", c);
        await using var rd = await cmd.ExecuteReaderAsync(ct); var list = new List<Guest>();
        while (await rd.ReadAsync(ct)) list.Add(new Guest(rd.GetInt32("id"), rd.GetString("full_name"), rd.GetString("phone"), rd.IsDBNull(rd.GetOrdinal("email")) ? null : rd.GetString("email"), rd.IsDBNull(rd.GetOrdinal("identity_number")) ? null : rd.GetString("identity_number")));
        return list;
    }

    public async Task<int> SaveGuestAsync(Guest guest, CancellationToken ct = default)
    {
        await using var c = OpenConnection(); await c.OpenAsync(ct); await using var cmd = new MySqlCommand("INSERT INTO guests(full_name,phone,email,identity_number) VALUES(@name,@phone,@email,@identity); SELECT LAST_INSERT_ID();", c);
        cmd.Parameters.AddWithValue("@name", guest.FullName); cmd.Parameters.AddWithValue("@phone", guest.Phone); cmd.Parameters.AddWithValue("@email", (object?)guest.Email ?? DBNull.Value); cmd.Parameters.AddWithValue("@identity", (object?)guest.IdentityNumber ?? DBNull.Value);
        return Convert.ToInt32(await cmd.ExecuteScalarAsync(ct));
    }

    public async Task<IReadOnlyList<Reservation>> GetReservationsAsync(CancellationToken ct = default)
    {
        await using var c = OpenConnection(); await c.OpenAsync(ct); await using var cmd = new MySqlCommand(ReservationSelect + " ORDER BY b.created_at DESC", c);
        await using var rd = await cmd.ExecuteReaderAsync(ct); var list = new List<Reservation>(); while (await rd.ReadAsync(ct)) list.Add(ReadReservation(rd)); return list;
    }

    public async Task<Reservation?> GetReservationAsync(int id, CancellationToken ct = default)
    {
        await using var c = OpenConnection(); await c.OpenAsync(ct); await using var cmd = new MySqlCommand(ReservationSelect + " WHERE b.id=@id", c); cmd.Parameters.AddWithValue("@id", id);
        await using var rd = await cmd.ExecuteReaderAsync(ct); return await rd.ReadAsync(ct) ? ReadReservation(rd) : null;
    }

    public async Task<bool> HasReservationConflictAsync(int roomId, DateOnly from, DateOnly to, CancellationToken ct = default)
    {
        await using var c = OpenConnection(); await c.OpenAsync(ct); await using var cmd = new MySqlCommand("SELECT EXISTS(SELECT 1 FROM reservations WHERE room_id=@room AND status IN ('Confirmed','CheckedIn') AND check_in_date<@to AND @from<check_out_date)", c);
        cmd.Parameters.AddWithValue("@room", roomId); cmd.Parameters.AddWithValue("@from", from.ToDateTime(TimeOnly.MinValue)); cmd.Parameters.AddWithValue("@to", to.ToDateTime(TimeOnly.MinValue));
        return Convert.ToInt32(await cmd.ExecuteScalarAsync(ct)) == 1;
    }

    public async Task<int> InsertReservationAsync(CreateReservationRequest request, decimal roomPrice, CancellationToken ct = default)
    {
        await using var c = OpenConnection(); await c.OpenAsync(ct); await using var tx = await c.BeginTransactionAsync(ct);
        try
        {
            // Lock phòng và kiểm tra xung đột trong transaction để tránh hai lễ tân đặt đồng thời.
            await using (var lockCmd = new MySqlCommand("SELECT id FROM rooms WHERE id=@id AND status='Available' FOR UPDATE", c, tx))
            {
                lockCmd.Parameters.AddWithValue("@id", request.RoomId);
                if (await lockCmd.ExecuteScalarAsync(ct) is null) throw new InvalidOperationException("Phòng không tồn tại hoặc không sẵn sàng.");
            }
            await using (var conflict = new MySqlCommand("SELECT EXISTS(SELECT 1 FROM reservations WHERE room_id=@room AND status IN ('Confirmed','CheckedIn') AND check_in_date<@to AND @from<check_out_date)", c, tx))
            {
                conflict.Parameters.AddWithValue("@room", request.RoomId); conflict.Parameters.AddWithValue("@from", request.CheckInDate.ToDateTime(TimeOnly.MinValue)); conflict.Parameters.AddWithValue("@to", request.CheckOutDate.ToDateTime(TimeOnly.MinValue));
                if (Convert.ToInt32(await conflict.ExecuteScalarAsync(ct)) == 1) throw new InvalidOperationException("Phòng vừa được đặt trong khoảng ngày này.");
            }
            await using var cmd = new MySqlCommand("INSERT INTO reservations(guest_id,room_id,check_in_date,check_out_date,guest_count,room_price_per_night,status) VALUES(@guest,@room,@from,@to,@count,@price,'Confirmed'); SELECT LAST_INSERT_ID();", c, tx);
            cmd.Parameters.AddWithValue("@guest", request.GuestId); cmd.Parameters.AddWithValue("@room", request.RoomId); cmd.Parameters.AddWithValue("@from", request.CheckInDate.ToDateTime(TimeOnly.MinValue)); cmd.Parameters.AddWithValue("@to", request.CheckOutDate.ToDateTime(TimeOnly.MinValue)); cmd.Parameters.AddWithValue("@count", request.GuestCount); cmd.Parameters.AddWithValue("@price", roomPrice);
            var id = Convert.ToInt32(await cmd.ExecuteScalarAsync(ct)); await tx.CommitAsync(ct); return id;
        }
        catch { await tx.RollbackAsync(ct); throw; }
    }

    public async Task UpdateReservationStatusAsync(int id, ReservationStatus status, ReservationStatus expected, CancellationToken ct = default)
    {
        await using var c = OpenConnection(); await c.OpenAsync(ct); await using var cmd = new MySqlCommand("UPDATE reservations SET status=@next WHERE id=@id AND status=@expected", c);
        cmd.Parameters.AddWithValue("@next", status.ToString()); cmd.Parameters.AddWithValue("@expected", expected.ToString()); cmd.Parameters.AddWithValue("@id", id);
        if (await cmd.ExecuteNonQueryAsync(ct) != 1) throw new InvalidOperationException($"Không thể chuyển trạng thái từ {expected} sang {status}.");
    }

    public async Task CheckInReservationAsync(int id, CancellationToken ct = default)
    {
        await using var c = OpenConnection(); await c.OpenAsync(ct); await using var tx = await c.BeginTransactionAsync(ct);
        try
        {
            int roomId;
            await using (var reservation = new MySqlCommand("SELECT room_id FROM reservations WHERE id=@id AND status='Confirmed' FOR UPDATE", c, tx))
            {
                reservation.Parameters.AddWithValue("@id", id);
                var value = await reservation.ExecuteScalarAsync(ct);
                if (value is null) throw new InvalidOperationException("Đặt phòng không còn ở trạng thái đã xác nhận.");
                roomId = Convert.ToInt32(value);
            }

            await using (var roomLock = new MySqlCommand("SELECT id FROM rooms WHERE id=@room FOR UPDATE", c, tx))
            {
                roomLock.Parameters.AddWithValue("@room", roomId);
                if (await roomLock.ExecuteScalarAsync(ct) is null) throw new InvalidOperationException("Không tìm thấy phòng.");
            }

            await using (var occupied = new MySqlCommand("SELECT EXISTS(SELECT 1 FROM reservations other JOIN reservations current_stay ON current_stay.id=@id WHERE other.room_id=@room AND other.id<>@id AND other.status IN ('Confirmed','CheckedIn') AND other.check_in_date<current_stay.check_out_date AND current_stay.check_in_date<other.check_out_date)", c, tx))
            {
                occupied.Parameters.AddWithValue("@room", roomId); occupied.Parameters.AddWithValue("@id", id);
                if (Convert.ToInt32(await occupied.ExecuteScalarAsync(ct)) == 1)
                    throw new InvalidOperationException("Phòng đã có lượt khách khác trong khoảng thời gian này. Mỗi phòng chỉ phục vụ một lượt đặt phòng tại một thời điểm.");
            }

            await using var update = new MySqlCommand("UPDATE reservations SET status='CheckedIn' WHERE id=@id AND status='Confirmed'", c, tx);
            update.Parameters.AddWithValue("@id", id);
            if (await update.ExecuteNonQueryAsync(ct) != 1) throw new InvalidOperationException("Đặt phòng vừa được xử lý bởi người dùng khác.");
            await tx.CommitAsync(ct);
        }
        catch { await tx.RollbackAsync(ct); throw; }
    }

    public Task<IReadOnlyList<ServiceItem>> GetServiceItemsAsync(CancellationToken ct = default) => ReadServiceItemsAsync(false, ct);
    public Task<IReadOnlyList<ServiceItem>> GetAllServiceItemsAsync(CancellationToken ct = default) => ReadServiceItemsAsync(true, ct);

    private async Task<IReadOnlyList<ServiceItem>> ReadServiceItemsAsync(bool includeInactive, CancellationToken ct)
    {
        await using var c = OpenConnection(); await c.OpenAsync(ct); await using var cmd = new MySqlCommand("SELECT id,name,current_price,is_active FROM service_items" + (includeInactive ? "" : " WHERE is_active=1") + " ORDER BY name", c);
        await using var rd = await cmd.ExecuteReaderAsync(ct); var list = new List<ServiceItem>(); while (await rd.ReadAsync(ct)) list.Add(new ServiceItem(rd.GetInt32("id"), rd.GetString("name"), rd.GetDecimal("current_price"), rd.GetBoolean("is_active"))); return list;
    }

    public async Task<int> SaveServiceItemAsync(SaveServiceItemRequest request, CancellationToken ct = default)
    {
        await using var c = OpenConnection(); await c.OpenAsync(ct);
        if (request.Id > 0)
        {
            await using var update = new MySqlCommand("UPDATE service_items SET name=@name,current_price=@price,is_active=@active WHERE id=@id", c);
            update.Parameters.AddWithValue("@name", request.Name); update.Parameters.AddWithValue("@price", request.CurrentPrice); update.Parameters.AddWithValue("@active", request.IsActive); update.Parameters.AddWithValue("@id", request.Id);
            if (await update.ExecuteNonQueryAsync(ct) == 0)
            {
                await using var exists = new MySqlCommand("SELECT EXISTS(SELECT 1 FROM service_items WHERE id=@id)", c);
                exists.Parameters.AddWithValue("@id", request.Id);
                if (Convert.ToInt32(await exists.ExecuteScalarAsync(ct)) == 0) throw new InvalidOperationException("Không tìm thấy dịch vụ cần cập nhật.");
            }
            return request.Id;
        }
        await using var insert = new MySqlCommand("INSERT INTO service_items(name,current_price,is_active) VALUES(@name,@price,@active); SELECT LAST_INSERT_ID();", c);
        insert.Parameters.AddWithValue("@name", request.Name); insert.Parameters.AddWithValue("@price", request.CurrentPrice); insert.Parameters.AddWithValue("@active", request.IsActive);
        return Convert.ToInt32(await insert.ExecuteScalarAsync(ct));
    }

    public async Task AddServiceOrderAsync(int reservationId, int serviceItemId, int quantity, CancellationToken ct = default)
    {
        await using var c = OpenConnection(); await c.OpenAsync(ct); await using var tx = await c.BeginTransactionAsync(ct);
        try
        {
            await using (var check = new MySqlCommand("SELECT status FROM reservations WHERE id=@id FOR UPDATE", c, tx))
            {
                check.Parameters.AddWithValue("@id", reservationId); var status = Convert.ToString(await check.ExecuteScalarAsync(ct));
                if (status != "CheckedIn") throw new InvalidOperationException("Đặt phòng không ở trạng thái đang lưu trú.");
            }
            await using var cmd = new MySqlCommand("INSERT INTO room_service_orders(reservation_id,service_item_id,quantity,unit_price) SELECT @reservation,id,@qty,current_price FROM service_items WHERE id=@item AND is_active=1", c, tx);
            cmd.Parameters.AddWithValue("@reservation", reservationId); cmd.Parameters.AddWithValue("@qty", quantity); cmd.Parameters.AddWithValue("@item", serviceItemId);
            if (await cmd.ExecuteNonQueryAsync(ct) != 1) throw new InvalidOperationException("Dịch vụ không tồn tại hoặc đã ngừng cung cấp.");
            await tx.CommitAsync(ct);
        }
        catch { await tx.RollbackAsync(ct); throw; }
    }

    public async Task<IReadOnlyList<RoomServiceOrder>> GetServiceOrdersAsync(int reservationId, CancellationToken ct = default)
    {
        await using var c = OpenConnection(); await c.OpenAsync(ct); await using var cmd = new MySqlCommand("SELECT o.id,o.reservation_id,o.service_item_id,s.name,o.quantity,o.unit_price,o.ordered_at FROM room_service_orders o JOIN service_items s ON s.id=o.service_item_id WHERE o.reservation_id=@id ORDER BY o.ordered_at", c);
        cmd.Parameters.AddWithValue("@id", reservationId); await using var rd = await cmd.ExecuteReaderAsync(ct); var list = new List<RoomServiceOrder>();
        while (await rd.ReadAsync(ct)) list.Add(new RoomServiceOrder(rd.GetInt32("id"), rd.GetInt32("reservation_id"), rd.GetInt32("service_item_id"), rd.GetString("name"), rd.GetInt32("quantity"), rd.GetDecimal("unit_price"), rd.GetDateTime("ordered_at")));
        return list;
    }

    public async Task<Invoice> CompleteCheckOutAsync(Reservation reservation, CancellationToken ct = default)
    {
        await using var c = OpenConnection(); await c.OpenAsync(ct); await using var tx = await c.BeginTransactionAsync(ct);
        try
        {
            await using (var update = new MySqlCommand("UPDATE reservations SET status='CheckedOut' WHERE id=@id AND status='CheckedIn'", c, tx))
            {
                update.Parameters.AddWithValue("@id", reservation.Id); if (await update.ExecuteNonQueryAsync(ct) != 1) throw new InvalidOperationException("Đặt phòng không còn ở trạng thái đang lưu trú.");
            }
            // Calculate services only after locking/changing the reservation row. This serializes
            // checkout with AddServiceOrderAsync and prevents a service being omitted from the invoice.
            await using var totalCommand = new MySqlCommand("SELECT COALESCE(SUM(quantity * unit_price),0) FROM room_service_orders WHERE reservation_id=@id", c, tx);
            totalCommand.Parameters.AddWithValue("@id", reservation.Id);
            var serviceTotal = Convert.ToDecimal(await totalCommand.ExecuteScalarAsync(ct));
            await using var insert = new MySqlCommand("INSERT INTO invoices(reservation_id,room_total,service_total,grand_total) VALUES(@id,@room,@services,@grand); SELECT LAST_INSERT_ID();", c, tx);
            var roomTotal = reservation.RoomTotal; insert.Parameters.AddWithValue("@id", reservation.Id); insert.Parameters.AddWithValue("@room", roomTotal); insert.Parameters.AddWithValue("@services", serviceTotal); insert.Parameters.AddWithValue("@grand", roomTotal + serviceTotal);
            var id = Convert.ToInt32(await insert.ExecuteScalarAsync(ct)); await tx.CommitAsync(ct); return new Invoice(id, reservation.Id, roomTotal, serviceTotal, roomTotal + serviceTotal, DateTime.Now);
        }
        catch { await tx.RollbackAsync(ct); throw; }
    }

    public async Task<IReadOnlyList<InvoiceHistoryItem>> GetInvoiceHistoryAsync(CancellationToken ct = default)
    {
        await using var c = OpenConnection(); await c.OpenAsync(ct);
        const string sql = "SELECT i.id,i.reservation_id,g.full_name AS guest_name,r.room_number,b.check_in_date,b.check_out_date,i.room_total,i.service_total,i.grand_total,i.issued_at FROM invoices i JOIN reservations b ON b.id=i.reservation_id JOIN guests g ON g.id=b.guest_id JOIN rooms r ON r.id=b.room_id ORDER BY i.issued_at DESC,i.id DESC";
        await using var cmd = new MySqlCommand(sql, c);
        await using var rd = await cmd.ExecuteReaderAsync(ct);
        var invoices = new List<InvoiceHistoryItem>();
        while (await rd.ReadAsync(ct))
        {
            invoices.Add(new InvoiceHistoryItem(
                rd.GetInt32("id"), rd.GetInt32("reservation_id"), rd.GetString("guest_name"), rd.GetString("room_number"),
                DateOnly.FromDateTime(rd.GetDateTime("check_in_date")), DateOnly.FromDateTime(rd.GetDateTime("check_out_date")),
                rd.GetDecimal("room_total"), rd.GetDecimal("service_total"), rd.GetDecimal("grand_total"), rd.GetDateTime("issued_at")));
        }
        return invoices;
    }
}
