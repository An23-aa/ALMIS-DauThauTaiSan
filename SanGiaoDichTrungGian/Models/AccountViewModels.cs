using System.ComponentModel.DataAnnotations;

namespace SanGiaoDichTrungGian.Models
{
    // Đăng ký tài khoản nhanh (Không bắt buộc KYC CCCD)
    public class RegisterViewModel
    {
        [Required(ErrorMessage = "Họ và tên là bắt buộc")]
        [MaxLength(100, ErrorMessage = "Họ và tên tối đa 100 ký tự")]
        public string HoVaTen { get; set; } = string.Empty;

        [Required(ErrorMessage = "Email là bắt buộc để đăng nhập và nhận thông báo")]
        [EmailAddress(ErrorMessage = "Địa chỉ Email không đúng định dạng")]
        public string Email { get; set; } = string.Empty;

        [Required(ErrorMessage = "Số điện thoại là bắt buộc")]
        [RegularExpression(@"^0[0-9]{9}$", ErrorMessage = "Số điện thoại phải gồm 10 chữ số bắt đầu bằng 0")]
        public string SoDienThoai { get; set; } = string.Empty;

        [Required(ErrorMessage = "Mật khẩu là bắt buộc")]
        [MinLength(6, ErrorMessage = "Mật khẩu bảo mật tối thiểu 6 ký tự")]
        [DataType(DataType.Password)]
        public string Password { get; set; } = string.Empty;

        [Required(ErrorMessage = "Vui lòng nhập lại mật khẩu xác nhận")]
        [DataType(DataType.Password)]
        [Compare("Password", ErrorMessage = "Mật khẩu xác nhận không trùng khớp")]
        public string ConfirmPassword { get; set; } = string.Empty;

        public string GioiTinh { get; set; } = "NAM"; // NAM hoặc NU
        public string? SoCCCD { get; set; }
        public DateTime? NgaySinh { get; set; } = new DateTime(2000, 1, 1);
        public string? DiaChiThuongTru { get; set; }
    }

    // Xác thực OTP gửi về Gmail
    public class VerifyEmailViewModel
    {
        [Required]
        public string Email { get; set; } = string.Empty;

        [Required(ErrorMessage = "Vui lòng nhập mã OTP 6 chữ số")]
        [RegularExpression(@"^[0-9]{6}$", ErrorMessage = "Mã OTP gồm đúng 6 chữ số")]
        public string OtpCode { get; set; } = string.Empty;
    }

    // Liên kết tài khoản ngân hàng thụ hưởng sau khi đã vào web
    public class LinkBankAccountViewModel
    {
        [Required(ErrorMessage = "Vui lòng chọn ngân hàng thụ hưởng")]
        public string TenNganHang { get; set; } = "Vietcombank";

        [Required(ErrorMessage = "Số tài khoản ngân hàng là bắt buộc")]
        public string SoTaiKhoanNganHang { get; set; } = string.Empty;

        [Required(ErrorMessage = "Tên chủ tài khoản ngân hàng là bắt buộc")]
        public string TenChuTaiKhoan { get; set; } = string.Empty;
    }

    public class LoginViewModel
    {
        [Required(ErrorMessage = "Vui lòng nhập Email")]
        [EmailAddress(ErrorMessage = "Email không hợp lệ")]
        public string Email { get; set; } = string.Empty;

        [Required(ErrorMessage = "Vui lòng nhập mật khẩu")]
        [DataType(DataType.Password)]
        public string Password { get; set; } = string.Empty;

        public bool RememberMe { get; set; } = true;
    }

    // ViewModel cho người dùng gửi yêu cầu thay đổi thông tin hồ sơ KYC
    public class RequestProfileUpdateViewModel
    {
        [Required(ErrorMessage = "Họ và tên theo CCCD là bắt buộc")]
        [MaxLength(100)]
        public string HoVaTen { get; set; } = string.Empty;

        [Required(ErrorMessage = "Số điện thoại là bắt buộc")]
        [RegularExpression(@"^0[0-9]{9}$", ErrorMessage = "Số điện thoại phải gồm 10 chữ số bắt đầu bằng 0")]
        public string SoDienThoai { get; set; } = string.Empty;

        [Required(ErrorMessage = "Số CCCD là bắt buộc")]
        [RegularExpression(@"^[0-9]{12}$", ErrorMessage = "Số CCCD phải chuẩn 12 chữ số theo quy chuẩn Bộ Công An")]
        public string SoCCCD { get; set; } = string.Empty;

        [Required(ErrorMessage = "Ngày sinh là bắt buộc")]
        public DateTime NgaySinh { get; set; }

        public string? NoiCapCCCD { get; set; }

        public string? DiaChiThuongTru { get; set; }

        public string? TenNganHang { get; set; }

        public string? SoTaiKhoanNganHang { get; set; }

        public string? TenChuTaiKhoan { get; set; }

        [Required(ErrorMessage = "Vui lòng nêu rõ lý do bạn cần thay đổi thông tin định danh")]
        [MaxLength(500, ErrorMessage = "Lý do tối đa 500 ký tự")]
        public string LyDoThayDoi { get; set; } = string.Empty;

        public IFormFile? FileAnhCCCDMatTruoc { get; set; }
        public IFormFile? FileAnhCCCDMatSau { get; set; }
    }

    public class ForgotPasswordViewModel
    {
        [Required(ErrorMessage = "Vui lòng nhập Email để nhận mã xác thực đặt lại mật khẩu")]
        [EmailAddress(ErrorMessage = "Địa chỉ Email không đúng định dạng")]
        public string Email { get; set; } = string.Empty;
    }

    public class ResetPasswordViewModel
    {
        [Required]
        [EmailAddress]
        public string Email { get; set; } = string.Empty;

        [Required(ErrorMessage = "Vui lòng nhập mã OTP 6 chữ số")]
        [RegularExpression(@"^[0-9]{6}$", ErrorMessage = "Mã OTP gồm đúng 6 chữ số")]
        public string OtpCode { get; set; } = string.Empty;

        [Required(ErrorMessage = "Vui lòng nhập mật khẩu mới")]
        [MinLength(6, ErrorMessage = "Mật khẩu bảo mật tối thiểu 6 ký tự")]
        [DataType(DataType.Password)]
        public string NewPassword { get; set; } = string.Empty;

        [Required(ErrorMessage = "Vui lòng xác nhận mật khẩu mới")]
        [DataType(DataType.Password)]
        [Compare("NewPassword", ErrorMessage = "Mật khẩu xác nhận không trùng khớp")]
        public string ConfirmPassword { get; set; } = string.Empty;
    }
}
