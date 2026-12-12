# ALMIS — Hệ Thống Thông Tin Quản Lý Đấu Thầu Tài Sản Doanh Nghiệp

Ứng dụng web số hóa quy trình đề xuất thanh lý tài sản, thẩm định hồ sơ pháp lý đa tệp, tổ chức phòng đấu giá trực tuyến thời gian thực (SignalR) và đánh giá năng lực đối tác trong doanh nghiệp.

- **Đề tài:** Xây dựng hệ thống thông tin quản lý đấu thầu tài sản và đánh giá năng lực đối tác trong doanh nghiệp sử dụng ASP.NET Core MVC, SignalR và SQL Server
- **Giảng viên hướng dẫn:** Phan Đức Trí
- **Nhóm thực hiện:** Đinh Hoàng An & Lê Nguyễn Phương Duy (Lớp 23DTHE3 — HUTECH)

## Tính năng cốt lõi

- **Số hóa hồ sơ đề xuất đa tệp:** Tải lên đồng thời nhiều hình ảnh hiện trạng, video vận hành và chứng từ pháp lý (cà vẹt xe, hóa đơn VAT, phiếu kiểm định).
- **Hội đồng thẩm định & Phân quyền theo Email:** Mở xem/tải về riêng lẻ từng tệp chứng từ, phê duyệt hoặc từ chối kèm lý do, phân quyền vai trò (`USER`, `MODERATOR`, `ADMIN`).
- **Phòng đấu giá thời gian thực (SignalR):** Đồng bộ mức giá dẫn đầu tức thì không cần tải lại trang, ẩn danh đối tác trong phiên chống thông đồng, tự động gia hạn +45 giây khi có lượt đặt giá ở 20 giây cuối (Anti-Sniping).
- **Xử lý hậu đấu giá & Đánh giá tín nhiệm (1–7 sao):** Mở khóa thông tin và bảng xếp hạng đối tác từ cao xuống thấp sau phiên để chuyển quyền cho đối tác kế cận (Runner-up) khi người trúng thầu bỏ quyền; lưu ảnh biên bản bàn giao nghiệm thu.

## Công nghệ sử dụng

- **Backend:** C# / ASP.NET Core 8.0 MVC, ASP.NET Core SignalR
- **Database & ORM:** Microsoft SQL Server, Entity Framework Core 8.0
- **Frontend:** Razor Views, Bootstrap 5, JavaScript
- **Bảo mật:** BCrypt, Cookie Authentication

## Hướng dẫn cài đặt và chạy dự án

1. Cài đặt **.NET 8.0 SDK** và **Microsoft SQL Server**.
2. Cập nhật chuỗi kết nối `DefaultConnection` trong `SanGiaoDichTrungGian/appsettings.json` (và cấu hình `EmailSettings` trong `appsettings.Development.json` nếu bật gửi OTP qua SMTP).
3. Chạy ứng dụng từ thư mục `SanGiaoDichTrungGian`:

```bash
dotnet run --launch-profile https
```

4. Truy cập trình duyệt tại `https://localhost:7083`.
