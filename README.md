# Lotus Hotel Management

Hệ thống quản lý khách sạn và đặt phòng bằng C#, ASP.NET Core, MySQL và giao diện web HTML/CSS/JavaScript. Dự án cũng có phiên bản Windows Forms.

## Chức năng

- Quản lý phòng, hạng phòng và trạng thái lưu trú
- Tra cứu phòng theo ngày, tạo và hủy đặt phòng
- Quản lý khách, nhận phòng và trả phòng
- Ghi dịch vụ, lập và tra cứu hóa đơn
- Phân quyền lễ tân và quản lý

## Chạy ứng dụng web

1. Cài .NET SDK 10 và MySQL 8.
2. Chạy `database/schema.sql` trong MySQL để tạo cơ sở dữ liệu và dữ liệu mẫu.
3. Chạy `./start-lotus.ps1` trong PowerShell tại thư mục dự án và nhập mật khẩu MySQL khi được hỏi.
4. Mở địa chỉ localhost được hiển thị trong cửa sổ chạy ứng dụng.

Thông tin kết nối được truyền qua biến môi trường. Không đưa mật khẩu cơ sở dữ liệu vào kho mã nguồn.
Các tài khoản trong dữ liệu mẫu chỉ dùng để thử nghiệm. Hãy thay thông tin xác thực trước khi triển khai thực tế.

## Cấu trúc

- `Domain` — mô hình nghiệp vụ
- `Application` — xử lý nghiệp vụ và giao diện truy cập dữ liệu
- `Infrastructure` — truy cập MySQL
- `web` — API và giao diện web
- `Presentation` — giao diện Windows Forms
- `database` — lược đồ và dữ liệu mẫu
