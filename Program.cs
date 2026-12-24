using HotelManagement.Application;
using HotelManagement.Infrastructure;
using HotelManagement.Presentation;

namespace HotelManagement;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        var connectionString = Environment.GetEnvironmentVariable("HOTEL_DB")
            ?? "Server=localhost;Port=3306;Database=hotel_management;User ID=root;Password=;CharSet=utf8mb4;";
        var repository = new MySqlHotelRepository(connectionString);
        var roomService = new RoomService(repository);
        var guestService = new GuestService(repository);
        var reservationService = new ReservationService(repository);
        var processor = new CheckInOutProcessor(repository);
        var serviceOrder = new RoomServiceOrderService(repository);
        System.Windows.Forms.Application.Run(new MainForm(roomService, guestService, reservationService, processor, serviceOrder));
    }
}
