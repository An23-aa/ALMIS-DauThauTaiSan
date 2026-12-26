using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;
using SanGiaoDichTrungGian.Models;
using SanGiaoDichTrungGian.Services;

namespace SanGiaoDichTrungGian.Models
{
    public class CreateAuctionViewModel
    {
        [Required(ErrorMessage = "Vui lòng nhập tên sản phẩm / tiêu đề")]
        [MaxLength(255)]
        [Display(Name = "Tên sản phẩm / Tiêu đề phiên")]
        public string TieuDe { get; set; } = string.Empty;

        [Required(ErrorMessage = "Vui lòng chọn danh mục")]
        [Display(Name = "Danh mục tài sản")]
        public string DanhMuc { get; set; } = "XE_CO";

        [Required(ErrorMessage = "Vui lòng chọn phân loại kiểm định")]
        [Display(Name = "Phân loại mặt hàng")]
        public string LoaiHangHoa { get; set; } = "GIA_TRI_CAO"; // GIA_TRI_CAO (cần giấy tờ) hoặc DO_SUU_TAM_LUU_NIEM

        [Required(ErrorMessage = "Vui lòng thiết lập điểm tín nhiệm tối thiểu để vào phiên")]
        [Range(1, 7, ErrorMessage = "Điểm tín nhiệm yêu cầu từ 1 đến 7")]
        [Display(Name = "Ngưỡng Điểm Tín Nhiệm yêu cầu (1 - 7)")]
        public int DiemTinNhiemYeuCau { get; set; } = 5;

        [Required(ErrorMessage = "Vui lòng nhập mô tả chi tiết sản phẩm")]
        [Display(Name = "Mô tả tình trạng, nguồn gốc, phụ kiện")]
        public string MoTaChiTiet { get; set; } = string.Empty;

        // TẢI NHIỀU FILE TỪ THIẾT BỊ HOẶC LINK
        [Display(Name = "Tệp ảnh đại diện sản phẩm")]
        public IFormFile? FileAnhDaiDien { get; set; }

        [Display(Name = "Danh sách ảnh sản phẩm tải lên")]
        public List<IFormFile>? FilesHinhAnh { get; set; }

        [MaxLength(500)]
        [Display(Name = "Hình ảnh sản phẩm")]
        public string? HinhAnhDaiDien { get; set; }

        [Display(Name = "Tệp video thực tế sản phẩm")]
        public IFormFile? FileVideo { get; set; }

        [Display(Name = "Danh sách video thực tế tải lên")]
        public List<IFormFile>? FilesVideo { get; set; }

        [MaxLength(500)]
        [Display(Name = "Video thực tế sản phẩm")]
        public string? VideoDemoUrl { get; set; }

        [Display(Name = "Tệp giấy tờ kiểm định / Cà vẹt xe")]
        public IFormFile? FileGiayToKiemDinh { get; set; }

        [Display(Name = "Danh sách giấy tờ kiểm định tải lên")]
        public List<IFormFile>? FilesGiayToKiemDinh { get; set; }

        [MaxLength(500)]
        [Display(Name = "Giấy tờ pháp lý / Cà vẹt xe / Hóa đơn kiểm định nguồn gốc")]
        public string? AnhGiayToKiemDinh { get; set; }

        [Required]
        [Display(Name = "Hình thức đấu giá")]
        public string HinhThucDauGia { get; set; } = "HEN_GIO"; // HEN_GIO hoặc TRUC_TIEP

        [Required(ErrorMessage = "Vui lòng nhập giá khởi điểm")]
        [Range(10000, 10000000000, ErrorMessage = "Giá khởi điểm tối thiểu từ 10.000 VNĐ")]
        [Display(Name = "Giá khởi điểm (VNĐ)")]
        public decimal GiaKhoiDiem { get; set; }

        [Required(ErrorMessage = "Vui lòng nhập bước giá tối thiểu")]
        [Range(10000, 100000000, ErrorMessage = "Bước giá tối thiểu từ 10.000 VNĐ")]
        [Display(Name = "Bước giá tối thiểu (VNĐ)")]
        public decimal BuocGiaToiThieu { get; set; } = 50000m;

        [Display(Name = "Giá mua đứt ngay (Tùy chọn)")]
        public decimal? GiaMuaNgay { get; set; }

        [Required(ErrorMessage = "Vui lòng chọn thời gian diễn ra")]
        [Range(1, 168, ErrorMessage = "Thời gian từ 1 đến 168 giờ (tối đa 7 ngày)")]
        [Display(Name = "Thời lượng phiên (Số giờ)")]
        public int ThoiLuongGio { get; set; } = 24;

        public decimal PhiSanCoDinh { get; set; } = 100000m;
    }

    public class RunnerUpBidderItem
    {
        public int Hang { get; set; }
        public long MaNguoiDau { get; set; }
        public string HoVaTen { get; set; } = string.Empty;
        public string TenAnDanh { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string SoDienThoai { get; set; } = string.Empty;
        public int DiemTinNhiem { get; set; } = 5;
        public decimal GiaCaoNhat { get; set; }
        public DateTime ThoiDiemDat { get; set; }
        public string TrangThai { get; set; } = string.Empty;
        public bool DaHuyQuyen { get; set; }
    }

    public class AuctionRoomViewModel
    {
        public PhienDauGia Phien { get; set; } = null!;
        public TinNhiemNguoiDung? TinNhiemCuaToi { get; set; }
        public int DiemTinNhiemCuaToi { get; set; } = 5;
        public int DiemTinNhiemYeuCau { get; set; } = 5;
        public bool DuDieuKienDatGia { get; set; } = true;

        public decimal HanMucKhaDungCuaToi { get; set; }
        public decimal HanMucDuocBaoLanhCuaToi { get; set; }
        public bool IsSeller { get; set; }
        public bool IsAdminOrMod { get; set; }
        public bool IsCurrentWinner { get; set; }
        public long CurrentUserId { get; set; }
        public List<LuotDauGia> LichSuDauGia { get; set; } = new();
        public List<RunnerUpBidderItem> BangXepHangDoiTac { get; set; } = new();
        public List<TinNhanPhien> LichSuChat { get; set; } = new();
        public List<BaoLanhHanMuc> DanhSachXinBaoLanh { get; set; } = new();
        public BidderRiskAnalysisResult? AiRiskAnalysis { get; set; }
    }

    public class AuctionDeliveryViewModel
    {
        public PhienDauGia Phien { get; set; } = null!;
        public MinhChungGiaoNhan? MinhChung { get; set; }
        public KetQuaDauGia? KetQua { get; set; }
        public bool IsSeller { get; set; }
        public bool IsBuyer { get; set; }
        public bool IsAdmin { get; set; }

        public string DonViVanChuyen { get; set; } = "GIAO_TRUC_TIEP";
        public string MaVanDon { get; set; } = string.Empty;
        public string AnhPhieuGuiHang { get; set; } = string.Empty;
        public string? AnhNhanHang { get; set; }
        public string? GhiChu { get; set; }
    }

    public class AdminApprovalsViewModel
    {
        public List<PhienDauGia> DanhSachPhienChoDuyet { get; set; } = new();
        public List<MinhChungGiaoNhan> DanhSachGiaoNhanChoDuyet { get; set; } = new();
        public List<PhienDauGia> DanhSachPhuLucChoDuyet { get; set; } = new();
        public List<NguoiDung> DanhSachThanhVien { get; set; } = new();
        public List<LichSuTinNhiem> LichSuTinNhiemGanDay { get; set; } = new();
    }
}
