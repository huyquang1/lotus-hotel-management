namespace HotelManagement.Domain;

public enum RoomStatus { Available, Maintenance, Inactive }
public enum ReservationStatus { Confirmed, CheckedIn, CheckedOut, Cancelled }
public enum UserRole { Receptionist, Manager }

public sealed record RoomType(int Id, string Name, decimal BasePrice, string? Description);
public sealed record HotelUser(int Id, string Username, string DisplayName, string Role, string PasswordSalt, string PasswordHash, bool IsActive);
public sealed record CreateRoomRequest(string RoomNumber, int RoomTypeId, int Capacity);
public sealed record SaveServiceItemRequest(int Id, string Name, decimal CurrentPrice, bool IsActive);
public sealed record Room(int Id, string RoomNumber, int RoomTypeId, string RoomTypeName, int Capacity, RoomStatus Status, decimal BasePrice, bool IsOccupied = false, bool IsReservedToday = false);
public sealed record Guest(int Id, string FullName, string Phone, string? Email, string? IdentityNumber);
public sealed record ServiceItem(int Id, string Name, decimal CurrentPrice, bool IsActive);
public sealed record RoomServiceOrder(int Id, int ReservationId, int ServiceItemId, string ServiceName, int Quantity, decimal UnitPrice, DateTime OrderedAt)
{
    public decimal Subtotal => Quantity * UnitPrice;
}
public sealed record Invoice(int Id, int ReservationId, decimal RoomTotal, decimal ServiceTotal, decimal GrandTotal, DateTime IssuedAt);
public sealed record InvoiceHistoryItem(int Id, int ReservationId, string GuestName, string RoomNumber, DateOnly CheckInDate, DateOnly CheckOutDate, decimal RoomTotal, decimal ServiceTotal, decimal GrandTotal, DateTime IssuedAt);

public sealed class Reservation
{
    public int Id { get; init; }
    public int GuestId { get; init; }
    public string GuestName { get; init; } = "";
    public int RoomId { get; init; }
    public string RoomNumber { get; init; } = "";
    public DateOnly CheckInDate { get; init; }
    public DateOnly CheckOutDate { get; init; }
    public int GuestCount { get; init; }
    public decimal RoomPricePerNight { get; init; }
    public ReservationStatus Status { get; init; }
    public int Nights => CheckOutDate.DayNumber - CheckInDate.DayNumber;
    public decimal RoomTotal => Nights * RoomPricePerNight;
}

public sealed record CreateReservationRequest(int GuestId, int RoomId, DateOnly CheckInDate, DateOnly CheckOutDate, int GuestCount);
