using HotelManagement.Application;
using HotelManagement.Domain;

namespace HotelManagement.Presentation;

public sealed class MainForm : Form
{
    private readonly RoomService _rooms;
    private readonly GuestService _guests;
    private readonly ReservationService _reservations;
    private readonly CheckInOutProcessor _processor;
    private readonly RoomServiceOrderService _serviceOrders;
    private readonly DataGridView _roomGrid = Grid();
    private readonly DataGridView _guestGrid = Grid();
    private readonly DataGridView _reservationGrid = Grid();
    private readonly ComboBox _guestPicker = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 210 };
    private readonly ComboBox _roomPicker = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 210 };
    private readonly DateTimePicker _checkIn = new() { Format = DateTimePickerFormat.Short };
    private readonly DateTimePicker _checkOut = new() { Format = DateTimePickerFormat.Short };
    private readonly NumericUpDown _guestCount = new() { Minimum = 1, Maximum = 20, Value = 1, Width = 65 };
    private readonly TextBox _name = new() { Width = 150 };
    private readonly TextBox _phone = new() { Width = 120 };
    private readonly TextBox _email = new() { Width = 150 };
    private readonly TextBox _identity = new() { Width = 120 };

    public MainForm(RoomService rooms, GuestService guests, ReservationService reservations, CheckInOutProcessor processor, RoomServiceOrderService serviceOrders)
    {
        _rooms = rooms; _guests = guests; _reservations = reservations; _processor = processor; _serviceOrders = serviceOrders;
        Text = "Quản lý khách sạn và đặt phòng"; Width = 1180; Height = 760; StartPosition = FormStartPosition.CenterScreen;
        var tabs = new TabControl { Dock = DockStyle.Fill };
        tabs.TabPages.Add(BuildRoomsTab()); tabs.TabPages.Add(BuildGuestsTab()); tabs.TabPages.Add(BuildReservationsTab());
        Controls.Add(tabs);
        Shown += async (_, _) => await ReloadAllAsync();
    }

    private TabPage BuildRoomsTab()
    {
        var page = new TabPage("Phòng"); var panel = new Panel { Dock = DockStyle.Fill };
        var reload = Button("Tải lại", async (_, _) => await LoadRoomsAsync());
        panel.Controls.Add(_roomGrid); panel.Controls.Add(reload); reload.Dock = DockStyle.Top; page.Controls.Add(panel); return page;
    }

    private TabPage BuildGuestsTab()
    {
        var page = new TabPage("Khách hàng"); var layout = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2, ColumnCount = 1 };
        var bar = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, Padding = new Padding(8) };
        bar.Controls.AddRange([Label("Họ tên"), _name, Label("Điện thoại"), _phone, Label("Email"), _email, Label("CCCD/Passport"), _identity,
            Button("Thêm khách", async (_, _) => await AddGuestAsync()), Button("Tải lại", async (_, _) => await LoadGuestsAsync())]);
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize)); layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.Controls.Add(bar, 0, 0); layout.Controls.Add(_guestGrid, 0, 1); page.Controls.Add(layout); return page;
    }

    private TabPage BuildReservationsTab()
    {
        var page = new TabPage("Đặt phòng & lưu trú"); var layout = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2, ColumnCount = 1 };
        var bar = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, Padding = new Padding(8) };
        bar.Controls.AddRange([Label("Khách"), _guestPicker, Label("Phòng"), _roomPicker, Label("Nhận"), _checkIn, Label("Trả"), _checkOut,
            Label("Số khách"), _guestCount, Button("Tạo đặt phòng", async (_, _) => await CreateReservationAsync()),
            Button("Nhận phòng", async (_, _) => await RunReservationActionAsync("nhận phòng", id => _processor.CheckInAsync(id))),
            Button("Trả phòng", async (_, _) => await CheckOutAsync()),
            Button("Hủy đặt", async (_, _) => await RunReservationActionAsync("hủy đặt", id => _reservations.CancelAsync(id))),
            Button("Ghi dịch vụ", async (_, _) => await AddServiceAsync()),
            Button("Tải lại", async (_, _) => await LoadReservationsAsync())]);
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize)); layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.Controls.Add(bar, 0, 0); layout.Controls.Add(_reservationGrid, 0, 1); page.Controls.Add(layout); return page;
    }

    private async Task ReloadAllAsync()
    {
        try { await LoadRoomsAsync(); await LoadGuestsAsync(); await LoadReservationsAsync(); }
        catch (Exception ex) { ShowError(ex); }
    }

    private async Task LoadRoomsAsync()
    {
        var rooms = await _rooms.GetAllAsync(); _roomGrid.DataSource = rooms;
        var selected = _roomPicker.SelectedValue; _roomPicker.DataSource = rooms.Where(x => x.Status == RoomStatus.Available).ToList();
        _roomPicker.DisplayMember = nameof(Room.RoomNumber); _roomPicker.ValueMember = nameof(Room.Id);
        if (selected is int id) _roomPicker.SelectedValue = id;
    }

    private async Task LoadGuestsAsync()
    {
        var guests = await _guests.GetAllAsync(); _guestGrid.DataSource = guests; var selected = _guestPicker.SelectedValue;
        _guestPicker.DataSource = guests.ToList(); _guestPicker.DisplayMember = nameof(Guest.FullName); _guestPicker.ValueMember = nameof(Guest.Id);
        if (selected is int id) _guestPicker.SelectedValue = id;
    }

    private async Task LoadReservationsAsync() => _reservationGrid.DataSource = await _reservations.GetAllAsync();

    private async Task AddGuestAsync()
    {
        await GuardAsync(async () => { await _guests.SaveAsync(_name.Text, _phone.Text, _email.Text, _identity.Text); _name.Clear(); _phone.Clear(); _email.Clear(); _identity.Clear(); await LoadGuestsAsync(); });
    }

    private async Task CreateReservationAsync()
    {
        if (_guestPicker.SelectedValue is not int guestId || _roomPicker.SelectedValue is not int roomId) { MessageBox.Show("Cần có ít nhất một khách và một phòng khả dụng."); return; }
        await GuardAsync(async () =>
        {
            var from = DateOnly.FromDateTime(_checkIn.Value); var to = DateOnly.FromDateTime(_checkOut.Value);
            var id = await _reservations.CreateAsync(new CreateReservationRequest(guestId, roomId, from, to, (int)_guestCount.Value));
            MessageBox.Show($"Đã tạo đặt phòng #{id}.", "Thành công", MessageBoxButtons.OK, MessageBoxIcon.Information);
            await LoadReservationsAsync(); await LoadRoomsAsync();
        });
    }

    private async Task RunReservationActionAsync(string action, Func<int, Task> operation)
    {
        if (!SelectedReservation(out var id)) return;
        await GuardAsync(async () => { await operation(id); MessageBox.Show($"Đã {action} cho đặt phòng #{id}."); await LoadReservationsAsync(); await LoadRoomsAsync(); });
    }

    private async Task CheckOutAsync()
    {
        if (!SelectedReservation(out var id)) return;
        await GuardAsync(async () =>
        {
            var invoice = await _processor.CheckOutAsync(id);
            MessageBox.Show($"Hóa đơn #{invoice.Id}\nTiền phòng: {invoice.RoomTotal:N0}\nDịch vụ: {invoice.ServiceTotal:N0}\nTổng cộng: {invoice.GrandTotal:N0}", "Trả phòng", MessageBoxButtons.OK, MessageBoxIcon.Information);
            await LoadReservationsAsync(); await LoadRoomsAsync();
        });
    }

    private async Task AddServiceAsync()
    {
        if (!SelectedReservation(out var reservationId)) return;
        await GuardAsync(async () =>
        {
            var items = await _serviceOrders.GetItemsAsync(); if (items.Count == 0) { MessageBox.Show("Chưa khai báo dịch vụ trong cơ sở dữ liệu."); return; }
            using var dialog = new ServiceOrderDialog(items);
            if (dialog.ShowDialog(this) != DialogResult.OK || dialog.SelectedItem is null) return;
            await _serviceOrders.AddAsync(reservationId, dialog.SelectedItem.Id, dialog.Quantity);
            var orders = await _serviceOrders.GetOrdersAsync(reservationId);
            MessageBox.Show($"Đã ghi dịch vụ. Tổng dịch vụ hiện tại: {orders.Sum(x => x.Subtotal):N0}");
        });
    }

    private bool SelectedReservation(out int id)
    {
        id = 0; if (_reservationGrid.CurrentRow?.DataBoundItem is not Reservation reservation) { MessageBox.Show("Chọn một đặt phòng trước."); return false; }
        id = reservation.Id; return true;
    }

    private async Task GuardAsync(Func<Task> action)
    {
        try { await action(); } catch (Exception ex) { ShowError(ex); }
    }
    private static void ShowError(Exception ex) => MessageBox.Show(ex.Message, "Không thể hoàn tất thao tác", MessageBoxButtons.OK, MessageBoxIcon.Warning);
    private static DataGridView Grid() => new() { Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, AllowUserToDeleteRows = false, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, SelectionMode = DataGridViewSelectionMode.FullRowSelect, MultiSelect = false };
    private static Label Label(string text) => new() { Text = text, AutoSize = true, Padding = new Padding(0, 8, 0, 0) };
    private static Button Button(string text, EventHandler onClick) { var button = new Button { Text = text, AutoSize = true, Height = 30, Margin = new Padding(4) }; button.Click += onClick; return button; }
}

