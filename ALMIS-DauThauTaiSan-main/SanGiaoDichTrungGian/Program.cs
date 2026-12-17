using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using SanGiaoDichTrungGian.Hubs;
using SanGiaoDichTrungGian.Middleware;
using SanGiaoDichTrungGian.Models;
using SanGiaoDichTrungGian.Services;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllersWithViews();
builder.Services.AddSignalR();

// ĐĂNG KÝ SERVICE AI CỐ VẤN RỦI RO & BƯỚC GIÁ + TRỢ LÝ AI SÀN ALMIS
builder.Services.AddScoped<IAiAuctionAdvisorService, AiAuctionAdvisorService>();
builder.Services.AddScoped<IEmailSenderService, EmailSenderService>();
builder.Services.AddHttpClient<IAlmisAiAssistantService, AlmisAiAssistantService>();

// CẤU HÌNH KẾT NỐI DATABASE THẬT SQL SERVER
builder.Services.AddDbContext<EscrowDbContext>(options =>
    options.UseSqlServer(
        builder.Configuration.GetConnectionString("DefaultConnection"),
        sqlServerOptionsAction: sqlOptions =>
        {
            sqlOptions.CommandTimeout(60);
        }));

// CẤU HÌNH XÁC THỰC COOKIE CHO NGƯỜI DÙNG THỰC TẾ
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Account/Login";
        options.LogoutPath = "/Account/Logout";
        options.AccessDeniedPath = "/Account/Login";
        options.ExpireTimeSpan = TimeSpan.FromDays(7);
        options.SlidingExpiration = true;
    });

builder.Services.AddAuthorization();

var app = builder.Build();

