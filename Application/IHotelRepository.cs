using HotelManagement.Domain;

namespace HotelManagement.Application;

public interface IHotelRepository
{
    Task<HotelUser?> FindUserByUsernameAsync(string username, CancellationToken ct = default);
    Task<IReadOnlyList<Room>> GetRoomsAsync(CancellationToken ct = default);
    Task<IReadOnlyList<RoomType>> GetRoomTypesAsync(CancellationToken ct = default);
    Task UpdateRoomTypePriceAsync(int id, decimal basePrice, CancellationToken ct = default);
    Task<int> CreateRoomAsync(CreateRoomRequest request, CancellationToken ct = default);
    Task SetRoomStatusAsync(int id, RoomStatus status, CancellationToken ct = default);
    Task<IReadOnlyList<Room>> GetAvailableRoomsAsync(DateOnly from, DateOnly to, int guestCount, CancellationToken ct = default);
    Task<Room?> GetRoomAsync(int id, CancellationToken ct = default);
    Task<IReadOnlyList<Guest>> GetGuestsAsync(CancellationToken ct = default);
    Task<int> SaveGuestAsync(Guest guest, CancellationToken ct = default);
    Task<IReadOnlyList<Reservation>> GetReservationsAsync(CancellationToken ct = default);
    Task<Reservation?> GetReservationAsync(int id, CancellationToken ct = default);
    Task<bool> HasReservationConflictAsync(int roomId, DateOnly from, DateOnly to, CancellationToken ct = default);
    Task<int> InsertReservationAsync(CreateReservationRequest request, decimal roomPrice, CancellationToken ct = default);
    Task UpdateReservationStatusAsync(int id, ReservationStatus status, ReservationStatus expected, CancellationToken ct = default);
    Task CheckInReservationAsync(int id, CancellationToken ct = default);
    Task<IReadOnlyList<ServiceItem>> GetServiceItemsAsync(CancellationToken ct = default);
    Task<IReadOnlyList<ServiceItem>> GetAllServiceItemsAsync(CancellationToken ct = default);
    Task<int> SaveServiceItemAsync(SaveServiceItemRequest request, CancellationToken ct = default);
    Task AddServiceOrderAsync(int reservationId, int serviceItemId, int quantity, CancellationToken ct = default);
    Task<IReadOnlyList<RoomServiceOrder>> GetServiceOrdersAsync(int reservationId, CancellationToken ct = default);
    Task<Invoice> CompleteCheckOutAsync(Reservation reservation, CancellationToken ct = default);
    Task<IReadOnlyList<InvoiceHistoryItem>> GetInvoiceHistoryAsync(CancellationToken ct = default);
}
