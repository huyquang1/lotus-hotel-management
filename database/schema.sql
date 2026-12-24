SET NAMES utf8mb4;

CREATE DATABASE IF NOT EXISTS hotel_management
  CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_ai_ci;
USE hotel_management;

CREATE TABLE IF NOT EXISTS room_types (
  id INT AUTO_INCREMENT PRIMARY KEY,
  name VARCHAR(40) NOT NULL UNIQUE,
  base_price DECIMAL(12,2) NOT NULL,
  description VARCHAR(255) NULL,
  CONSTRAINT chk_room_type_price CHECK (base_price >= 0)
) ENGINE=InnoDB;

CREATE TABLE IF NOT EXISTS users (
  id INT AUTO_INCREMENT PRIMARY KEY,
  username VARCHAR(40) NOT NULL UNIQUE,
  display_name VARCHAR(100) NOT NULL,
  role ENUM('Receptionist','Manager') NOT NULL,
  password_salt VARCHAR(64) NOT NULL,
  password_hash VARCHAR(128) NOT NULL,
  is_active BOOLEAN NOT NULL DEFAULT TRUE,
  created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP
) ENGINE=InnoDB;

CREATE TABLE IF NOT EXISTS rooms (
  id INT AUTO_INCREMENT PRIMARY KEY,
  room_number VARCHAR(12) NOT NULL UNIQUE,
  room_type_id INT NOT NULL,
  capacity INT NOT NULL,
  status ENUM('Available','Maintenance','Inactive') NOT NULL DEFAULT 'Available',
  CONSTRAINT fk_room_type FOREIGN KEY (room_type_id) REFERENCES room_types(id),
  CONSTRAINT chk_room_capacity CHECK (capacity > 0),
  INDEX ix_rooms_type_status (room_type_id, status)
) ENGINE=InnoDB;

CREATE TABLE IF NOT EXISTS guests (
  id INT AUTO_INCREMENT PRIMARY KEY,
  full_name VARCHAR(120) NOT NULL,
  phone VARCHAR(30) NOT NULL,
  email VARCHAR(150) NULL,
  identity_number VARCHAR(40) NULL,
  created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  INDEX ix_guests_phone (phone)
) ENGINE=InnoDB;

CREATE TABLE IF NOT EXISTS reservations (
  id INT AUTO_INCREMENT PRIMARY KEY,
  guest_id INT NOT NULL,
  room_id INT NOT NULL,
  check_in_date DATE NOT NULL,
  check_out_date DATE NOT NULL,
  guest_count INT NOT NULL,
  room_price_per_night DECIMAL(12,2) NOT NULL,
  status ENUM('Confirmed','CheckedIn','CheckedOut','Cancelled') NOT NULL DEFAULT 'Confirmed',
  created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  CONSTRAINT fk_reservation_guest FOREIGN KEY (guest_id) REFERENCES guests(id),
  CONSTRAINT fk_reservation_room FOREIGN KEY (room_id) REFERENCES rooms(id),
  CONSTRAINT chk_reservation_dates CHECK (check_out_date > check_in_date),
  CONSTRAINT chk_reservation_guest_count CHECK (guest_count > 0),
  CONSTRAINT chk_reservation_room_price CHECK (room_price_per_night >= 0),
  INDEX ix_reservation_room_dates (room_id, status, check_in_date, check_out_date),
  INDEX ix_reservation_guest (guest_id, created_at)
) ENGINE=InnoDB;

CREATE TABLE IF NOT EXISTS service_items (
  id INT AUTO_INCREMENT PRIMARY KEY,
  name VARCHAR(100) NOT NULL UNIQUE,
  current_price DECIMAL(12,2) NOT NULL,
  is_active BOOLEAN NOT NULL DEFAULT TRUE,
  CONSTRAINT chk_service_price CHECK (current_price >= 0)
) ENGINE=InnoDB;

