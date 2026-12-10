using System.ComponentModel.DataAnnotations;

namespace SanGiaoDichTrungGian.Models
{
    public class CreateDealViewModel
    {
        [Required(ErrorMessage = "Vui lòng chọn vai trò của bạn trong hợp đồng")]
        public string VaiTroNguoiTao { get; set; } = "SELLER"; // SELLER hoặc BUYER

        [Required(ErrorMessage = "Tiêu đề hợp đồng không được để trống")]
        [MaxLength(255)]
        public string TieuDe { get; set; } = string.Empty;

        [Required]
        public string LoaiTaiSan { get; set; } = "SOURCE_CODE"; // SOURCE_CODE, UI_UX_DESIGN, DEV_SERVICE

        [Required(ErrorMessage = "Mô tả chi tiết yêu cầu/sản phẩm là bắt buộc")]
        public string MoTaYeuCau { get; set; } = string.Empty;

        [Required(ErrorMessage = "Số tiền giao dịch là bắt buộc")]
        [Range(2000, 1000000000, ErrorMessage = "Số tiền hợp đồng tối thiểu 2.000 VNĐ")]
        public decimal TongTien { get; set; } = 2000;

        public string NguoiChiuPhi { get; set; } = "BEN_BAN"; // BEN_BAN, BEN_MUA, CHIA_DOI

        [Range(12, 168, ErrorMessage = "Thời gian kiểm thử từ 12 giờ đến 7 ngày (168 giờ)")]
        public int ThoiGianKiemThuGio { get; set; } = 48;

        [EmailAddress(ErrorMessage = "Email đối tác không hợp lệ")]
        public string? EmailDoiTac { get; set; }
    }

    public class DeliverProductViewModel
    {
        [Required]
        public string DealCode { get; set; } = string.Empty;

        [MaxLength(500)]
        public string? LinkDemoChayThu { get; set; }

        [Required(ErrorMessage = "Tên tệp hoặc link mã nguồn nén là bắt buộc")]
        [MaxLength(500)]
        public string LinkFileMaHoa { get; set; } = string.Empty;

        [Required(ErrorMessage = "Mã băm SHA-256 để đối chiếu toàn vẹn tệp là bắt buộc")]
        [MaxLength(64)]
        public string MaBamSHA256 { get; set; } = string.Empty;

        public string? GhiChuBanGiao { get; set; }
    }

    public class DisputeViewModel
    {
        [Required]
        public string DealCode { get; set; } = string.Empty;

        [Required(ErrorMessage = "Vui lòng nhập lý do mở tranh chấp")]
        [MinLength(10, ErrorMessage = "Lý do khiếu nại tối thiểu 10 ký tự")]
        public string LyDoKhieuNai { get; set; } = string.Empty;
    }
}
