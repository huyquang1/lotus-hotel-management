const state = { rooms: [], guests: [], reservations: [], invoices: [], serviceItems: [], roomTypes: [], activeServiceReservation: null, user: null };
const byId = id => document.getElementById(id);
const money = value => new Intl.NumberFormat('vi-VN', { style: 'currency', currency: 'VND', maximumFractionDigits: 0 }).format(Number(value || 0));
const dateText = value => value ? new Intl.DateTimeFormat('vi-VN', { day: '2-digit', month: '2-digit', year: 'numeric' }).format(new Date(`${value}T00:00:00`)) : '—';
const dateTimeText = value => value ? new Intl.DateTimeFormat('vi-VN', { dateStyle: 'short', timeStyle: 'short' }).format(new Date(value)) : '—';
const escapeHtml = value => String(value ?? '').replace(/[&<>"']/g, character => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' })[character]);
const initials = value => String(value || '?').trim().split(/\s+/).slice(-2).map(part => part[0] || '').join('').toUpperCase();
const statusNames = { Available: 'Sẵn sàng', Occupied: 'Đang lưu trú', Reserved: 'Đã đặt hôm nay', Maintenance: 'Bảo trì', Inactive: 'Ngừng hoạt động', Confirmed: 'Đã xác nhận', CheckedIn: 'Đang lưu trú', CheckedOut: 'Đã trả phòng', Cancelled: 'Đã hủy' };
const isLocalHost = ['localhost', '127.0.0.1', '[::1]'].includes(location.hostname);
const isLiveServer = ['5500', '5501'].includes(location.port);
const apiBases = window.HOTEL_API_BASE
  ? [window.HOTEL_API_BASE]
  : isLocalHost && isLiveServer
    ? [`http://${location.hostname}:5099`, `http://${location.hostname}:5000`]
    : [''];

async function api(path, options = {}) {
  const headers = { ...(options.headers || {}) };
  if (options.body && !headers['Content-Type']) headers['Content-Type'] = 'application/json';
  let response;
  let networkError;
  for (const base of apiBases) {
    try {
      response = await fetch(`${base}${path}`, { ...options, headers, credentials: 'include' });
      break;
    } catch (error) {
      networkError = error;
    }
  }
  if (!response) throw networkError || new Error('Không kết nối được API.');
  const data = response.status === 204 ? null : await response.json().catch(() => null);
  if (!response.ok) { const error = new Error(data?.message || data?.detail || data?.title || `Yêu cầu thất bại (${response.status})`); error.status = response.status; throw error; }
  return data;
}

function toast(message, error = false) {
  const element = byId('toast'); element.textContent = message; element.classList.toggle('error', error); element.classList.add('show');
  clearTimeout(toast.timer); toast.timer = setTimeout(() => element.classList.remove('show'), 3300);
}

function badge(status) {
  const safe = escapeHtml(status);
  return `<span class="badge badge-${safe}">${escapeHtml(statusNames[status] || status)}</span>`;
}

function roomDisplayStatus(room) {
  if (room.isOccupied) return 'Occupied';
  if (room.status !== 'Available') return room.status;
  return room.isReservedToday ? 'Reserved' : 'Available';
}

function setConnection(online) {
  const element = document.querySelector('.connection');
  element.classList.toggle('offline', !online);
  byId('connection-label').textContent = online ? 'Đã kết nối' : 'Mất kết nối';
}

async function refreshAll() {
  try {
    const requests = [api('/api/rooms'), api('/api/guests'), api('/api/reservations'), api('/api/invoices'), api('/api/service-items')];
    if (state.user?.role === 'Manager') requests.push(api('/api/manager/room-types'), api('/api/manager/service-items'));
    const result = await Promise.all(requests);
    const [rooms, guests, reservations, invoices, serviceItems, roomTypes, allServiceItems] = result;
    state.rooms = rooms; state.guests = guests; state.reservations = reservations; state.invoices = invoices; state.serviceItems = state.user?.role === 'Manager' ? allServiceItems : serviceItems;
    if (state.user?.role === 'Manager') { state.roomTypes = roomTypes; renderAdmin(); }
    setConnection(true); renderAll();
  } catch (error) {
    if (error.status === 401) { showLogin(); return; }
    setConnection(false); toast(error.message, true);
  }
}

function renderAll() {
  renderStats(); renderRooms(); renderRoomTypes(); renderGuests(); renderReservations(); renderInvoices(); renderRecent(); populateGuestPicker();
}

function renderAdmin() {
  byId('room-type-picker').innerHTML = state.roomTypes.map(type => `<option value="${type.id}">${escapeHtml(type.name)} · ${money(type.basePrice)}/đêm</option>`).join('');
  byId('room-price-type-picker').innerHTML = state.roomTypes.map(type => `<option value="${type.id}">${escapeHtml(type.name)}</option>`).join('');
  const selectedType = state.roomTypes.find(type => type.id === Number(byId('room-price-type-picker').value)) || state.roomTypes[0];
  if (selectedType) byId('room-price-form').elements.basePrice.value = String(selectedType.basePrice);
  byId('admin-room-picker').innerHTML = state.rooms.map(room => `<option value="${room.id}">${escapeHtml(room.roomNumber)} · ${escapeHtml(room.roomTypeName)} (${statusNames[roomDisplayStatus(room)]})</option>`).join('');
  byId('admin-services-table').innerHTML = state.serviceItems.map(item => `<tr><td>${escapeHtml(item.name)}</td><td>${money(item.currentPrice)}</td><td>${item.isActive ? 'Đang cung cấp' : 'Đã ngừng'}</td><td><button class="action-button" data-service-edit="${item.id}">Sửa</button></td></tr>`).join('');
}

function showLogin(message = '') {
  state.user = null;
  byId('app-shell').hidden = true;
  byId('login-screen').hidden = false;
  const error = byId('login-error'); error.textContent = message; error.classList.toggle('hidden', !message);
}

function showApp(user) {
  state.user = user;
  byId('login-screen').hidden = true;
  byId('app-shell').hidden = false;
  byId('user-name').textContent = user.displayName;
  byId('user-role').textContent = user.role === 'Manager' ? 'Quản lý' : 'Lễ tân';
  byId('user-avatar').textContent = initials(user.displayName);
  byId('admin-nav').hidden = user.role !== 'Manager';
}

async function initializeAuth() {
  try { const user = await api('/api/auth/me'); showApp(user); await refreshAll(); }
  catch { showLogin(); }
}

function renderStats() {
  byId('stat-rooms').textContent = state.rooms.length;
  byId('stat-occupied').textContent = state.reservations.filter(item => item.status === 'CheckedIn').length;
  byId('stat-confirmed').textContent = state.reservations.filter(item => item.status === 'Confirmed').length;
  byId('stat-guests').textContent = state.guests.length;
}

function renderRoomTypes() {
  const groups = new Map();
  state.rooms.forEach(room => {
    const group = groups.get(room.roomTypeName) || { name: room.roomTypeName, count: 0, ready: 0, price: Number(room.basePrice), capacity: 0 };
    group.count += 1;
    if (room.status === 'Available' && !room.isOccupied && !room.isReservedToday) group.ready += 1;
    group.price = Math.min(group.price, Number(room.basePrice));
    group.capacity = Math.max(group.capacity, Number(room.capacity));
    groups.set(room.roomTypeName, group);
  });
  const grades = [...groups.values()].sort((a, b) => a.price - b.price);
  const accents = ['grade-standard', 'grade-deluxe', 'grade-suite'];
  byId('room-types-grid').innerHTML = grades.map((grade, index) => `<article class="room-grade-card ${accents[index % accents.length]}">
    <div class="grade-top"><span class="grade-monogram">${escapeHtml(grade.name.slice(0, 1))}</span><span class="grade-availability">${grade.ready} phòng sẵn sàng</span></div>
    <div class="grade-name">${escapeHtml(grade.name)}</div><div class="grade-bottom"><span>Tối đa ${grade.capacity} khách</span><b>${money(grade.price)} <small>/ đêm</small></b></div>
    <div class="grade-track"><i style="width:${grade.count ? Math.max(8, grade.ready / grade.count * 100) : 0}%"></i></div>
  </article>`).join('') || '<div class="grade-empty">Chưa có loại phòng trong hệ thống.</div>';
}

function renderRooms() {
  const query = (byId('room-search')?.value || '').trim().toLowerCase();
  const rows = state.rooms.filter(room => room.roomNumber.toLowerCase().includes(query));
  byId('room-count').textContent = `${rows.length} phòng được cấu hình trong hệ thống`;
  byId('rooms-table').innerHTML = rows.map(room => `<tr>
    <td><span class="room-number">${escapeHtml(room.roomNumber)}</span></td>
    <td>${escapeHtml(room.roomTypeName)}</td><td>${room.capacity} khách</td>
    <td>${money(room.basePrice)}</td><td>${badge(roomDisplayStatus(room))}</td></tr>`).join('');
  byId('rooms-empty').classList.toggle('hidden', rows.length > 0);
}

function renderGuests() {
  const query = (byId('guest-search')?.value || '').trim().toLowerCase();
  const rows = state.guests.filter(guest => `${guest.fullName} ${guest.phone} ${guest.email || ''}`.toLowerCase().includes(query));
  byId('guest-count').textContent = `${rows.length} hồ sơ khách hàng`;
  byId('guests-table').innerHTML = rows.map(guest => `<tr>
    <td><div class="guest-cell"><span class="mini-avatar">${escapeHtml(initials(guest.fullName))}</span><span class="guest-name">${escapeHtml(guest.fullName)}</span></div></td>
    <td>${escapeHtml(guest.phone)}</td><td>${escapeHtml(guest.email || '—')}</td><td>${escapeHtml(guest.identityNumber || '—')}</td></tr>`).join('');
  byId('guests-empty').classList.toggle('hidden', rows.length > 0);
}

function reservationActions(item) {
  if (item.status === 'Confirmed') return `<button class="action-button" data-action="check-in" data-id="${item.id}">Nhận phòng</button><button class="action-button danger" data-action="cancel" data-id="${item.id}">Hủy</button>`;
  if (item.status === 'CheckedIn') return `<button class="action-button" data-action="service" data-id="${item.id}">+ Dịch vụ</button><button class="action-button" data-action="check-out" data-id="${item.id}">Trả phòng</button>`;
  return '<span class="sub-cell">Không có thao tác</span>';
}

function reservationRow(item, compact = false) {
  const common = `<div class="guest-cell"><span class="mini-avatar">${escapeHtml(initials(item.guestName))}</span><span class="guest-name">${escapeHtml(item.guestName)}</span></div>`;
  if (compact) return `<tr><td>${common}</td><td><span class="room-number">${escapeHtml(item.roomNumber)}</span></td><td>${dateText(item.checkInDate)}<span class="sub-cell">đến ${dateText(item.checkOutDate)}</span></td><td>${badge(item.status)}</td></tr>`;
  return `<tr><td><span class="room-number">#${item.id}</span></td><td>${common}</td><td>${escapeHtml(item.roomNumber)}</td><td>${dateText(item.checkInDate)}</td><td>${dateText(item.checkOutDate)}</td><td>${item.guestCount}</td><td>${badge(item.status)}</td><td><div class="row-actions">${reservationActions(item)}</div></td></tr>`;
}

function renderReservations() {
  const filter = byId('reservation-filter')?.value || 'all';
  const rows = [...state.reservations].filter(item => filter === 'all' || item.status === filter).sort((a, b) => b.id - a.id);
  byId('reservations-table').innerHTML = rows.map(item => reservationRow(item)).join('');
  byId('reservations-empty').classList.toggle('hidden', rows.length > 0);
}

function renderInvoices() {
  const query = (byId('invoice-search')?.value || '').trim().toLowerCase();
  const rows = [...state.invoices]
    .filter(invoice => `${invoice.id} ${invoice.reservationId} ${invoice.guestName} ${invoice.roomNumber}`.toLowerCase().includes(query))
    .sort((a, b) => new Date(b.issuedAt) - new Date(a.issuedAt));
  byId('invoice-count').textContent = `${rows.length} hóa đơn`;
  byId('invoices-table').innerHTML = rows.map(invoice => `<tr>
    <td><span class="room-number">#${invoice.id}</span></td><td>#${invoice.reservationId}</td>
    <td>${escapeHtml(invoice.guestName)}</td><td>${escapeHtml(invoice.roomNumber)}</td>
    <td>${dateText(invoice.checkInDate)} – ${dateText(invoice.checkOutDate)}</td>
    <td>${money(invoice.roomTotal)}</td><td>${money(invoice.serviceTotal)}</td>
    <td><strong>${money(invoice.grandTotal)}</strong></td><td>${dateTimeText(invoice.issuedAt)}</td></tr>`).join('');
  byId('invoices-empty').classList.toggle('hidden', rows.length > 0);
}

function renderRecent() {
  const rows = [...state.reservations].sort((a, b) => b.id - a.id).slice(0, 5);
  byId('recent-reservations').innerHTML = rows.map(item => reservationRow(item, true)).join('');
  byId('recent-empty').classList.toggle('hidden', rows.length > 0);
}

function populateGuestPicker() {
  const select = byId('booking-guest'); const previous = select.value;
  select.innerHTML = state.guests.map(guest => `<option value="${guest.id}">${escapeHtml(guest.fullName)} · ${escapeHtml(guest.phone)}</option>`).join('');
  if (previous) select.value = previous;
}

function setView(name) {
  if (name === 'admin' && state.user?.role !== 'Manager') name = 'overview';
  document.querySelectorAll('.view').forEach(view => view.classList.toggle('active', view.id === `view-${name}`));
  document.querySelectorAll('[data-view]').forEach(button => button.classList.toggle('active', button.dataset.view === name && button.classList.contains('nav-item')));
  const titles = { overview: 'Tổng quan', rooms: 'Phòng', reservations: 'Đặt phòng', invoices: 'Hóa đơn', guests: 'Khách hàng', admin: 'Quản trị' };
  byId('crumb-title').textContent = titles[name] || 'Tổng quan';
}

function todayString(offset = 0) {
  const date = new Date(); date.setDate(date.getDate() + offset);
  const local = new Date(date.getTime() - date.getTimezoneOffset() * 60000);
  return local.toISOString().slice(0, 10);
}

function setDateDefaults() {
  const availability = document.querySelector('#availability-form [name="from"]');
  const availabilityTo = document.querySelector('#availability-form [name="to"]');
  availability.min = todayString(); availability.value = todayString(); availabilityTo.min = todayString(1); availabilityTo.value = todayString(1);
  const bookingFrom = document.querySelector('#booking-form [name="checkInDate"]');
  const bookingTo = document.querySelector('#booking-form [name="checkOutDate"]');
  bookingFrom.min = todayString(); bookingFrom.value = todayString(); bookingTo.min = todayString(1); bookingTo.value = todayString(1);
  byId('today-label').textContent = new Intl.DateTimeFormat('vi-VN', { weekday: 'short', day: 'numeric', month: 'short', year: 'numeric' }).format(new Date());
}

async function searchRooms(from, to, guests) {
  const query = new URLSearchParams({ from, to, guests: String(guests) });
  return api(`/api/rooms?${query}`);
}

function setBookingRoomOptions(rooms) {
  const select = byId('booking-room');
  select.innerHTML = rooms.length
    ? `<option value="">Chọn phòng</option>${rooms.map(room => `<option value="${room.id}">${escapeHtml(room.roomNumber)} · ${escapeHtml(room.roomTypeName)} · ${money(room.basePrice)}/đêm</option>`).join('')}`
    : '<option value="">Không có phòng phù hợp</option>';
}

async function findRoomsForBooking() {
  const form = byId('booking-form'); const from = form.elements.checkInDate.value;
  const to = form.elements.checkOutDate.value; const guests = form.elements.guestCount.value;
  try {
    const rooms = await searchRooms(from, to, guests); setBookingRoomOptions(rooms);
    toast(rooms.length ? `Tìm thấy ${rooms.length} phòng phù hợp.` : 'Không tìm thấy phòng trống cho lựa chọn này.');
  } catch (error) { toast(error.message, true); }
}

byId('availability-form').addEventListener('submit', async event => {
  event.preventDefault(); const form = event.currentTarget;
  try {
    const rooms = await searchRooms(form.elements.from.value, form.elements.to.value, form.elements.guests.value);
    const result = byId('availability-result'); result.classList.remove('hidden');
    result.innerHTML = rooms.length
      ? `Có <b>${rooms.length}</b> phòng phù hợp: ${rooms.slice(0, 3).map(room => `<b>${escapeHtml(room.roomNumber)}</b>`).join(', ')}${rooms.length > 3 ? '…' : ''}. <a data-open-booking data-from="${escapeHtml(form.elements.from.value)}" data-to="${escapeHtml(form.elements.to.value)}" data-guests="${Number(form.elements.guests.value)}">Đặt phòng →</a>`
      : 'Không có phòng trống phù hợp trong khoảng ngày đã chọn.';
  } catch (error) { toast(error.message, true); }
});

byId('booking-form').addEventListener('submit', async event => {
  event.preventDefault(); const form = event.currentTarget;
  const request = { guestId: Number(form.elements.guestId.value), roomId: Number(form.elements.roomId.value), checkInDate: form.elements.checkInDate.value, checkOutDate: form.elements.checkOutDate.value, guestCount: Number(form.elements.guestCount.value) };
  try {
    const result = await api('/api/reservations', { method: 'POST', body: JSON.stringify(request) });
    byId('booking-dialog').close(); form.reset(); setDateDefaults(); setBookingRoomOptions([]);
    await refreshAll(); toast(`Đã tạo đặt phòng #${result.id}.`);
  } catch (error) { toast(error.message, true); }
});

byId('guest-form').addEventListener('submit', async event => {
  event.preventDefault(); const form = event.currentTarget; const data = Object.fromEntries(new FormData(form));
  data.email ||= null; data.identityNumber ||= null;
  try {
    await api('/api/guests', { method: 'POST', body: JSON.stringify(data) });
    byId('guest-dialog').close(); form.reset(); await refreshAll(); toast('Hồ sơ khách hàng đã được lưu.');
  } catch (error) { toast(error.message, true); }
});

byId('service-form').addEventListener('submit', async event => {
  event.preventDefault(); const form = event.currentTarget; const id = state.activeServiceReservation;
  try {
    await api(`/api/reservations/${id}/services`, { method: 'POST', body: JSON.stringify({ serviceItemId: Number(form.elements.serviceItemId.value), quantity: Number(form.elements.quantity.value) }) });
    byId('service-dialog').close(); form.reset(); toast('Đã ghi nhận dịch vụ cho khách.');
  } catch (error) { toast(error.message, true); }
});

byId('find-booking-rooms').addEventListener('click', findRoomsForBooking);
byId('rooms-reload').addEventListener('click', refreshAll);
byId('reservations-reload').addEventListener('click', refreshAll);
byId('refresh-button').addEventListener('click', refreshAll);
byId('reservation-filter').addEventListener('change', renderReservations);
byId('room-search').addEventListener('input', renderRooms);
byId('guest-search').addEventListener('input', renderGuests);
byId('invoice-search').addEventListener('input', renderInvoices);
byId('invoices-reload').addEventListener('click', refreshAll);
byId('guest-add-open').addEventListener('click', () => byId('guest-dialog').showModal());
byId('login-form').addEventListener('submit', async event => {
  event.preventDefault(); const form = event.currentTarget; const submit = form.querySelector('[type="submit"]');
  submit.disabled = true;
  try {
    const user = await api('/api/auth/login', { method: 'POST', body: JSON.stringify({ username: form.elements.username.value, password: form.elements.password.value, rememberMe: form.elements.rememberMe.checked }) });
    form.elements.password.value = ''; showApp(user); await refreshAll();
  } catch (error) { showLogin(error.message); }
  finally { submit.disabled = false; }
});
byId('logout-button').addEventListener('click', async () => {
  try { await api('/api/auth/logout', { method: 'POST' }); } catch { /* The cookie may already have expired. */ }
  showLogin(''); byId('login-form').reset();
});
byId('add-room-form').addEventListener('submit', async event => {
  event.preventDefault(); const form = event.currentTarget;
  try {
    await api('/api/manager/rooms', { method: 'POST', body: JSON.stringify({ roomNumber: form.elements.roomNumber.value, roomTypeId: Number(form.elements.roomTypeId.value), capacity: Number(form.elements.capacity.value) }) });
    form.reset(); await refreshAll(); toast('Đã thêm phòng mới cho Lotus.');
  } catch (error) { toast(error.message, true); }
});
byId('room-status-form').addEventListener('submit', async event => {
  event.preventDefault(); const form = event.currentTarget;
  try {
    await api(`/api/manager/rooms/${Number(form.elements.roomId.value)}/status`, { method: 'PATCH', body: JSON.stringify({ status: form.elements.status.value }) });
    await refreshAll(); toast('Đã cập nhật tình trạng phòng.');
  } catch (error) { toast(error.message, true); }
});
byId('room-price-type-picker').addEventListener('change', event => {
  const type = state.roomTypes.find(item => item.id === Number(event.currentTarget.value));
  if (type) byId('room-price-form').elements.basePrice.value = String(type.basePrice);
});
byId('room-price-form').addEventListener('submit', async event => {
  event.preventDefault(); const form = event.currentTarget;
  try {
    await api(`/api/manager/room-types/${Number(form.elements.roomTypeId.value)}/price`, { method: 'PATCH', body: JSON.stringify({ basePrice: Number(form.elements.basePrice.value) }) });
    await refreshAll(); toast('Đã cập nhật giá hạng phòng. Giá đặt trước đó được giữ nguyên.');
  } catch (error) { toast(error.message, true); }
});
byId('service-admin-form').addEventListener('submit', async event => {
  event.preventDefault(); const form = event.currentTarget;
  try {
    await api('/api/manager/service-items', { method: 'POST', body: JSON.stringify({ id: Number(form.elements.id.value), name: form.elements.name.value, currentPrice: Number(form.elements.currentPrice.value), isActive: form.elements.isActive.checked }) });
    resetServiceEditor(); await refreshAll(); toast('Đã lưu danh mục dịch vụ.');
  } catch (error) { toast(error.message, true); }
});
byId('service-edit-cancel').addEventListener('click', resetServiceEditor);
function resetServiceEditor() {
  const form = byId('service-admin-form'); form.reset(); form.elements.id.value = '0'; form.elements.isActive.checked = true;
  byId('service-edit-cancel').classList.add('hidden');
}
document.querySelectorAll('[data-close-dialog]').forEach(button => button.addEventListener('click', () => button.closest('dialog').close()));
document.querySelectorAll('[data-view]').forEach(button => button.addEventListener('click', event => { event.preventDefault(); setView(button.dataset.view); }));
document.querySelectorAll('[data-open-booking]').forEach(button => button.addEventListener('click', () => { populateGuestPicker(); byId('booking-dialog').showModal(); }));
document.addEventListener('click', async event => {
  const editService = event.target.closest('[data-service-edit]');
  if (editService) {
    const service = state.serviceItems.find(item => item.id === Number(editService.dataset.serviceEdit));
    if (service) {
      const form = byId('service-admin-form'); form.elements.id.value = String(service.id); form.elements.name.value = service.name;
      form.elements.currentPrice.value = String(service.currentPrice); form.elements.isActive.checked = service.isActive;
      byId('service-edit-cancel').classList.remove('hidden'); form.elements.name.focus();
    }
    return;
  }
  const action = event.target.closest('[data-action]');
  if (action) {
    const id = Number(action.dataset.id); const type = action.dataset.action;
    try {
      if (type === 'service') {
        const items = await api('/api/service-items');
        if (!items.length) { toast('Chưa khai báo dịch vụ trong cơ sở dữ liệu.', true); return; }
        state.activeServiceReservation = id;
        const reservation = state.reservations.find(item => item.id === id);
        byId('service-reservation-label').textContent = `Đặt phòng #${id} · ${reservation?.guestName || ''}`;
        byId('service-picker').innerHTML = items.map(item => `<option value="${item.id}">${escapeHtml(item.name)} · ${money(item.currentPrice)}</option>`).join('');
        byId('service-dialog').showModal(); return;
      }
      if (type === 'check-out') {
        const invoice = await api(`/api/reservations/${id}/check-out`, { method: 'POST' });
        await refreshAll(); toast(`Hóa đơn #${invoice.id}: tổng ${money(invoice.grandTotal)}.`); return;
      }
      const path = type === 'check-in' ? 'check-in' : 'cancel';
      await api(`/api/reservations/${id}/${path}`, { method: 'POST' });
      await refreshAll(); toast(type === 'check-in' ? 'Đã nhận phòng.' : 'Đã hủy đặt phòng.');
    } catch (error) { toast(error.message, true); }
  }
  if (event.target.closest('[data-open-booking]') && !event.target.closest('.page-heading')) {
    const link = event.target.closest('[data-open-booking]');
    populateGuestPicker();
    if (link.dataset.from) {
      const form = byId('booking-form');
      form.elements.checkInDate.value = link.dataset.from;
      form.elements.checkOutDate.value = link.dataset.to;
      form.elements.guestCount.value = link.dataset.guests;
      setBookingRoomOptions([]);
    }
    byId('booking-dialog').showModal();
  }
});

setDateDefaults();
initializeAuth();
