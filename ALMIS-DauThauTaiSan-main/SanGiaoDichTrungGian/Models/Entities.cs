using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SanGiaoDichTrungGian.Models
{
    // 1. BẢNG NGƯỜI DÙNG (USERS) - PHÁP LÝ KYC & XÁC THỰC EMAIL
    [Table("NguoiDung")]
    public class NguoiDung
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public long MaNguoiDung { get; set; }

        [Required(ErrorMessage = "Email là bắt buộc")]
        [MaxLength(255)]
        [EmailAddress(ErrorMessage = "Email không hợp lệ")]
        public string Email { get; set; } = string.Empty;

        // XÁC THỰC EMAIL OTP
        public bool DaXacThucEmail { get; set; } = false;

        [MaxLength(10)]
        public string? MaXacThucEmail { get; set; }

        public DateTime? HanXacThucEmail { get; set; }

        [Required]
        [MaxLength(255)]
        public string MatKhauMaHoa { get; set; } = string.Empty;

        [Required(ErrorMessage = "Họ và tên theo CCCD là bắt buộc")]
        [MaxLength(100)]
        public string HoVaTen { get; set; } = string.Empty;

        [MaxLength(10)]
        public string GioiTinh { get; set; } = "NAM"; // NAM hoặc NU

        [Required(ErrorMessage = "Số điện thoại là bắt buộc")]
        [MaxLength(20)]
        public string SoDienThoai { get; set; } = string.Empty;

        // --- THÔNG TIN ĐỊNH DANH PHÁP LÝ (KYC TÙY CHỌN) ---
        [MaxLength(20)]
        public string? SoCCCD { get; set; }

        public DateTime? NgayCapCCCD { get; set; }

        [MaxLength(150)]
        public string? NoiCapCCCD { get; set; } = "Cục Cảnh sát QLHC về TTXH";

        public DateTime NgaySinh { get; set; }

        [MaxLength(255)]
        public string? DiaChiThuongTru { get; set; }

        // Ảnh eKYC 2 mặt thẻ CCCD
        [MaxLength(500)]
        public string? AnhCCCDMatTruoc { get; set; }

        [MaxLength(500)]
        public string? AnhCCCDMatSau { get; set; }

        // --- THÔNG TIN TÀI KHOẢN NGÂN HÀNG (LIÊN KẾT SAU KHI VÀO WEB) ---
        [MaxLength(100)]
        public string? TenNganHang { get; set; }

        [MaxLength(50)]
        public string? SoTaiKhoanNganHang { get; set; }

        [MaxLength(100)]
        public string? TenChuTaiKhoan { get; set; }

        [MaxLength(30)]
        public string TrangThaiKYC { get; set; } = "CHUA_LIEN_KET_NGAN_HANG"; // CHUA_XAC_THUC, CHO_DUYET, DA_XAC_THUC

        [MaxLength(20)]
        public string VaiTro { get; set; } = "USER"; // Tất cả là Người dùng

        [Column(TypeName = "decimal(3,2)")]
        public decimal DiemUyTin { get; set; } = 5.0m;

        [MaxLength(45)]
        public string? LastLoginIP { get; set; }

        public bool IsBlocked { get; set; } = false;

        [MaxLength(255)]
        public string? LyDoKhoa { get; set; }

        public DateTime NgayTao { get; set; } = DateTime.UtcNow;

        public virtual ViTien? ViTien { get; set; }
        public virtual TinNhiemNguoiDung? TinNhiem { get; set; }
    }

    // 2. BẢNG VÍ TIỀN (WALLETS)
    [Table("ViTien")]
    public class ViTien
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public long MaVi { get; set; }

        [Required]
        public long MaNguoiDung { get; set; }

        [ForeignKey("MaNguoiDung")]
        public virtual NguoiDung? NguoiDung { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal SoDuKhaDung { get; set; } = 0;

        [Column(TypeName = "decimal(18,2)")]
        public decimal SoDuTamKhoa { get; set; } = 0;

        [MaxLength(10)]
        public string DonViTienTe { get; set; } = "VND";

        public DateTime NgayCapNhat { get; set; } = DateTime.UtcNow;

        public virtual ICollection<BienDongSoCai> DanhSachBienDong { get; set; } = new List<BienDongSoCai>();
    }

    // 3. BẢNG HỢP ĐỒNG KÝ QUỸ (ESCROW DEALS & HỢP ĐỒNG PHÁP LÝ ĐIỆN TỬ TRÊN 1 TRIỆU)
    [Table("HopDong")]
    public class HopDong
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public long MaHopDong { get; set; }

        [Required]
        [MaxLength(50)]
        public string MaLinkGiaoDich { get; set; } = string.Empty;

        // Người tạo hợp đồng
        public long MaNguoiTao { get; set; }
        [ForeignKey("MaNguoiTao")]
        public virtual NguoiDung? NguoiTao { get; set; }

        [MaxLength(20)]
        public string VaiTroNguoiTao { get; set; } = "SELLER"; // SELLER hoặc BUYER

        // Hai bên tham gia
        public long? MaNguoiMua { get; set; }
        [ForeignKey("MaNguoiMua")]
        public virtual NguoiDung? NguoiMua { get; set; }

        public long? MaNguoiBan { get; set; }
        [ForeignKey("MaNguoiBan")]
        public virtual NguoiDung? NguoiBan { get; set; }

        [MaxLength(255)]
        public string? EmailDoiTac { get; set; }

        [Required]
        [MaxLength(255)]
        public string TieuDe { get; set; } = string.Empty;

        [MaxLength(50)]
        public string LoaiTaiSan { get; set; } = "SOURCE_CODE"; // SOURCE_CODE, UI_UX_DESIGN, DEV_SERVICE

        public string? MoTaYeuCau { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal TongTien { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal PhiSan { get; set; }

        [MaxLength(20)]
        public string NguoiChiuPhi { get; set; } = "BEN_BAN"; // BEN_BAN, BEN_MUA, CHIA_DOI

        public int ThoiGianKiemThuGio { get; set; } = 48;

        // --- QUY ĐỊNH HỢP ĐỒNG ĐIỆN TỬ PHÁP LÝ (BẮT BUỘC KHI GIAO DỊCH TRÊN 1 TRIỆU ĐỒNG) ---
        public bool YeuCauHopDongPhapLy { get; set; } = false;

        public bool DaKyHopDongBenMua { get; set; } = false;
        public DateTime? ThoiDiemKyBenMua { get; set; }

        public bool DaKyHopDongBenBan { get; set; } = false;
        public DateTime? ThoiDiemKyBenBan { get; set; }

        public string? NoiDungHopDongPhapLy { get; set; }

        [MaxLength(30)]
        public string TrangThai { get; set; } = "CHO_KHOA_QUY"; 
        // CHO_KY_HOP_DONG: Chờ 2 bên ký điện tử (nếu trên 1 triệu)
        // CHO_KHOA_QUY: Đang chờ bên mua nạp tiền ký quỹ
        // DANG_THUC_HIEN: Tiền đã ký quỹ trong két, bên bán tiến hành giao hàng/code
        // CHO_NGHIEM_THU: Bên bán đã giao code/demo, bên mua đang trong thời gian 48h kiểm thử
        // HOAN_TAT: Bên mua nghiệm thu hoặc hết 48h tự động giải ngân cho bên bán
        // TRANH_CHAP: Đang mở khiếu nại tranh chấp
        // DA_HUY: Hợp đồng bị hủy

        public DateTime? NgayKhoaQuy { get; set; }
        public DateTime? HanTuDongNghiemThu { get; set; }
        public DateTime NgayTao { get; set; } = DateTime.UtcNow;

        public virtual ICollection<BanGiaoSanPham> DanhSachBanGiao { get; set; } = new List<BanGiaoSanPham>();
        public virtual TranhChap? TranhChap { get; set; }
    }

    // 4. BẢNG BÀN GIAO SẢN PHẨM (DEAL_DELIVERIES)
    [Table("BanGiaoSanPham")]
    public class BanGiaoSanPham
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public long MaBanGiao { get; set; }

        public long MaHopDong { get; set; }
        [ForeignKey("MaHopDong")]
        public virtual HopDong? HopDong { get; set; }

        public int LanChinhSua { get; set; } = 1;

        [MaxLength(500)]
        public string? LinkDemoChayThu { get; set; }

        [MaxLength(500)]
        public string? LinkFileMaHoa { get; set; }

        [MaxLength(64)]
        public string? MaBamSHA256 { get; set; }

        public bool DaMoKhoaTai { get; set; } = false;

        public string? GhiChuBanGiao { get; set; }

        public DateTime ThoiDiemBanGiao { get; set; } = DateTime.UtcNow;
    }

    // 5. BẢNG TRANH CHẤP (DISPUTES)
    [Table("TranhChap")]
    public class TranhChap
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public long MaTranhChap { get; set; }

        public long MaHopDong { get; set; }
        [ForeignKey("MaHopDong")]
        public virtual HopDong? HopDong { get; set; }

        public long MaNguoiKhieuNai { get; set; }
        [ForeignKey("MaNguoiKhieuNai")]
        public virtual NguoiDung? NguoiKhieuNai { get; set; }

        public long? MaTrongTai { get; set; }
        [ForeignKey("MaTrongTai")]
        public virtual NguoiDung? TrongTai { get; set; }

        public string LyDoKhieuNai { get; set; } = string.Empty;

        [MaxLength(30)]
        public string HuongGiaiQuyet { get; set; } = "DANG_XU_LY";

        [Column(TypeName = "decimal(18,2)")]
        public decimal SoTienHoan { get; set; } = 0;

        [MaxLength(30)]
        public string TrangThai { get; set; } = "MO";

        public DateTime NgayTao { get; set; } = DateTime.UtcNow;

        public virtual ICollection<BangChungTranhChap> DanhSachBangChung { get; set; } = new List<BangChungTranhChap>();
    }

    // 6. BẢNG BẰNG CHỨNG TRANH CHẤP (DISPUTE_EVIDENCES)
    [Table("BangChungTranhChap")]
    public class BangChungTranhChap
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public long MaBangChung { get; set; }

        public long MaTranhChap { get; set; }
        [ForeignKey("MaTranhChap")]
        public virtual TranhChap? TranhChap { get; set; }

        public long MaNguoiTaiLen { get; set; }
        [ForeignKey("MaNguoiTaiLen")]
        public virtual NguoiDung? NguoiTaiLen { get; set; }

        [MaxLength(500)]
        public string DuongDanTep { get; set; } = string.Empty;

        [MaxLength(20)]
        public string LoaiTep { get; set; } = "ANH";

        public DateTime NgayTaiLen { get; set; } = DateTime.UtcNow;
    }

    // 7. BẢNG BIẾN ĐỘNG SỔ CÁI (LEDGER_TRANSACTIONS)
    [Table("BienDongSoCai")]
    public class BienDongSoCai
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public long MaGiaoDich { get; set; }

        public long MaVi { get; set; }
        [ForeignKey("MaVi")]
        public virtual ViTien? ViTien { get; set; }

        public long? MaHopDong { get; set; }
        [ForeignKey("MaHopDong")]
        public virtual HopDong? HopDong { get; set; }

        [MaxLength(30)]
        public string LoaiBienDong { get; set; } = string.Empty;

        [Column(TypeName = "decimal(18,2)")]
        public decimal SoTien { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal SoDuSau { get; set; }

        [MaxLength(255)]
        public string? GhiChu { get; set; }

        public DateTime ThoiDiemTao { get; set; } = DateTime.UtcNow;
    }

    // 8. BẢNG NHẬT KÝ HỆ THỐNG (AUDIT_LOGS)
    [Table("NhatKyHeThong")]
    public class NhatKyHeThong
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public long MaNhatKy { get; set; }

        public long? MaNguoiThucHien { get; set; }
        [ForeignKey("MaNguoiThucHien")]
        public virtual NguoiDung? NguoiThucHien { get; set; }

        [MaxLength(50)]
        public string HanhDong { get; set; } = string.Empty;

        [MaxLength(50)]
        public string DoiTuongTacDong { get; set; } = string.Empty;

        public long? MaDoiTuong { get; set; }

        [MaxLength(45)]
        public string? DiaChiIP { get; set; }

        public string? DuLieuCu { get; set; }

        public DateTime ThoiGianGhi { get; set; } = DateTime.UtcNow;
    }

    // 9. BẢNG YÊU CẦU THAY ĐỔI THÔNG TIN TÀI KHOẢN (CẦN ADMIN DUYỆT)
    [Table("YeuCauDoiThongTin")]
    public class YeuCauDoiThongTin
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public long MaYeuCau { get; set; }

        public long MaNguoiDung { get; set; }

        [ForeignKey("MaNguoiDung")]
        public virtual NguoiDung? NguoiDung { get; set; }

        [Required(ErrorMessage = "Họ và tên mới là bắt buộc")]
        [MaxLength(100)]
        public string HoVaTenMoi { get; set; } = string.Empty;

        [Required(ErrorMessage = "Số điện thoại mới là bắt buộc")]
        [MaxLength(20)]
        public string SoDienThoaiMoi { get; set; } = string.Empty;

        [Required(ErrorMessage = "Số CCCD mới là bắt buộc")]
        [MaxLength(12)]
        public string SoCCCDMoi { get; set; } = string.Empty;

        public DateTime NgaySinhMoi { get; set; }

        [MaxLength(150)]
        public string? NoiCapCCCDMoi { get; set; }

        [MaxLength(255)]
        public string? DiaChiThuongTruMoi { get; set; }

        [MaxLength(100)]
        public string? TenNganHangMoi { get; set; }

        [MaxLength(50)]
        public string? SoTaiKhoanNganHangMoi { get; set; }

        [MaxLength(100)]
        public string? TenChuTaiKhoanMoi { get; set; }

        [Required(ErrorMessage = "Vui lòng nhập lý do thay đổi thông tin định danh")]
        [MaxLength(500)]
        public string LyDoThayDoi { get; set; } = string.Empty;

        [MaxLength(500)]
        public string? AnhCCCDMatTruocMoi { get; set; }

        [MaxLength(500)]
        public string? AnhCCCDMatSauMoi { get; set; }

        [MaxLength(20)]
        public string TrangThai { get; set; } = "CHO_DUYET"; // CHO_DUYET, DA_DUYET, TU_CHOI, DA_HUY

        public DateTime ThoiDiemTao { get; set; } = DateTime.UtcNow;

        public DateTime? ThoiDiemDuyet { get; set; }

        public long? MaAdminDuyet { get; set; }

        [MaxLength(500)]
        public string? GhiChuAdmin { get; set; }
    }

    // 10. BẢNG YÊU CẦU RÚT TIỀN (WITHDRAWAL REQUESTS - ADMIN DUYỆT & QUÉT MÃ GIẢI NGÂN)
    [Table("YeuCauRutTien")]
    public class YeuCauRutTien
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public long MaYeuCau { get; set; }

        public long MaNguoiDung { get; set; }

        [ForeignKey("MaNguoiDung")]
        public virtual NguoiDung? NguoiDung { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal SoTien { get; set; }

        [MaxLength(20)]
        public string PhuongThuc { get; set; } = "MOMO"; // MOMO, BANK

        [MaxLength(20)]
        public string? SoDienThoaiMoMo { get; set; }

        [MaxLength(100)]
        public string? TenChuMoMo { get; set; }

        [MaxLength(100)]
        public string? TenNganHang { get; set; }

        [MaxLength(50)]
        public string? SoTaiKhoanNganHang { get; set; }

        [MaxLength(100)]
        public string? TenChuTaiKhoan { get; set; }

        [MaxLength(100)]
        public string NoiDungChuyenKhoan { get; set; } = string.Empty;

        [MaxLength(500)]
        public string? QrUrl { get; set; }

        [MaxLength(30)]
        public string TrangThai { get; set; } = "CHO_DUYET"; // CHO_DUYET, DA_GIAI_NGAN, TU_CHOI

        public DateTime ThoiDiemTao { get; set; } = DateTime.UtcNow;

        public DateTime? ThoiDiemDuyet { get; set; }

        public long? MaAdminDuyet { get; set; }

        [MaxLength(500)]
        public string? GhiChuAdmin { get; set; }
    }

    // 11. BẢNG TÍN NHIỆM & HẠN MỨC ĐẤU GIÁ NGƯỜI DÙNG (USER_CREDIT_REPUTATION)
    [Table("TinNhiemNguoiDung")]
    public class TinNhiemNguoiDung
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public long MaTinNhiem { get; set; }

        public long MaNguoiDung { get; set; }
        [ForeignKey("MaNguoiDung")]
        public virtual NguoiDung? NguoiDung { get; set; }

        // ĐIỂM TÍN NHIỆM THAM GIA PHIÊN ĐẤU GIÁ (THANG 1 - 7, MẶC ĐỊNH LÀ 5)
        [Range(1, 7)]
        public int DiemTinNhiem { get; set; } = 5;

        [Column(TypeName = "decimal(18,2)")]
        public decimal HanMucKhaDung { get; set; } = 20000000m; // Mặc định 20 triệu ảo

        [Column(TypeName = "decimal(18,2)")]
        public decimal HanMucTamKhoa { get; set; } = 0m; // Bị giữ khi đang dẫn đầu phiên

        [Column(TypeName = "decimal(18,2)")]
        public decimal TongHanMuc { get; set; } = 20000000m;

        public int DiemUyTin { get; set; } = 50; // Thang 0 - 100

        public int SoDonThanhCong { get; set; } = 0;

        public int SoLanBungKeo { get; set; } = 0;

        public bool IsBlacklisted { get; set; } = false;

        [MaxLength(255)]
        public string? LyDoKhoa { get; set; }

        public DateTime NgayCapNhat { get; set; } = DateTime.UtcNow;
    }

    // 12. BẢNG PHIÊN ĐẤU GIÁ (AUCTION_SESSIONS)
    [Table("PhienDauGia")]
    public class PhienDauGia
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public long MaPhien { get; set; }

        public long MaNguoiBan { get; set; }
        [ForeignKey("MaNguoiBan")]
        public virtual NguoiDung? NguoiBan { get; set; }

        [Required(ErrorMessage = "Tiêu đề phiên đấu giá là bắt buộc")]
        [MaxLength(255)]
        public string TieuDe { get; set; } = string.Empty;

        public string? MoTaChiTiet { get; set; }

        [MaxLength(50)]
        public string DanhMuc { get; set; } = "CONG_NGHE"; // XE_CO, CONG_NGHE, DONG_HO_TRANG_SUC, DO_CO, KHAC

        [MaxLength(50)]
        public string LoaiHangHoa { get; set; } = "GIA_TRI_CAO"; // GIA_TRI_CAO hoặc DO_SUU_TAM_LUU_NIEM

        [Range(1, 7)]
        public int DiemTinNhiemYeuCau { get; set; } = 5; // Mặc định 5, người bán có thể chọn 5, 6, 7

        [Column(TypeName = "decimal(18,2)")]
        public decimal PhiSan { get; set; } = 100000m; // Phí sàn cố định 100.000 VNĐ

        [MaxLength(30)]
        public string TrangThaiThanhToanPhi { get; set; } = "CHUA_THANH_TOAN"; // CHUA_THANH_TOAN, DA_THANH_TOAN

        [MaxLength(50)]
        public string? MaGiaoDichPhi { get; set; }

        public string? AnhGiayToKiemDinh { get; set; }

        [MaxLength(30)]
        public string TrangThaiKiemDuyet { get; set; } = "CHO_THANH_TOAN_PHI"; // CHO_THANH_TOAN_PHI, CHO_ADMIN_DUYET, DA_DUYET_LEN_SAN, TU_CHOI

        [MaxLength(500)]
        public string? GhiChuKiemDuyet { get; set; } // XE_CO, CONG_NGHE, DONG_HO_TRANG_SUC, DO_CO, KHAC

        [MaxLength(500)]
        public string? HinhAnhDaiDien { get; set; }

        public string? DanhSachHinhAnh { get; set; }

        [MaxLength(500)]
        public string? VideoDemoUrl { get; set; }

        public string? DanhSachVideo { get; set; }

        [NotMapped]
        public List<string> DanhSachHinhAnhList
        {
            get
            {
                var list = new List<string>();
                if (!string.IsNullOrEmpty(DanhSachHinhAnh))
                {
                    try
                    {
                        var parsed = System.Text.Json.JsonSerializer.Deserialize<List<string>>(DanhSachHinhAnh);
                        if (parsed != null) list.AddRange(parsed);
                    }
                    catch { }
                }
                if (list.Count == 0 && !string.IsNullOrEmpty(HinhAnhDaiDien))
                {
                    list.Add(HinhAnhDaiDien);
                }
                return list;
            }
        }

        [NotMapped]
        public List<string> DanhSachVideoList
        {
            get
            {
                var list = new List<string>();
                if (!string.IsNullOrEmpty(DanhSachVideo))
                {
                    try
                    {
                        var parsed = System.Text.Json.JsonSerializer.Deserialize<List<string>>(DanhSachVideo);
                        if (parsed != null) list.AddRange(parsed);
                    }
                    catch { }
                }
                if (list.Count == 0 && !string.IsNullOrEmpty(VideoDemoUrl))
                {
                    list.Add(VideoDemoUrl);
                }
                return list;
            }
        }

        [NotMapped]
        public List<string> AnhGiayToKiemDinhList
        {
            get
            {
                var list = new List<string>();
                if (!string.IsNullOrEmpty(AnhGiayToKiemDinh))
                {
                    if (AnhGiayToKiemDinh.TrimStart().StartsWith("["))
                    {
                        try
                        {
                            var parsed = System.Text.Json.JsonSerializer.Deserialize<List<string>>(AnhGiayToKiemDinh);
                            if (parsed != null) list.AddRange(parsed.Where(s => !string.IsNullOrWhiteSpace(s)));
                        }
                        catch { }
                    }
                    if (list.Count == 0 && !string.IsNullOrWhiteSpace(AnhGiayToKiemDinh))
                    {
                        list.Add(AnhGiayToKiemDinh);
                    }
                }
                return list;
            }
        }

        [MaxLength(20)]
        public string HinhThucDauGia { get; set; } = "HEN_GIO"; // HEN_GIO (Timed) hoặc TRUC_TIEP (Live)

        [Column(TypeName = "decimal(18,2)")]
        public decimal GiaKhoiDiem { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal BuocGiaToiThieu { get; set; } = 50000m;

        [Column(TypeName = "decimal(18,2)")]
        public decimal? GiaMuaNgay { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal GiaHienTai { get; set; }

        public long? MaNguoiThangCuoc { get; set; }
        [ForeignKey("MaNguoiThangCuoc")]
        public virtual NguoiDung? NguoiThangCuoc { get; set; }

        public DateTime ThoiDiemBatDau { get; set; } = DateTime.UtcNow;

        public DateTime ThoiDiemKetThuc { get; set; }

        [MaxLength(30)]
        public string TrangThai { get; set; } = "DANG_DIEN_RA"; 
        // SAP_DIEN_RA, DANG_DIEN_RA, CHO_GIAO_NHAN, HOAN_TAT, THAT_BAI_BUNG_KEO, DA_HUY

        public int TongLuotDau { get; set; } = 0;

        public DateTime NgayTao { get; set; } = DateTime.UtcNow;

        public virtual ICollection<LuotDauGia> DanhSachLuotDau { get; set; } = new List<LuotDauGia>();
        public virtual ICollection<BaoLanhHanMuc> DanhSachBaoLanh { get; set; } = new List<BaoLanhHanMuc>();
        public virtual ICollection<TinNhanPhien> DanhSachTinNhan { get; set; } = new List<TinNhanPhien>();
        public virtual MinhChungGiaoNhan? MinhChungGiaoNhan { get; set; }
    }

    // 13. BẢNG LƯỢT ĐẶT GIÁ (AUCTION_BIDS)
    [Table("LuotDauGia")]
    public class LuotDauGia
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public long MaLuotDau { get; set; }

        public long MaPhien { get; set; }
        [ForeignKey("MaPhien")]
        public virtual PhienDauGia? PhienDauGia { get; set; }

        public long MaNguoiDau { get; set; }
        [ForeignKey("MaNguoiDau")]
        public virtual NguoiDung? NguoiDau { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal GiaDau { get; set; }

        public DateTime ThoiDiemDau { get; set; } = DateTime.UtcNow;

        [MaxLength(45)]
        public string? DiaChiIP { get; set; }

        [MaxLength(20)]
        public string TrangThai { get; set; } = "DANG_DAN_DAU"; // DANG_DAN_DAU, BI_VUOT_GIA, THANG_CUOC, HUY_BO
    }

    // 14. BẢNG BẢO LÃNH HẠN MỨC TỪ NGƯỜI BÁN (SELLER_CREDIT_VOUCHERS)
    [Table("BaoLanhHanMuc")]
    public class BaoLanhHanMuc
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public long MaBaoLanh { get; set; }

        public long MaPhien { get; set; }
        [ForeignKey("MaPhien")]
        public virtual PhienDauGia? PhienDauGia { get; set; }

        public long MaNguoiBan { get; set; }
        [ForeignKey("MaNguoiBan")]
        public virtual NguoiDung? NguoiBan { get; set; }

        public long MaNguoiDuocBaoLanh { get; set; }
        [ForeignKey("MaNguoiDuocBaoLanh")]
        public virtual NguoiDung? NguoiDuocBaoLanh { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal SoTienBaoLanhThem { get; set; }

        [MaxLength(255)]
        public string? GhiChuLyDo { get; set; }

        [MaxLength(20)]
        public string TrangThai { get; set; } = "CHO_DUYET"; // CHO_DUYET, DA_DUYET, TU_CHOI

        public DateTime ThoiDiemYeuCau { get; set; } = DateTime.UtcNow;

        public DateTime? ThoiDiemDuyet { get; set; }
    }

    // 15. BẢNG MINH CHỨNG GIAO NHẬN VẬN CHUYỂN (PROOF_OF_DELIVERY - POD)
    [Table("MinhChungGiaoNhan")]
    public class MinhChungGiaoNhan
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public long MaMinhChung { get; set; }

        public long MaPhien { get; set; }
        [ForeignKey("MaPhien")]
        public virtual PhienDauGia? PhienDauGia { get; set; }

        [MaxLength(100)]
        public string DonViVanChuyen { get; set; } = "VIETTEL_POST"; // VIETTEL_POST, GHTK, GHN, GIAO_TRUC_TIEP

        [MaxLength(50)]
        public string? MaVanDon { get; set; }

        [MaxLength(500)]
        public string? AnhPhieuGuiHang { get; set; }

        [MaxLength(500)]
        public string? AnhNhanHang { get; set; }

        public bool NguoiBanXacNhan { get; set; } = false;

        public bool NguoiMuaXacNhan { get; set; } = false;

        [MaxLength(30)]
        public string TrangThai { get; set; } = "CHO_GIAO_HANG";

        [MaxLength(30)]
        public string TrangThaiAdminDuyet { get; set; } = "CHO_ADMIN_DUYET"; // CHO_ADMIN_DUYET, DA_DUYET_TANG_DIEM, BAC_BO_BUNG_KEO

        [MaxLength(500)]
        public string? AdminGhiChu { get; set; }

        public DateTime? NgayAdminDuyet { get; set; } // CHO_GIAO_HANG, CHO_XAC_NHAN, HOAN_TAT_HOP_LE, KHIEU_NAI_BUNG_KEO

        public string? GhiChu { get; set; }

        public DateTime NgayTao { get; set; } = DateTime.UtcNow;

        public DateTime? NgayHoanTat { get; set; }
    }

    // 16. BẢNG TIN NHẮN PHÒNG ĐẤU GIÁ (AUCTION_ROOM_MESSAGES)
    [Table("TinNhanPhien")]
    public class TinNhanPhien
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public long MaTinNhan { get; set; }

        public long MaPhien { get; set; }
        [ForeignKey("MaPhien")]
        public virtual PhienDauGia? PhienDauGia { get; set; }

        public long? MaNguoiGui { get; set; }
        [ForeignKey("MaNguoiGui")]
        public virtual NguoiDung? NguoiGui { get; set; }

        [MaxLength(100)]
        public string TenNguoiGui { get; set; } = string.Empty;

        [MaxLength(500)]
        public string NoiDung { get; set; } = string.Empty;

        [MaxLength(20)]
        public string LoaiTinNhan { get; set; } = "CHAT"; // CHAT, DAT_GIA, HE_THONG, AI_CANH_BAO

        public DateTime ThoiGianGui { get; set; } = DateTime.UtcNow;
    }

    // 17. BẢNG TIN NHẮN CHAT CHUNG TOÀN SÀN (GLOBAL_CHAT_MESSAGES)
    [Table("TinNhanChung")]
    public class TinNhanChung
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public long MaTinNhan { get; set; }

        public long? MaNguoiGui { get; set; }
        [ForeignKey("MaNguoiGui")]
        public virtual NguoiDung? NguoiGui { get; set; }

        [MaxLength(100)]
        public string TenNguoiGui { get; set; } = string.Empty;

        [MaxLength(20)]
        public string VaiTro { get; set; } = "USER";

        public int DiemTinNhiem { get; set; } = 5;

        [MaxLength(500)]
        public string NoiDung { get; set; } = string.Empty;

        public DateTime ThoiGianGui { get; set; } = DateTime.UtcNow;
    }
}