// TỰ ĐỘNG NÂNG CẤP BẢNG CƠ SỞ DỮ LIỆU SQL SERVER (THÊM CỘT ĐIỂM TÍN NHIỆM & KIỂM ĐỊNH NẾU CHƯA CÓ)
using (var scope = app.Services.CreateScope())
{
    var context = scope.ServiceProvider.GetRequiredService<EscrowDbContext>();
    try
    {
        string sqlUpdate = @"
            -- 1. Bảng PhienDauGia
            IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('PhienDauGia') AND name = 'LoaiHangHoa')
                ALTER TABLE PhienDauGia ADD LoaiHangHoa NVARCHAR(50) NOT NULL DEFAULT 'GIA_TRI_CAO';

            IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('PhienDauGia') AND name = 'DiemTinNhiemYeuCau')
                ALTER TABLE PhienDauGia ADD DiemTinNhiemYeuCau INT NOT NULL DEFAULT 5;

            IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('PhienDauGia') AND name = 'PhiSan')
                ALTER TABLE PhienDauGia ADD PhiSan DECIMAL(18,2) NOT NULL DEFAULT 100000;

            IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('PhienDauGia') AND name = 'TrangThaiThanhToanPhi')
                ALTER TABLE PhienDauGia ADD TrangThaiThanhToanPhi NVARCHAR(30) NOT NULL DEFAULT 'DA_THANH_TOAN';

            IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('PhienDauGia') AND name = 'MaGiaoDichPhi')
                ALTER TABLE PhienDauGia ADD MaGiaoDichPhi NVARCHAR(50) NULL;

            IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('PhienDauGia') AND name = 'AnhGiayToKiemDinh')
                ALTER TABLE PhienDauGia ADD AnhGiayToKiemDinh NVARCHAR(MAX) NULL;
            ELSE
                ALTER TABLE PhienDauGia ALTER COLUMN AnhGiayToKiemDinh NVARCHAR(MAX) NULL;

            IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('PhienDauGia') AND name = 'TrangThaiKiemDuyet')
                ALTER TABLE PhienDauGia ADD TrangThaiKiemDuyet NVARCHAR(30) NOT NULL DEFAULT 'DA_DUYET_LEN_SAN';

            IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('PhienDauGia') AND name = 'GhiChuKiemDuyet')
                ALTER TABLE PhienDauGia ADD GhiChuKiemDuyet NVARCHAR(500) NULL;

            IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('PhienDauGia') AND name = 'DanhSachHinhAnh')
                ALTER TABLE PhienDauGia ADD DanhSachHinhAnh NVARCHAR(MAX) NULL;

            IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('PhienDauGia') AND name = 'DanhSachVideo')
                ALTER TABLE PhienDauGia ADD DanhSachVideo NVARCHAR(MAX) NULL;

            -- 2. Bảng TinNhiemNguoiDung
            IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('TinNhiemNguoiDung') AND name = 'DiemTinNhiem')
                ALTER TABLE TinNhiemNguoiDung ADD DiemTinNhiem INT NOT NULL DEFAULT 5;

            -- 3. Bảng MinhChungGiaoNhan
            IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('MinhChungGiaoNhan') AND name = 'TrangThaiAdminDuyet')
                ALTER TABLE MinhChungGiaoNhan ADD TrangThaiAdminDuyet NVARCHAR(30) NOT NULL DEFAULT 'CHO_ADMIN_DUYET';

            IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('MinhChungGiaoNhan') AND name = 'AdminGhiChu')
                ALTER TABLE MinhChungGiaoNhan ADD AdminGhiChu NVARCHAR(500) NULL;

            IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('MinhChungGiaoNhan') AND name = 'NgayAdminDuyet')
                ALTER TABLE MinhChungGiaoNhan ADD NgayAdminDuyet DATETIME2 NULL;

            -- Cho phép SoCCCD null (Bỏ bắt buộc KYC khi đăng ký)
            BEGIN TRY
                ALTER TABLE NguoiDung ALTER COLUMN SoCCCD NVARCHAR(50) NULL;
            END TRY
            BEGIN CATCH
            END CATCH;

            -- Xóa index unique cũ không cho phép nhiều giá trị NULL
            IF EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_NguoiDung_SoCCCD' AND object_id = OBJECT_ID('NguoiDung'))
            BEGIN
                DROP INDEX IX_NguoiDung_SoCCCD ON NguoiDung;
            END;

            -- Tạo lại index unique có lọc (Cho phép vô số tài khoản NULL CCCD)
            IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_NguoiDung_SoCCCD' AND object_id = OBJECT_ID('NguoiDung'))
            BEGIN
                CREATE UNIQUE NONCLUSTERED INDEX IX_NguoiDung_SoCCCD ON NguoiDung(SoCCCD) WHERE SoCCCD IS NOT NULL;
            END;

            -- 4. Bảng TinNhanChung (Chat Chung toàn sàn)
            IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'TinNhanChung')
            BEGIN
                CREATE TABLE [TinNhanChung] (
                    [MaTinNhan] bigint NOT NULL IDENTITY(1,1),
                    [MaNguoiGui] bigint NULL,
                    [TenNguoiGui] nvarchar(100) NOT NULL,
                    [VaiTro] nvarchar(20) NOT NULL DEFAULT 'USER',
                    [DiemTinNhiem] int NOT NULL DEFAULT 5,
                    [NoiDung] nvarchar(500) NOT NULL,
                    [ThoiGianGui] datetime2 NOT NULL DEFAULT GETUTCDATE(),
                    CONSTRAINT [PK_TinNhanChung] PRIMARY KEY ([MaTinNhan]),
                    CONSTRAINT [FK_TinNhanChung_NguoiDung_MaNguoiGui] FOREIGN KEY ([MaNguoiGui]) REFERENCES [NguoiDung]([MaNguoiDung]) ON DELETE SET NULL
                );
            END;
        ";
        context.Database.ExecuteSqlRaw(sqlUpdate);

        // Đảm bảo tài khoản Quản trị viên hoangan44332211@gmail.com có mật khẩu hoạt động ngay (Admin@123)
        var adminUser = context.NguoiDungs.FirstOrDefault(u => u.Email == "hoangan44332211@gmail.com");
        if (adminUser != null)
        {
            adminUser.MatKhauMaHoa = BCrypt.Net.BCrypt.HashPassword("Admin@123");
            adminUser.DaXacThucEmail = true;
            adminUser.IsBlocked = false;
            adminUser.VaiTro = "ADMIN";
            context.SaveChanges();
        }
    }
    catch (Exception ex)
    {
        Console.WriteLine($"Database Migration Notice: {ex.Message}");
    }
}

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseStatusCodePagesWithReExecute("/Home/NotFoundPage");

// CHUYỂN HƯỚNG SANG MÔ HÌNH HỆ THỐNG THÔNG TIN DOANH NGHIỆP THUẦN TÚY (BỎ MIDDLEWARE ATTT FAKE IP)
// app.UseMiddleware<IpSecurityMiddleware>();

app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

// MAP SIGNALR AUCTION HUB REAL-TIME
app.MapHub<AuctionHub>("/auctionHub");

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Auction}/{action=Index}/{id?}");

app.Run();