CREATE TABLE IF NOT EXISTS room_service_orders (
  id INT AUTO_INCREMENT PRIMARY KEY,
  reservation_id INT NOT NULL,
  service_item_id INT NOT NULL,
  quantity INT NOT NULL,
  unit_price DECIMAL(12,2) NOT NULL,
  ordered_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  CONSTRAINT fk_order_reservation FOREIGN KEY (reservation_id) REFERENCES reservations(id),
  CONSTRAINT fk_order_service FOREIGN KEY (service_item_id) REFERENCES service_items(id),
  CONSTRAINT chk_order_quantity CHECK (quantity > 0),
  CONSTRAINT chk_order_price CHECK (unit_price >= 0),
  INDEX ix_service_order_reservation (reservation_id, ordered_at)
) ENGINE=InnoDB;

CREATE TABLE IF NOT EXISTS invoices (
  id INT AUTO_INCREMENT PRIMARY KEY,
  reservation_id INT NOT NULL UNIQUE,
  room_total DECIMAL(12,2) NOT NULL,
  service_total DECIMAL(12,2) NOT NULL,
  grand_total DECIMAL(12,2) NOT NULL,
  issued_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  CONSTRAINT fk_invoice_reservation FOREIGN KEY (reservation_id) REFERENCES reservations(id),
  CONSTRAINT chk_invoice_totals CHECK (room_total >= 0 AND service_total >= 0 AND grand_total = room_total + service_total)
) ENGINE=InnoDB;

INSERT IGNORE INTO room_types(name, base_price, description) VALUES
 ('Standard', 700000, 'Phòng tiêu chuẩn'),
 ('Deluxe', 1200000, 'Phòng cao cấp'),
 ('Suite', 2500000, 'Phòng suite');

INSERT IGNORE INTO rooms(room_number, room_type_id, capacity, status)
SELECT seed.room_number, rt.id, seed.capacity, 'Available'
FROM (
  SELECT '101' room_number, 'Standard' type_name, 2 capacity UNION ALL
  SELECT '102', 'Standard', 2 UNION ALL SELECT '103', 'Standard', 2 UNION ALL
  SELECT '104', 'Standard', 2 UNION ALL SELECT '105', 'Standard', 2 UNION ALL
  SELECT '106', 'Standard', 2 UNION ALL SELECT '107', 'Standard', 2 UNION ALL
  SELECT '108', 'Standard', 2 UNION ALL SELECT '109', 'Standard', 2 UNION ALL
  SELECT '110', 'Standard', 2 UNION ALL SELECT '111', 'Standard', 2 UNION ALL
  SELECT '112', 'Standard', 2 UNION ALL
  SELECT '201', 'Deluxe', 3 UNION ALL SELECT '202', 'Deluxe', 3 UNION ALL
  SELECT '203', 'Deluxe', 3 UNION ALL SELECT '204', 'Deluxe', 3 UNION ALL
  SELECT '205', 'Deluxe', 3 UNION ALL SELECT '206', 'Deluxe', 3 UNION ALL
  SELECT '207', 'Deluxe', 3 UNION ALL SELECT '208', 'Deluxe', 3 UNION ALL
  SELECT '301', 'Suite', 4 UNION ALL SELECT '302', 'Suite', 4 UNION ALL
  SELECT '303', 'Suite', 4 UNION ALL SELECT '304', 'Suite', 4
) seed JOIN room_types rt ON rt.name=seed.type_name;

INSERT IGNORE INTO users(username,display_name,role,password_salt,password_hash,is_active) VALUES
 ('quanly','Quản lý Lotus','Manager','caa5Md+Oim8qpd68nQWbFg==','5JaQulI4mDuyovaJfPEqhYhqb8V8V6TBLVxoeVuUrCA=',TRUE),
 ('letan','Lễ tân Lotus','Receptionist','0yaRsMMj6B82ntRMXEYDhg==','NbEfeKi+bHywGpqTO1g4sgjuZQv/mR9fk3T3iHI73V4=',TRUE);

INSERT IGNORE INTO service_items(name, current_price, is_active) VALUES
 ('Nước suối', 15000, TRUE),
 ('Giặt ủi', 50000, TRUE),
 ('Ăn sáng', 120000, TRUE);
