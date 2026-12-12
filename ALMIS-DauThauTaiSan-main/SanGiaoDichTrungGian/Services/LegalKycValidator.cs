using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace SanGiaoDichTrungGian.Services
{
    public static class LegalKycValidator
    {
        // Danh sách các tên miền email rác / mail tạm 10 phút (Disposable Email Providers)
        private static readonly HashSet<string> DisposableDomains = new(StringComparer.OrdinalIgnoreCase)
        {
            "tempmail.com", "temp-mail.org", "10minutemail.com", "10minutemail.net",
            "guerrillamail.com", "guerrillamail.net", "guerrillamail.biz", "guerrillamailblock.com",
            "mailinator.com", "yopmail.com", "yopmail.fr", "yopmail.net",
            "trashmail.com", "trashmail.net", "sharklasers.com", "getairmail.com",
            "dispostable.com", "throwawaymail.com", "mohmal.com", "crazymailing.com",
            "maildrop.cc", "inboxkitten.com", "fakeinbox.com", "mytemp.email",
            "generator.email", "fakemailgenerator.com", "emailondeck.com", "tempail.com",
            "burnermail.io", "nada.ltd", "getnada.com", "abovethecloud.com"
        };

        // Bảng mã 63 Tỉnh/Thành phố trực thuộc Trung ương theo quy chuẩn Bộ Công An
        private static readonly Dictionary<string, string> ValidProvinces = new()
        {
            { "001", "Hà Nội" }, { "002", "Hà Giang" }, { "004", "Cao Bằng" }, { "006", "Bắc Kạn" },
            { "008", "Tuyên Quang" }, { "010", "Lào Cai" }, { "011", "Điện Biên" }, { "012", "Lai Châu" },
            { "014", "Sơn La" }, { "015", "Yên Bái" }, { "017", "Hòa Bình" }, { "019", "Thái Nguyên" },
            { "020", "Lạng Sơn" }, { "022", "Quảng Ninh" }, { "024", "Bắc Giang" }, { "025", "Phú Thọ" },
            { "026", "Vĩnh Phúc" }, { "027", "Bắc Ninh" }, { "030", "Hải Dương" }, { "031", "Hải Phòng" },
            { "033", "Hưng Yên" }, { "034", "Thái Bình" }, { "035", "Hà Nam" }, { "036", "Nam Định" },
            { "037", "Ninh Bình" }, { "038", "Thanh Hóa" }, { "040", "Nghệ An" }, { "042", "Hà Tĩnh" },
            { "044", "Quảng Bình" }, { "045", "Quảng Trị" }, { "046", "Thừa Thiên Huế" }, { "048", "Đà Nẵng" },
            { "049", "Quảng Nam" }, { "051", "Quảng Ngãi" }, { "052", "Bình Định" }, { "054", "Phú Yên" },
            { "056", "Khánh Hòa" }, { "058", "Ninh Thuận" }, { "060", "Bình Thuận" }, { "062", "Kon Tum" },
            { "064", "Gia Lai" }, { "066", "Đắk Lắk" }, { "067", "Đắk Nông" }, { "068", "Lâm Đồng" },
            { "070", "Bình Phước" }, { "072", "Tây Ninh" }, { "074", "Bình Dương" }, { "075", "Đồng Nai" },
            { "077", "Bà Rịa - Vũng Tàu" }, { "079", "TP. Hồ Chí Minh" }, { "080", "Long An" },
            { "082", "Tiền Giang" }, { "083", "Bến Tre" }, { "084", "Trà Vinh" }, { "086", "Vĩnh Long" },
            { "087", "Đồng Tháp" }, { "089", "An Giang" }, { "091", "Kiên Giang" }, { "092", "Cần Thơ" },
            { "093", "Hậu Giang" }, { "094", "Sóc Trăng" }, { "095", "Bạc Liêu" }, { "096", "Cà Mau" }
        };

        /// <summary>
        /// 1. Kiểm tra Email ảo / Email rác dùng một lần
        /// </summary>
        public static bool ValidateEmail(string email, out string errorMessage)
        {
            errorMessage = string.Empty;
            if (string.IsNullOrWhiteSpace(email) || !email.Contains('@'))
            {
                errorMessage = "Địa chỉ Email không đúng định dạng.";
                return false;
            }

            var parts = email.Trim().Split('@');
            if (parts.Length != 2)
            {
                errorMessage = "Email không hợp lệ.";
                return false;
            }

            string domain = parts[1].ToLower();
            if (DisposableDomains.Contains(domain))
            {
                errorMessage = $"Phát hiện tên miền email ảo (@{domain}) bị từ chối! Để đảm bảo tính pháp lý giải ngân, sàn chỉ chấp nhận email thật (Gmail, Outlook, Yahoo, iCloud, Edu, v.v.).";
                return false;
            }

            return true;
        }

        /// <summary>
        /// 2. Kiểm tra tính hợp lệ của 12 số CCCD theo quy chuẩn Cục Cảnh sát QLHC về TTXH
        /// Cấu trúc: [3 số mã tỉnh] + [1 số giới tính/thế kỷ] + [2 số cuối năm sinh] + [6 số ngẫu nhiên]
        /// </summary>
        public static bool ValidateCccd(string cccd, DateTime ngaySinh, string gioiTinh, out string errorMessage)
        {
            errorMessage = string.Empty;
            cccd = cccd?.Trim() ?? string.Empty;

            if (cccd.Length != 12 || !Regex.IsMatch(cccd, @"^[0-9]{12}$"))
            {
                errorMessage = "Số Căn cước công dân phải gồm đúng 12 chữ số định danh.";
                return false;
            }

            // A. Kiểm tra 3 số đầu: Mã tỉnh/thành phố
            string provinceCode = cccd.Substring(0, 3);
            if (!ValidProvinces.ContainsKey(provinceCode))
            {
                errorMessage = $"Mã tỉnh '{provinceCode}' trong số CCCD không tồn tại trong danh mục 63 tỉnh/thành của Bộ Công An (Số CCCD giả mạo).";
                return false;
            }

            // B. Kiểm tra số thứ 4: Mã thế kỷ & Giới tính
            // Thế kỷ 20 (1900 - 1999): Nam = 0, Nữ = 1
            // Thế kỷ 21 (2000 - 2099): Nam = 2, Nữ = 3
            int century = (ngaySinh.Year / 100) + 1; // 1995 -> century 20, 2002 -> century 21
            int expectedGenderDigit = -1;
            bool isMale = gioiTinh.ToUpper() == "NAM";

            if (century == 20)
            {
                expectedGenderDigit = isMale ? 0 : 1;
            }
            else if (century == 21)
            {
                expectedGenderDigit = isMale ? 2 : 3;
            }

            int actualGenderDigit = int.Parse(cccd.Substring(3, 1));
            if (expectedGenderDigit != -1 && actualGenderDigit != expectedGenderDigit)
            {
                string expectedDesc = isMale ? "Nam" : "Nữ";
                errorMessage = $"Số thứ 4 trên CCCD là '{actualGenderDigit}', không khớp với Giới tính ({expectedDesc}) và Thế kỷ sinh ({ngaySinh.Year}) khai báo.";
                return false;
            }

            // C. Kiểm tra số thứ 5 và 6: 2 số cuối của năm sinh
            string expectedYearDigits = (ngaySinh.Year % 100).ToString("D2");
            string actualYearDigits = cccd.Substring(4, 2);
            if (expectedYearDigits != actualYearDigits)
            {
                errorMessage = $"Hai chữ số năm sinh trên CCCD là '{actualYearDigits}', không khớp với năm sinh khai báo là {ngaySinh.Year} (Khai man CCCD).";
                return false;
            }

            return true;
        }

        /// <summary>
        /// 3. Đối soát Tên Chủ Tài Khoản Ngân Hàng phải khớp 100% với Họ Tên CCCD (AML Rule)
        /// Ngăn chặn trường hợp đăng ký CCCD tên A nhưng rút tiền về STK người khác
        /// </summary>
        public static bool ValidateBankAccountName(string hoVaTenCccd, string tenChuTaiKhoanNganHang, out string errorMessage)
        {
            errorMessage = string.Empty;

            string normalizedFullName = RemoveDiacritics(hoVaTenCccd).Trim().ToUpper();
            string normalizedAccountName = RemoveDiacritics(tenChuTaiKhoanNganHang).Trim().ToUpper();

            // Xóa bỏ các ký tự khoảng trắng thừa
            normalizedFullName = Regex.Replace(normalizedFullName, @"\s+", " ");
            normalizedAccountName = Regex.Replace(normalizedAccountName, @"\s+", " ");

            if (normalizedFullName != normalizedAccountName)
            {
                errorMessage = $"Quy định chống rửa tiền (AML): Tên chủ tài khoản ngân hàng thụ hưởng ('{tenChuTaiKhoanNganHang.ToUpper()}') bắt buộc phải trùng khớp 100% với Họ và tên trên Căn cước công dân ('{hoVaTenCccd.ToUpper()}').";
                return false;
            }

            return true;
        }

        private static string RemoveDiacritics(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return string.Empty;
            string normalized = text.Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder();

            foreach (var c in normalized)
            {
                var unicodeCategory = CharUnicodeInfo.GetUnicodeCategory(c);
                if (unicodeCategory != UnicodeCategory.NonSpacingMark)
                {
                    sb.Append(c);
                }
            }

            return sb.ToString().Normalize(NormalizationForm.FormC).Replace('đ', 'd').Replace('Đ', 'D');
        }
    }
}
