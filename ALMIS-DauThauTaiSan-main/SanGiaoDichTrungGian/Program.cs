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

// ĐĂNG KÝ SERVICE AI CỐ VẤN RỦI RO & BƯỚC GIÁ + TRỢ LÝ AI SÀN ALMIS + SERVICE VÒNG ĐỜI PHIÊN
builder.Services.AddScoped<IAiAuctionAdvisorService, AiAuctionAdvisorService>();
builder.Services.AddScoped<IEmailSenderService, EmailSenderService>();
builder.Services.AddHttpClient<IAlmisAiAssistantService, AlmisAiAssistantService>();
builder.Services.AddScoped<IAuctionFinalizerService, AuctionFinalizerService>();
builder.Services.AddHostedService<AuctionLifecycleService>();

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
        options.Events.OnRedirectToAccessDenied = context =>
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return Task.CompletedTask;
        };
    });

builder.Services.AddAuthorization();

var app = builder.Build();

// TỰ ĐỘNG NÂNG CẤP CƠ SỞ DỮ LIỆU SQL SERVER LÊN MÔ HÌNH 3NF & BẢO MẬT TÀI LIỆU NHẠY CẢM
using (var scope = app.Services.CreateScope())
{
    var context = scope.ServiceProvider.GetRequiredService<EscrowDbContext>();
    var env = scope.ServiceProvider.GetRequiredService<IWebHostEnvironment>();
    try
    {
        // Di chuyển file chứng từ pháp lý & KYC cũ ra khỏi wwwroot sang thư mục bảo mật Storage/PrivateDocs
        string webRoot = env.WebRootPath ?? Path.Combine(env.ContentRootPath, "wwwroot");
        string privateRoot = Path.Combine(env.ContentRootPath, "Storage", "PrivateDocs");
        foreach (string sub in new[] { "documents", "kyc", "delivery" })
        {
            string oldDir = Path.Combine(webRoot, "uploads", sub);
            string newDir = Path.Combine(privateRoot, sub);
            Directory.CreateDirectory(newDir);
            if (Directory.Exists(oldDir))
            {
                foreach (var srcFile in Directory.GetFiles(oldDir))
                {
                    string fileName = Path.GetFileName(srcFile);
                    string destFile = Path.Combine(newDir, fileName);
                    if (!File.Exists(destFile))
                    {
                        File.Copy(srcFile, destFile, overwrite: false);
                    }
                    if (File.Exists(destFile))
                    {
                        File.Delete(srcFile);
                    }
                }
            }
        }

        // Batch 1: Khởi tạo các bảng mới chuẩn 3NF và bổ sung cột mới
        string sqlBatch1 = @"
            IF OBJECT_ID('TaiSanThanhLy', 'U') IS NULL
            BEGIN
                CREATE TABLE [TaiSanThanhLy] (
                    [MaTaiSan] bigint NOT NULL IDENTITY(1,1),
                    [MaNguoiDeXuat] bigint NOT NULL,
                    [TenTaiSan] nvarchar(255) NOT NULL,
                    [MoTaKyThuat] nvarchar(2000) NULL,
                    [DanhMuc] nvarchar(50) NOT NULL DEFAULT 'CONG_NGHE',
                    [LoaiTaiSan] nvarchar(50) NOT NULL DEFAULT 'GIA_TRI_CAO',
                    [HoSoPhapLy] nvarchar(max) NULL,
                    [HinhAnhDaiDien] nvarchar(500) NULL,
                    [DanhSachHinhAnh] nvarchar(max) NULL,
                    [VideoDemoUrl] nvarchar(500) NULL,
                    [DanhSachVideo] nvarchar(max) NULL,
                    [TrangThaiTaiSan] nvarchar(30) NOT NULL DEFAULT 'CHO_THAM_DINH',
                    [NgayTao] datetime2 NOT NULL DEFAULT GETUTCDATE(),
                    CONSTRAINT [PK_TaiSanThanhLy] PRIMARY KEY ([MaTaiSan]),
                    CONSTRAINT [FK_TaiSanThanhLy_NguoiDung_MaNguoiDeXuat] FOREIGN KEY ([MaNguoiDeXuat]) REFERENCES [NguoiDung]([MaNguoiDung]) ON DELETE NO ACTION
                );
            END;

            IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('PhienDauGia') AND name = 'MaTaiSan')
                ALTER TABLE [PhienDauGia] ADD [MaTaiSan] bigint NULL;
            IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('PhienDauGia') AND name = 'LanDauGia')
                ALTER TABLE [PhienDauGia] ADD [LanDauGia] int NOT NULL DEFAULT 1;
            IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('PhienDauGia') AND name = 'MaPhienGoc')
                ALTER TABLE [PhienDauGia] ADD [MaPhienGoc] bigint NULL;
            IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('PhienDauGia') AND name = 'MaNguoiDuyet')
                ALTER TABLE [PhienDauGia] ADD [MaNguoiDuyet] bigint NULL;
            IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('PhienDauGia') AND name = 'NgayDuyet')
                ALTER TABLE [PhienDauGia] ADD [NgayDuyet] datetime2 NULL;
            IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('PhienDauGia') AND name = 'ThoiLuongGio')
                ALTER TABLE [PhienDauGia] ADD [ThoiLuongGio] int NOT NULL DEFAULT 24;
            IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('PhienDauGia') AND name = 'SoLanGiaHan')
                ALTER TABLE [PhienDauGia] ADD [SoLanGiaHan] int NOT NULL DEFAULT 0;
            IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('PhienDauGia') AND name = 'RowVersion')
                ALTER TABLE [PhienDauGia] ADD [RowVersion] rowversion NOT NULL;
            IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('PhienDauGia') AND name = 'DiemTinNhiemYeuCau')
                ALTER TABLE [PhienDauGia] ADD [DiemTinNhiemYeuCau] int NOT NULL DEFAULT 5;
            IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('PhienDauGia') AND name = 'PhiSan')
                ALTER TABLE [PhienDauGia] ADD [PhiSan] decimal(18,2) NOT NULL DEFAULT 0;
            IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('PhienDauGia') AND name = 'TrangThaiKiemDuyet')
                ALTER TABLE [PhienDauGia] ADD [TrangThaiKiemDuyet] nvarchar(30) NOT NULL DEFAULT 'DA_DUYET_LEN_SAN';
            IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('PhienDauGia') AND name = 'GhiChuKiemDuyet')
                ALTER TABLE [PhienDauGia] ADD [GhiChuKiemDuyet] nvarchar(500) NULL;

            IF OBJECT_ID('KetQuaDauGia', 'U') IS NULL
            BEGIN
                CREATE TABLE [KetQuaDauGia] (
                    [MaKetQua] bigint NOT NULL IDENTITY(1,1),
                    [MaPhien] bigint NOT NULL,
                    [MaNguoiTrungThau] bigint NULL,
                    [GiaChot] decimal(18,2) NOT NULL,
                    [ThuTuUuTien] int NOT NULL DEFAULT 1,
                    [TrangThaiKetQua] nvarchar(40) NOT NULL DEFAULT 'CHO_XAC_NHAN_THANH_TOAN',
                    [MaHopDongNoiBo] nvarchar(60) NULL,
                    [DaXacNhanThanhToan] bit NOT NULL DEFAULT 0,
                    [NgayXacNhanThanhToan] datetime2 NULL,
                    [MaGiaoDichThanhToan] nvarchar(100) NULL,
                    [GhiChuKetQua] nvarchar(500) NULL,
                    [NgayChotPhien] datetime2 NOT NULL DEFAULT GETUTCDATE(),
                    CONSTRAINT [PK_KetQuaDauGia] PRIMARY KEY ([MaKetQua]),
                    CONSTRAINT [FK_KetQuaDauGia_PhienDauGia_MaPhien] FOREIGN KEY ([MaPhien]) REFERENCES [PhienDauGia]([MaPhien]) ON DELETE CASCADE,
                    CONSTRAINT [FK_KetQuaDauGia_NguoiDung_MaNguoiTrungThau] FOREIGN KEY ([MaNguoiTrungThau]) REFERENCES [NguoiDung]([MaNguoiDung]) ON DELETE NO ACTION
                );
                CREATE UNIQUE NONCLUSTERED INDEX [IX_KetQuaDauGia_MaPhien] ON [KetQuaDauGia]([MaPhien]);
            END;

            IF OBJECT_ID('LichSuTinNhiem', 'U') IS NULL
            BEGIN
                CREATE TABLE [LichSuTinNhiem] (
                    [MaLichSu] bigint NOT NULL IDENTITY(1,1),
                    [MaNguoiDung] bigint NOT NULL,
                    [MaPhien] bigint NULL,
                    [MaNguoiDuyet] bigint NULL,
                    [DiemCu] int NOT NULL,
                    [DiemMoi] int NOT NULL,
                    [ChenhLech] int NOT NULL,
                    [LoaiBienDong] nvarchar(40) NOT NULL DEFAULT 'HE_THONG',
                    [LyDo] nvarchar(500) NOT NULL,
                    [ThoiGian] datetime2 NOT NULL DEFAULT GETUTCDATE(),
                    CONSTRAINT [PK_LichSuTinNhiem] PRIMARY KEY ([MaLichSu]),
                    CONSTRAINT [FK_LichSuTinNhiem_NguoiDung_MaNguoiDung] FOREIGN KEY ([MaNguoiDung]) REFERENCES [NguoiDung]([MaNguoiDung]) ON DELETE NO ACTION,
                    CONSTRAINT [FK_LichSuTinNhiem_NguoiDung_MaNguoiDuyet] FOREIGN KEY ([MaNguoiDuyet]) REFERENCES [NguoiDung]([MaNguoiDung]) ON DELETE NO ACTION,
                    CONSTRAINT [FK_LichSuTinNhiem_PhienDauGia_MaPhien] FOREIGN KEY ([MaPhien]) REFERENCES [PhienDauGia]([MaPhien]) ON DELETE NO ACTION
                );
            END;

            IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('TinNhiemNguoiDung') AND name = 'DiemTinNhiem')
                ALTER TABLE [TinNhiemNguoiDung] ADD [DiemTinNhiem] int NOT NULL DEFAULT 5;
            IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('MinhChungGiaoNhan') AND name = 'TrangThaiAdminDuyet')
                ALTER TABLE [MinhChungGiaoNhan] ADD [TrangThaiAdminDuyet] nvarchar(30) NOT NULL DEFAULT 'CHO_ADMIN_DUYET';
            IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('MinhChungGiaoNhan') AND name = 'AdminGhiChu')
                ALTER TABLE [MinhChungGiaoNhan] ADD [AdminGhiChu] nvarchar(500) NULL;
            IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('MinhChungGiaoNhan') AND name = 'NgayAdminDuyet')
                ALTER TABLE [MinhChungGiaoNhan] ADD [NgayAdminDuyet] datetime2 NULL;
            IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('MinhChungGiaoNhan') AND name = 'AnhHopDongKy')
                ALTER TABLE [MinhChungGiaoNhan] ADD [AnhHopDongKy] nvarchar(500) NULL;
            IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('MinhChungGiaoNhan') AND name = 'AnhMinhChungKhieuNai')
                ALTER TABLE [MinhChungGiaoNhan] ADD [AnhMinhChungKhieuNai] nvarchar(500) NULL;
            IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('MinhChungGiaoNhan') AND name = 'VaiTroNguoiKhieuNai')
                ALTER TABLE [MinhChungGiaoNhan] ADD [VaiTroNguoiKhieuNai] nvarchar(20) NULL;
            IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('MinhChungGiaoNhan') AND name = 'LyDoKhieuNai')
                ALTER TABLE [MinhChungGiaoNhan] ADD [LyDoKhieuNai] nvarchar(500) NULL;

            IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('KetQuaDauGia') AND name = 'GiaThucTeThanhToan')
                ALTER TABLE [KetQuaDauGia] ADD [GiaThucTeThanhToan] decimal(18,2) NULL;
            IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('KetQuaDauGia') AND name = 'LyDoDieuChinhGia')
                ALTER TABLE [KetQuaDauGia] ADD [LyDoDieuChinhGia] nvarchar(500) NULL;
            IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('KetQuaDauGia') AND name = 'AnhPhuLucDieuChinh')
                ALTER TABLE [KetQuaDauGia] ADD [AnhPhuLucDieuChinh] nvarchar(500) NULL;
            IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('KetQuaDauGia') AND name = 'TrangThaiDieuChinhGia')
                ALTER TABLE [KetQuaDauGia] ADD [TrangThaiDieuChinhGia] nvarchar(30) NOT NULL DEFAULT 'NONE';
            IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('KetQuaDauGia') AND name = 'MaNguoiDeXuatDieuChinh')
                ALTER TABLE [KetQuaDauGia] ADD [MaNguoiDeXuatDieuChinh] bigint NULL;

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
        context.Database.ExecuteSqlRaw(sqlBatch1);

        // Batch 2: Backfill dữ liệu tài sản sang TaiSanThanhLy & dọn cột trùng lặp khỏi PhienDauGia
        string sqlBatch2 = @"
            IF COL_LENGTH('PhienDauGia', 'TieuDe') IS NOT NULL
            BEGIN
                IF COL_LENGTH('PhienDauGia', 'LoaiHangHoa') IS NULL
                    ALTER TABLE [PhienDauGia] ADD [LoaiHangHoa] nvarchar(50) NOT NULL DEFAULT 'GIA_TRI_CAO';
                IF COL_LENGTH('PhienDauGia', 'AnhGiayToKiemDinh') IS NULL
                    ALTER TABLE [PhienDauGia] ADD [AnhGiayToKiemDinh] nvarchar(max) NULL;
                IF COL_LENGTH('PhienDauGia', 'DanhSachHinhAnh') IS NULL
                    ALTER TABLE [PhienDauGia] ADD [DanhSachHinhAnh] nvarchar(max) NULL;
                IF COL_LENGTH('PhienDauGia', 'DanhSachVideo') IS NULL
                    ALTER TABLE [PhienDauGia] ADD [DanhSachVideo] nvarchar(max) NULL;

                EXEC sp_executesql N'
                    DECLARE @mp bigint, @seller bigint, @title nvarchar(255), @desc nvarchar(2000), @cat nvarchar(50), @loai nvarchar(50), @docs nvarchar(max), @thumb nvarchar(500), @imgs nvarchar(max), @vid nvarchar(500), @vids nvarchar(max), @ttkd nvarchar(30), @tt nvarchar(30), @ngay datetime2, @assetStatus nvarchar(30), @newAssetId bigint;

                    DECLARE cur CURSOR LOCAL FAST_FORWARD FOR
                    SELECT MaPhien, MaNguoiBan, LEFT(ISNULL(TieuDe, N''Tài sản thanh lý''), 255), LEFT(MoTaChiTiet, 2000), ISNULL(DanhMuc, ''KHAC''),
                           ISNULL(LoaiHangHoa, ''GIA_TRI_CAO''), AnhGiayToKiemDinh, HinhAnhDaiDien, DanhSachHinhAnh, VideoDemoUrl, DanhSachVideo,
                           ISNULL(TrangThaiKiemDuyet, ''CHO_ADMIN_DUYET''), ISNULL(TrangThai, ''DANG_DIEN_RA''), NgayTao
                    FROM PhienDauGia WHERE MaTaiSan IS NULL;

                    OPEN cur;
                    FETCH NEXT FROM cur INTO @mp, @seller, @title, @desc, @cat, @loai, @docs, @thumb, @imgs, @vid, @vids, @ttkd, @tt, @ngay;
                    WHILE @@FETCH_STATUS = 0
                    BEGIN
                        SET @assetStatus = CASE
                            WHEN @tt = ''HOAN_TAT'' THEN ''DA_THANH_LY''
                            WHEN @tt = ''CHO_GIAO_NHAN'' THEN ''CHO_BAN_GIAO''
                            WHEN @tt LIKE ''THAT_BAI%'' THEN ''CO_THE_DAU_LAI''
                            WHEN @ttkd = ''TU_CHOI'' THEN ''BI_TU_CHOI''
                            WHEN @ttkd = ''DA_DUYET_LEN_SAN'' THEN ''DANG_MO_PHIEN''
                            ELSE ''CHO_THAM_DINH''
                        END;

                        INSERT INTO [TaiSanThanhLy] ([MaNguoiDeXuat], [TenTaiSan], [MoTaKyThuat], [DanhMuc], [LoaiTaiSan], [HoSoPhapLy], [HinhAnhDaiDien], [DanhSachHinhAnh], [VideoDemoUrl], [DanhSachVideo], [TrangThaiTaiSan], [NgayTao])
                        VALUES (@seller, @title, @desc, @cat, @loai, NULLIF(REPLACE(ISNULL(@docs, ''''), ''/uploads/documents/'', ''documents/''), ''''), @thumb, @imgs, @vid, @vids, @assetStatus, @ngay);

                        SET @newAssetId = SCOPE_IDENTITY();
                        UPDATE [PhienDauGia]
                        SET [MaTaiSan] = @newAssetId,
                            [ThoiLuongGio] = CASE WHEN DATEDIFF(HOUR, ThoiDiemBatDau, ThoiDiemKetThuc) >= 1 THEN DATEDIFF(HOUR, ThoiDiemBatDau, ThoiDiemKetThuc) ELSE 24 END
                        WHERE [MaPhien] = @mp;

                        FETCH NEXT FROM cur INTO @mp, @seller, @title, @desc, @cat, @loai, @docs, @thumb, @imgs, @vid, @vids, @ttkd, @tt, @ngay;
                    END
                    CLOSE cur;
                    DEALLOCATE cur;

                    IF NOT EXISTS (SELECT 1 FROM [PhienDauGia] WHERE [MaTaiSan] IS NULL)
                    BEGIN
                        DECLARE @dropSql nvarchar(max) = N'''';
                        SELECT @dropSql += N''ALTER TABLE [PhienDauGia] DROP CONSTRAINT ['' + dc.name + N'']; ''
                        FROM sys.default_constraints dc
                        INNER JOIN sys.columns c ON dc.parent_object_id = c.object_id AND dc.parent_column_id = c.column_id
                        WHERE dc.parent_object_id = OBJECT_ID(''PhienDauGia'')
                          AND c.name IN (''TieuDe'',''MoTaChiTiet'',''DanhMuc'',''LoaiHangHoa'',''AnhGiayToKiemDinh'',''HinhAnhDaiDien'',''DanhSachHinhAnh'',''VideoDemoUrl'',''DanhSachVideo'',''TrangThaiThanhToanPhi'',''MaGiaoDichPhi'');
                        IF LEN(@dropSql) > 0 EXEC sp_executesql @dropSql;

                        DECLARE @colSql nvarchar(max) = N'''';
                        SELECT @colSql += N''ALTER TABLE [PhienDauGia] DROP COLUMN ['' + c.name + N'']; ''
                        FROM sys.columns c
                        WHERE c.object_id = OBJECT_ID(''PhienDauGia'')
                          AND c.name IN (''TieuDe'',''MoTaChiTiet'',''DanhMuc'',''LoaiHangHoa'',''AnhGiayToKiemDinh'',''HinhAnhDaiDien'',''DanhSachHinhAnh'',''VideoDemoUrl'',''DanhSachVideo'',''TrangThaiThanhToanPhi'',''MaGiaoDichPhi'');
                        IF LEN(@colSql) > 0 EXEC sp_executesql @colSql;
                    END
                ';
            END;
        ";
        context.Database.ExecuteSqlRaw(sqlBatch2);

        // Batch 3: Ràng buộc NOT NULL, khóa ngoại 3NF, backfill KetQuaDauGia & chuẩn hóa đường dẫn bảo mật
        string sqlBatch3 = @"
            IF NOT EXISTS (SELECT 1 FROM [PhienDauGia] WHERE [MaTaiSan] IS NULL)
               AND EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('PhienDauGia') AND name = 'MaTaiSan' AND is_nullable = 1)
            BEGIN
                ALTER TABLE [PhienDauGia] ALTER COLUMN [MaTaiSan] bigint NOT NULL;
            END;

            IF NOT EXISTS (SELECT * FROM sys.foreign_keys WHERE name = 'FK_PhienDauGia_TaiSanThanhLy_MaTaiSan')
                ALTER TABLE [PhienDauGia] ADD CONSTRAINT [FK_PhienDauGia_TaiSanThanhLy_MaTaiSan] FOREIGN KEY ([MaTaiSan]) REFERENCES [TaiSanThanhLy]([MaTaiSan]) ON DELETE NO ACTION;

            IF NOT EXISTS (SELECT * FROM sys.foreign_keys WHERE name = 'FK_PhienDauGia_NguoiDung_MaNguoiDuyet')
                ALTER TABLE [PhienDauGia] ADD CONSTRAINT [FK_PhienDauGia_NguoiDung_MaNguoiDuyet] FOREIGN KEY ([MaNguoiDuyet]) REFERENCES [NguoiDung]([MaNguoiDung]) ON DELETE NO ACTION;

            INSERT INTO [KetQuaDauGia] ([MaPhien], [MaNguoiTrungThau], [GiaChot], [ThuTuUuTien], [TrangThaiKetQua], [MaHopDongNoiBo], [DaXacNhanThanhToan], [NgayChotPhien])
            SELECT p.MaPhien, p.MaNguoiThangCuoc, p.GiaHienTai, 1,
                   CASE WHEN p.TrangThai = 'HOAN_TAT' THEN 'DA_BAN_GIAO_HOAN_TAT' ELSE 'CHO_XAC_NHAN_THANH_TOAN' END,
                   'HD-ALMIS-' + CAST(YEAR(GETUTCDATE()) AS varchar(4)) + '-' + RIGHT('0000' + CAST(p.MaPhien AS varchar(10)), 4),
                   CASE WHEN p.TrangThai = 'HOAN_TAT' THEN 1 ELSE 0 END,
                   p.ThoiDiemKetThuc
            FROM [PhienDauGia] p
            WHERE p.TrangThai IN ('CHO_GIAO_NHAN', 'HOAN_TAT')
              AND p.MaNguoiThangCuoc IS NOT NULL
              AND NOT EXISTS (SELECT 1 FROM [KetQuaDauGia] k WHERE k.MaPhien = p.MaPhien);

            UPDATE [TaiSanThanhLy] SET [HoSoPhapLy] = REPLACE([HoSoPhapLy], '/uploads/documents/', 'documents/') WHERE [HoSoPhapLy] LIKE '%/uploads/documents/%';
            UPDATE [MinhChungGiaoNhan] SET [AnhPhieuGuiHang] = REPLACE([AnhPhieuGuiHang], '/uploads/delivery/', 'delivery/') WHERE [AnhPhieuGuiHang] LIKE '%/uploads/delivery/%';
            UPDATE [MinhChungGiaoNhan] SET [AnhNhanHang] = REPLACE([AnhNhanHang], '/uploads/delivery/', 'delivery/') WHERE [AnhNhanHang] LIKE '%/uploads/delivery/%';
            UPDATE [MinhChungGiaoNhan] SET [AnhHopDongKy] = REPLACE([AnhHopDongKy], '/uploads/delivery/', 'delivery/') WHERE [AnhHopDongKy] LIKE '%/uploads/delivery/%';
            UPDATE [MinhChungGiaoNhan] SET [AnhMinhChungKhieuNai] = REPLACE([AnhMinhChungKhieuNai], '/uploads/delivery/', 'delivery/') WHERE [AnhMinhChungKhieuNai] LIKE '%/uploads/delivery/%';
            UPDATE [YeuCauDoiThongTin] SET [AnhCCCDMatTruocMoi] = REPLACE([AnhCCCDMatTruocMoi], '/uploads/kyc/', 'kyc/') WHERE [AnhCCCDMatTruocMoi] LIKE '%/uploads/kyc/%';
            UPDATE [YeuCauDoiThongTin] SET [AnhCCCDMatSauMoi] = REPLACE([AnhCCCDMatSauMoi], '/uploads/kyc/', 'kyc/') WHERE [AnhCCCDMatSauMoi] LIKE '%/uploads/kyc/%';

            BEGIN TRY ALTER TABLE [NguoiDung] ALTER COLUMN [SoCCCD] nvarchar(50) NULL; END TRY BEGIN CATCH END CATCH;
            IF EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_NguoiDung_SoCCCD' AND object_id = OBJECT_ID('NguoiDung'))
                DROP INDEX [IX_NguoiDung_SoCCCD] ON [NguoiDung];
            CREATE UNIQUE NONCLUSTERED INDEX [IX_NguoiDung_SoCCCD] ON [NguoiDung]([SoCCCD]) WHERE [SoCCCD] IS NOT NULL;
        ";
        context.Database.ExecuteSqlRaw(sqlBatch3);

        // Chỉ khởi tạo tài khoản Quản trị viên mặc định nếu hệ thống chưa có Admin nào (không ghi đè mật khẩu ở các lần chạy sau)
        bool hasAnyAdmin = context.NguoiDungs.Any(u => u.VaiTro == "ADMIN");
        if (!hasAnyAdmin)
        {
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
app.UseStatusCodePagesWithReExecute("/Home/NotFoundPage", "?statusCode={0}");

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