internal sealed class ServiceOrderDialog : Form
{
    private readonly ComboBox _items = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 250 };
    private readonly NumericUpDown _quantity = new() { Minimum = 1, Maximum = 1000, Value = 1 };
    public ServiceItem? SelectedItem => _items.SelectedItem as ServiceItem;
    public int Quantity => (int)_quantity.Value;

    public ServiceOrderDialog(IReadOnlyList<ServiceItem> items)
    {
        Text = "Ghi nhận dịch vụ"; FormBorderStyle = FormBorderStyle.FixedDialog; StartPosition = FormStartPosition.CenterParent; Width = 440; Height = 170; MaximizeBox = false; MinimizeBox = false;
        var flow = new FlowLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(12) };
        _items.DataSource = items.ToList(); _items.DisplayMember = nameof(ServiceItem.Name);
        var ok = new Button { Text = "Lưu", DialogResult = DialogResult.OK, AutoSize = true }; var cancel = new Button { Text = "Hủy", DialogResult = DialogResult.Cancel, AutoSize = true };
        flow.Controls.AddRange([new Label { Text = "Dịch vụ", AutoSize = true, Padding = new Padding(0, 6, 0, 0) }, _items, new Label { Text = "Số lượng", AutoSize = true, Padding = new Padding(0, 6, 0, 0) }, _quantity, ok, cancel]);
        Controls.Add(flow); AcceptButton = ok; CancelButton = cancel;
    }
}
