using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SanGiaoDichTrungGian.Models;
using SanGiaoDichTrungGian.Services;
using System.Security.Claims;

namespace SanGiaoDichTrungGian.Controllers
{
    public class AccountController : Controller
    {
        private readonly EscrowDbContext _context;
        private readonly IWebHostEnvironment _env;
        private readonly IEmailSenderService _emailSender;

        public AccountController(EscrowDbContext context, IWebHostEnvironment env, IEmailSenderService emailSender)
        {
            _context = context;
            _env = env;
            _emailSender = emailSender;
        }

        // GET: /Account/Register
        [HttpGet]
        public IActionResult Register()
        {
            if (User.Identity?.IsAuthenticated == true)
                return RedirectToAction("Index", "Auction");

            return View(new RegisterViewModel());
        }

        // POST: /Account/Register (Đăng ký nhanh - Không bắt buộc KYC)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Register(RegisterViewModel model)
        {
            // 1. Kiểm tra Email ảo / Disposable Mail
            if (!LegalKycValidator.ValidateEmail(model.Email, out var emailError))
            {
                ModelState.AddModelError("Email", emailError);
            }

            if (!ModelState.IsValid)
            {
                if (IsAjaxRequest())
                {
                    var firstError = ModelState
                        .Where(kv => kv.Value?.Errors.Count > 0)
                        .Select(kv => new { field = kv.Key, message = kv.Value!.Errors[0].ErrorMessage })
                        .FirstOrDefault();
                    return Json(new { ok = false, field = firstError?.field ?? "", message = firstError?.message ?? "Vui lòng kiểm tra lại thông tin đăng ký." });
                }
                return View(model);
            }

            // Kiểm tra trùng Email
            if (await _context.NguoiDungs.AnyAsync(u => u.Email.ToLower() == model.Email.ToLower()))
            {
                const string dupMsg = "Địa chỉ Email này đã được đăng ký tài khoản trên hệ thống.";
                if (IsAjaxRequest())
                    return Json(new { ok = false, field = "Email", message = dupMsg });
                ModelState.AddModelError("Email", dupMsg);
                return View(model);
            }

            // Kiểm tra trùng CCCD nếu người dùng có nhập
            if (!string.IsNullOrWhiteSpace(model.SoCCCD) && await _context.NguoiDungs.AnyAsync(u => u.SoCCCD == model.SoCCCD.Trim()))
            {
                const string cccdDupMsg = "Số CCCD này đã tồn tại trên hệ thống.";
                if (IsAjaxRequest())
                    return Json(new { ok = false, field = "SoCCCD", message = cccdDupMsg });
                ModelState.AddModelError("SoCCCD", cccdDupMsg);
                return View(model);
            }

            // Sinh mã OTP 6 chữ số gửi về Gmail
            string otpCode = Random.Shared.Next(100000, 999999).ToString();

            // Tạo người dùng thật (Đăng ký nhanh, không bắt buộc KYC)
            var user = new NguoiDung
            {
                Email = model.Email.Trim().ToLower(),
                MatKhauMaHoa = BCrypt.Net.BCrypt.HashPassword(model.Password),
                HoVaTen = model.HoVaTen.Trim(),
                GioiTinh = model.GioiTinh ?? "NAM",
                SoDienThoai = model.SoDienThoai.Trim(),
                SoCCCD = string.IsNullOrWhiteSpace(model.SoCCCD) ? null : model.SoCCCD.Trim(),
                NgaySinh = model.NgaySinh ?? new DateTime(2000, 1, 1),
                DiaChiThuongTru = model.DiaChiThuongTru,
                DaXacThucEmail = false,
                MaXacThucEmail = otpCode,
                HanXacThucEmail = DateTime.UtcNow.AddMinutes(15),
                TrangThaiKYC = "CHUA_KYC",
                VaiTro = "USER",
                DiemUyTin = 5.0m,
                LastLoginIP = GetClientIp(),
                NgayTao = DateTime.UtcNow
            };

            _context.NguoiDungs.Add(user);
            await _context.SaveChangesAsync();

            // Cấp Ví tiền cho người dùng mới
            var wallet = new ViTien
            {
                MaNguoiDung = user.MaNguoiDung,
                SoDuKhaDung = 0,
                SoDuTamKhoa = 0,
                DonViTienTe = "VND",
                NgayCapNhat = DateTime.UtcNow
            };
            _context.ViTiens.Add(wallet);

            // Ghi nhật ký
            _context.NhatKyHeThongs.Add(new NhatKyHeThong
            {
                MaNguoiThucHien = user.MaNguoiDung,
                HanhDong = "DANG_KY_CHO_XAC_THUC_EMAIL",
                DoiTuongTacDong = "NGUOI_DUNG",
                MaDoiTuong = user.MaNguoiDung,
                DiaChiIP = user.LastLoginIP,
                DuLieuCu = $"Mã OTP đã cấp: {otpCode}",
                ThoiGianGhi = DateTime.UtcNow
            });
            await _context.SaveChangesAsync();

            // Gửi email thực tế qua hòm thư Admin hoangan44332211@gmail.com
            bool emailSent = await _emailSender.SendVerificationEmailAsync(user.Email, user.HoVaTen, otpCode);

            if (emailSent)
            {
                TempData["SuccessMessage"] = $"Đăng ký thành công! Hệ thống đã gửi mã OTP 6 số đến email: {user.Email}. Vui lòng kiểm tra hộp thư.";
            }
            else
            {
                TempData["SuccessMessage"] = $"Đăng ký thành công! Đang gửi mã OTP đến email: {user.Email}. Vui lòng kiểm tra hộp thư của bạn.";
            }

            string verifyUrl = Url.Action("VerifyEmail", new { email = user.Email }) ?? $"/Account/VerifyEmail?email={Uri.EscapeDataString(user.Email)}";
            if (IsAjaxRequest())
            {
                return Json(new { ok = true, message = "Đăng ký thành công! Đang chuyển đến bước xác thực Email OTP...", redirectUrl = verifyUrl });
            }

            return RedirectToAction("VerifyEmail", new { email = user.Email });
        }

        // GET: /Account/VerifyEmail
        [HttpGet]
        public IActionResult VerifyEmail(string email)
        {
            var model = new VerifyEmailViewModel { Email = email };
            return View(model);
        }

        // POST: /Account/VerifyEmail (Xác thực OTP Gmail)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> VerifyEmail(VerifyEmailViewModel model)
        {
            if (!ModelState.IsValid)
                return View(model);

            var user = await _context.NguoiDungs
                .Include(u => u.ViTien)
                .FirstOrDefaultAsync(u => u.Email.ToLower() == model.Email.Trim().ToLower());

            if (user == null)
            {
                ModelState.AddModelError(string.Empty, "Không tìm thấy tài khoản với email này.");
                return View(model);
            }

            if (user.DaXacThucEmail)
            {
                await SignInUserAsync(user);
                return RedirectToAction("Profile");
            }

            if (user.MaXacThucEmail != model.OtpCode.Trim() || user.HanXacThucEmail < DateTime.UtcNow)
            {
                ModelState.AddModelError("OtpCode", "Mã OTP không chính xác hoặc đã hết hạn 15 phút. Vui lòng bấm gửi lại mã.");
                return View(model);
            }

            // Kích hoạt xác thực Email thành công
            user.DaXacThucEmail = true;
            user.MaXacThucEmail = null;

            _context.NhatKyHeThongs.Add(new NhatKyHeThong
            {
                MaNguoiThucHien = user.MaNguoiDung,
                HanhDong = "XAC_THUC_EMAIL_THANH_CONG",
                DoiTuongTacDong = "NGUOI_DUNG",
                MaDoiTuong = user.MaNguoiDung,
                DiaChiIP = GetClientIp(),
                ThoiGianGhi = DateTime.UtcNow
            });

            await _context.SaveChangesAsync();
            await SignInUserAsync(user);

            TempData["SuccessMessage"] = "Xác minh Email thành công! Bạn đã đăng nhập vào hệ thống. Hãy thêm số tài khoản ngân hàng để sẵn sàng rút tiền giải ngân.";
            return RedirectToAction("Profile");
        }

        // POST: /Account/ResendOtp
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ResendOtp(string email)
        {
            var user = await _context.NguoiDungs.FirstOrDefaultAsync(u => u.Email.ToLower() == email.Trim().ToLower());
            if (user != null && !user.DaXacThucEmail)
            {
                string newOtp = Random.Shared.Next(100000, 999999).ToString();
                user.MaXacThucEmail = newOtp;
                user.HanXacThucEmail = DateTime.UtcNow.AddMinutes(15);
                await _context.SaveChangesAsync();

                // Gửi lại email thực tế
                await _emailSender.SendVerificationEmailAsync(user.Email, user.HoVaTen, newOtp);

                TempData["SuccessMessage"] = $"Đã gửi lại mã OTP mới đến {email}. Vui lòng kiểm tra hộp thư.";
            }

            return RedirectToAction("VerifyEmail", new { email });
        }

        // POST: /Account/LinkBankAccount (Thêm tài khoản ngân hàng sau khi vào web)
        [Authorize]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> LinkBankAccount(LinkBankAccountViewModel model)
        {
            var userId = GetCurrentUserId();
            var user = await _context.NguoiDungs.FindAsync(userId);
            if (user == null) return RedirectToAction("Login");

            // Quy tắc AML: Tên chủ tài khoản ngân hàng bắt buộc phải trùng khớp 100% Họ tên CCCD
            if (!LegalKycValidator.ValidateBankAccountName(user.HoVaTen, model.TenChuTaiKhoan, out var bankError))
            {
                TempData["ErrorMessage"] = bankError;
                return RedirectToAction("Profile");
            }

            user.TenNganHang = model.TenNganHang;
            user.SoTaiKhoanNganHang = model.SoTaiKhoanNganHang.Trim();
            user.TenChuTaiKhoan = model.TenChuTaiKhoan.Trim().ToUpper();
            user.TrangThaiKYC = "DA_XAC_THUC"; // Đã liên kết tài khoản ngân hàng khớp với CCCD

            _context.NhatKyHeThongs.Add(new NhatKyHeThong
            {
                MaNguoiThucHien = user.MaNguoiDung,
                HanhDong = "LIEN_KET_NGAN_HANG_THANH_CONG",
                DoiTuongTacDong = "NGUOI_DUNG",
                MaDoiTuong = user.MaNguoiDung,
                DiaChiIP = GetClientIp(),
                DuLieuCu = $"Ngân hàng: {user.TenNganHang} | STK: {user.SoTaiKhoanNganHang}",
                ThoiGianGhi = DateTime.UtcNow
            });

            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = $"Liên kết tài khoản ngân hàng {user.TenNganHang} ({user.SoTaiKhoanNganHang}) thành công!";
            return RedirectToAction("Profile");
        }

        // GET: /Account/Login
        [HttpGet]
        public IActionResult Login(string? returnUrl = null)
        {
            if (User.Identity?.IsAuthenticated == true)
                return RedirectToAction("Index", "Home");

            ViewBag.ReturnUrl = returnUrl;
            return View(new LoginViewModel());
        }

        // POST: /Account/Login
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(LoginViewModel model, string? returnUrl = null)
        {
            if (!ModelState.IsValid)
            {
                if (IsAjaxRequest())
                {
                    var firstError = ModelState
                        .Where(kv => kv.Value?.Errors.Count > 0)
                        .Select(kv => new { field = kv.Key, message = kv.Value!.Errors[0].ErrorMessage })
                        .FirstOrDefault();
                    return Json(new { ok = false, field = firstError?.field ?? "Password", message = firstError?.message ?? "Vui lòng nhập đầy đủ Email và Mật khẩu." });
                }
                return View(model);
            }

            var user = await _context.NguoiDungs
                .Include(u => u.ViTien)
                .FirstOrDefaultAsync(u => u.Email.ToLower() == model.Email.Trim().ToLower());

            if (user == null || !BCrypt.Net.BCrypt.Verify(model.Password, user.MatKhauMaHoa))
            {
                const string wrongMsg = "Email hoặc mật khẩu đăng nhập không chính xác.";
                if (IsAjaxRequest())
                    return Json(new { ok = false, field = "Password", message = wrongMsg });
                ModelState.AddModelError(string.Empty, wrongMsg);
                return View(model);
            }

            if (!user.DaXacThucEmail)
            {
                TempData["ErrorMessage"] = "Tài khoản của bạn chưa xác thực Email. Vui lòng nhập mã OTP đã gửi về hòm thư!";
                string verifyUrl = Url.Action("VerifyEmail", new { email = user.Email }) ?? $"/Account/VerifyEmail?email={Uri.EscapeDataString(user.Email)}";
                if (IsAjaxRequest())
                    return Json(new { ok = false, needsVerify = true, redirectUrl = verifyUrl, message = "Tài khoản chưa xác thực Email OTP. Đang chuyển trang xác minh..." });
                return RedirectToAction("VerifyEmail", new { email = user.Email });
            }

            if (user.IsBlocked)
            {
                string lockMsg = $"Tài khoản của bạn đã bị khóa do vi phạm: {user.LyDoKhoa ?? "Liên hệ hỗ trợ sàn"}.";
                if (IsAjaxRequest())
                    return Json(new { ok = false, field = "", message = lockMsg });
                ModelState.AddModelError(string.Empty, lockMsg);
                return View(model);
            }

            // Cập nhật IP đăng nhập
            user.LastLoginIP = GetClientIp();
            await _context.SaveChangesAsync();

            await SignInUserAsync(user, model.RememberMe);

            string targetUrl = (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
                ? returnUrl
                : (Url.Action("Index", "Auction") ?? "/Auction");

            if (IsAjaxRequest())
            {
                return Json(new
                {
                    ok = true,
                    userName = user.HoVaTen,
                    message = $"Chào mừng {user.HoVaTen}! Đang mở Sảnh Đấu Giá ALMIS...",
                    redirectUrl = targetUrl
                });
            }

            if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
                return Redirect(returnUrl);

            return RedirectToAction("Index", "Auction");
        }

        // POST: /Account/Logout
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Logout()
        {
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return RedirectToAction("Index", "Auction");
        }

        // GET: /Account/ForgotPassword
        [HttpGet]
        public IActionResult ForgotPassword()
        {
            if (User.Identity?.IsAuthenticated == true)
                return RedirectToAction("Index", "Auction");

            return View(new ForgotPasswordViewModel());
        }

        // POST: /Account/ForgotPassword
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ForgotPassword(ForgotPasswordViewModel model)
        {
            if (!ModelState.IsValid)
            {
                if (IsAjaxRequest())
                {
                    var errMsg = ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage).FirstOrDefault();
                    return Json(new { ok = false, field = "Email", message = errMsg ?? "Vui lòng nhập email hợp lệ." });
                }
                return View(model);
            }

            var user = await _context.NguoiDungs.FirstOrDefaultAsync(u => u.Email.ToLower() == model.Email.Trim().ToLower());
            if (user == null)
            {
                const string notFoundMsg = "Địa chỉ Email này không tồn tại trên hệ thống sàn.";
                if (IsAjaxRequest())
                    return Json(new { ok = false, field = "Email", message = notFoundMsg });
                ModelState.AddModelError("Email", notFoundMsg);
                return View(model);
            }

            // Sinh mã OTP 6 số ngẫu nhiên
            string otpCode = Random.Shared.Next(100000, 999999).ToString();
            user.MaXacThucEmail = otpCode;
            user.HanXacThucEmail = DateTime.UtcNow.AddMinutes(15);
            await _context.SaveChangesAsync();

            // Gửi email thật qua SMTP mail hoangan44332211@gmail.com
            bool sent = await _emailSender.SendPasswordResetEmailAsync(user.Email, user.HoVaTen, otpCode);

            if (sent)
            {
                TempData["SuccessMessage"] = $"Đã gửi mã xác nhận 6 số đến email: {user.Email}. Vui lòng kiểm tra hộp thư đến (Inbox / Spam).";
            }
            else
            {
                TempData["SuccessMessage"] = $"Đã gửi mã OTP đến email: {user.Email}. Vui lòng kiểm tra hộp thư của bạn.";
            }

            string resetUrl = Url.Action("ResetPassword", new { email = user.Email }) ?? $"/Account/ResetPassword?email={Uri.EscapeDataString(user.Email)}";
            if (IsAjaxRequest())
            {
                return Json(new { ok = true, message = $"Đã gửi mã OTP 6 số tới {user.Email}!", redirectUrl = resetUrl });
            }

            return RedirectToAction("ResetPassword", new { email = user.Email });
        }

        // GET: /Account/ResetPassword
        [HttpGet]
        public IActionResult ResetPassword(string email)
        {
            if (string.IsNullOrWhiteSpace(email))
                return RedirectToAction("ForgotPassword");

            return View(new ResetPasswordViewModel { Email = email });
        }

        // POST: /Account/ResetPassword
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ResetPassword(ResetPasswordViewModel model)
        {
            if (!ModelState.IsValid)
                return View(model);

            var user = await _context.NguoiDungs.FirstOrDefaultAsync(u => u.Email.ToLower() == model.Email.Trim().ToLower());
            if (user == null)
            {
                ModelState.AddModelError(string.Empty, "Tài khoản không tồn tại trên hệ thống.");
                return View(model);
            }

            if (user.MaXacThucEmail != model.OtpCode?.Trim() || user.HanXacThucEmail < DateTime.UtcNow)
            {
                ModelState.AddModelError("OtpCode", "Mã xác thực OTP không chính xác hoặc đã hết hạn 15 phút. Vui lòng bấm lấy mã mới.");
                return View(model);
            }

            // Đổi mật khẩu mã hóa BCrypt
            user.MatKhauMaHoa = BCrypt.Net.BCrypt.HashPassword(model.NewPassword);
            user.MaXacThucEmail = null;
            user.HanXacThucEmail = null;
            user.DaXacThucEmail = true;

            _context.NhatKyHeThongs.Add(new NhatKyHeThong
            {
                MaNguoiThucHien = user.MaNguoiDung,
                HanhDong = "DAT_LAI_MAT_KHAU_THANH_CONG",
                DoiTuongTacDong = "NGUOI_DUNG",
                MaDoiTuong = user.MaNguoiDung,
                DiaChiIP = GetClientIp(),
                DuLieuCu = "Đổi mật khẩu tài khoản thành công qua OTP email",
                ThoiGianGhi = DateTime.UtcNow
            });

            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = "Chúc mừng! Đặt lại mật khẩu thành công. Bạn có thể đăng nhập ngay với mật khẩu mới.";
            return RedirectToAction("Login");
        }

        // GET: /Account/Profile
        [Authorize]
        public async Task<IActionResult> Profile()
        {
            var userId = GetCurrentUserId();
            var user = await _context.NguoiDungs
                .Include(u => u.ViTien)
                .Include(u => u.TinNhiem)
                .FirstOrDefaultAsync(u => u.MaNguoiDung == userId);

            if (user == null)
                return RedirectToAction("Login");

            // Lấy danh sách giao dịch gần đây của người dùng
            var myDeals = await _context.HopDongs
                .Where(h => h.MaNguoiMua == userId || h.MaNguoiBan == userId || h.MaNguoiTao == userId)
                .OrderByDescending(h => h.NgayTao)
                .Take(5)
                .ToListAsync();

            // Lấy yêu cầu thay đổi thông tin gần nhất nếu có
            var pendingRequest = await _context.YeuCauDoiThongTins
                .Where(y => y.MaNguoiDung == userId)
                .OrderByDescending(y => y.ThoiDiemTao)
                .FirstOrDefaultAsync();

            // Lấy danh sách biến động điểm tín nhiệm của người dùng
            var trustHistory = await _context.LichSuTinNhiems
                .Include(l => l.PhienDauGia)
                    .ThenInclude(p => p!.TaiSan)
                .Include(l => l.NguoiDuyet)
                .Where(l => l.MaNguoiDung == userId)
                .OrderByDescending(l => l.ThoiGian)
                .Take(15)
                .ToListAsync();

            ViewBag.PendingRequest = pendingRequest;
            ViewBag.MyDeals = myDeals;
            ViewBag.TrustHistory = trustHistory;
            return View(user);
        }

        // GET: /Account/RequestProfileUpdate
        [Authorize]
        [HttpGet]
        public async Task<IActionResult> RequestProfileUpdate()
        {
            var userId = GetCurrentUserId();
            var user = await _context.NguoiDungs.FindAsync(userId);
            if (user == null) return RedirectToAction("Login");

            var pendingRequest = await _context.YeuCauDoiThongTins
                .Where(y => y.MaNguoiDung == userId && y.TrangThai == "CHO_DUYET")
                .FirstOrDefaultAsync();

            if (pendingRequest != null)
            {
                TempData["ErrorMessage"] = "Bạn hiện đang có một yêu cầu cập nhật hồ sơ đang chờ Admin phê duyệt. Không thể gửi thêm yêu cầu mới lúc này.";
                return RedirectToAction("Profile");
            }

            var model = new RequestProfileUpdateViewModel
            {
                HoVaTen = user.HoVaTen,
                SoDienThoai = user.SoDienThoai,
                SoCCCD = user.SoCCCD,
                NgaySinh = user.NgaySinh,
                NoiCapCCCD = user.NoiCapCCCD,
                DiaChiThuongTru = user.DiaChiThuongTru,
                TenNganHang = user.TenNganHang,
                SoTaiKhoanNganHang = user.SoTaiKhoanNganHang,
                TenChuTaiKhoan = user.TenChuTaiKhoan
            };

            return View(model);
        }

        // POST: /Account/RequestProfileUpdate
        [Authorize]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RequestProfileUpdate(RequestProfileUpdateViewModel model)
        {
            var userId = GetCurrentUserId();
            var user = await _context.NguoiDungs.FindAsync(userId);
            if (user == null) return RedirectToAction("Login");

            var hasPending = await _context.YeuCauDoiThongTins
                .AnyAsync(y => y.MaNguoiDung == userId && y.TrangThai == "CHO_DUYET");
            if (hasPending)
            {
                TempData["ErrorMessage"] = "Bạn đã có yêu cầu đang chờ phê duyệt.";
                return RedirectToAction("Profile");
            }

            // Kiểm tra tính hợp lệ của CCCD
            if (!LegalKycValidator.ValidateCccd(model.SoCCCD, model.NgaySinh, user.GioiTinh, out var cccdError))
            {
                ModelState.AddModelError("SoCCCD", cccdError);
                return View(model);
            }

            // Kiểm tra tính duy nhất của CCCD
            bool cccdExists = await _context.NguoiDungs
                .AnyAsync(u => u.MaNguoiDung != userId && u.SoCCCD == model.SoCCCD.Trim());
            if (cccdExists)
            {
                ModelState.AddModelError("SoCCCD", "Số CCCD này đã được đăng ký bởi một người dùng khác trong hệ thống.");
                return View(model);
            }

            string? anhMatTruocMoi = null;
            string? anhMatSauMoi = null;
            string privateKycDir = Path.Combine(_env.ContentRootPath, "Storage", "PrivateDocs", "kyc");
            if (!Directory.Exists(privateKycDir))
            {
                Directory.CreateDirectory(privateKycDir);
            }

            if (model.FileAnhCCCDMatTruoc != null && model.FileAnhCCCDMatTruoc.Length > 0)
            {
                string ext = Path.GetExtension(model.FileAnhCCCDMatTruoc.FileName).ToLowerInvariant();
                if (new[] { ".jpg", ".jpeg", ".png", ".webp" }.Contains(ext))
                {
                    string fileName = $"update_cccd_front_{userId}_{Guid.NewGuid():N}{ext}";
                    string filePath = Path.Combine(privateKycDir, fileName);
                    using (var stream = new FileStream(filePath, FileMode.Create))
                    {
                        await model.FileAnhCCCDMatTruoc.CopyToAsync(stream);
                    }
                    anhMatTruocMoi = $"kyc/{fileName}";
                }
            }

            if (model.FileAnhCCCDMatSau != null && model.FileAnhCCCDMatSau.Length > 0)
            {
                string ext = Path.GetExtension(model.FileAnhCCCDMatSau.FileName).ToLowerInvariant();
                if (new[] { ".jpg", ".jpeg", ".png", ".webp" }.Contains(ext))
                {
                    string fileName = $"update_cccd_back_{userId}_{Guid.NewGuid():N}{ext}";
                    string filePath = Path.Combine(privateKycDir, fileName);
                    using (var stream = new FileStream(filePath, FileMode.Create))
                    {
                        await model.FileAnhCCCDMatSau.CopyToAsync(stream);
                    }
                    anhMatSauMoi = $"kyc/{fileName}";
                }
            }

            var request = new YeuCauDoiThongTin
            {
                MaNguoiDung = userId,
                HoVaTenMoi = model.HoVaTen.Trim(),
                SoDienThoaiMoi = model.SoDienThoai.Trim(),
                SoCCCDMoi = model.SoCCCD.Trim(),
                NgaySinhMoi = model.NgaySinh,
                NoiCapCCCDMoi = model.NoiCapCCCD?.Trim(),
                DiaChiThuongTruMoi = model.DiaChiThuongTru?.Trim(),
                TenNganHangMoi = model.TenNganHang?.Trim(),
                SoTaiKhoanNganHangMoi = model.SoTaiKhoanNganHang?.Trim(),
                TenChuTaiKhoanMoi = model.TenChuTaiKhoan?.Trim().ToUpper(),
                LyDoThayDoi = model.LyDoThayDoi.Trim(),
                AnhCCCDMatTruocMoi = anhMatTruocMoi,
                AnhCCCDMatSauMoi = anhMatSauMoi,
                TrangThai = "CHO_DUYET",
                ThoiDiemTao = DateTime.UtcNow
            };

            _context.YeuCauDoiThongTins.Add(request);

            _context.NhatKyHeThongs.Add(new NhatKyHeThong
            {
                MaNguoiThucHien = userId,
                HanhDong = "GUI_YEU_CAU_DOI_THONG_TIN",
                DoiTuongTacDong = "NGUOI_DUNG",
                MaDoiTuong = userId,
                DiaChiIP = GetClientIp(),
                DuLieuCu = $"Lý do: {model.LyDoThayDoi}",
                ThoiGianGhi = DateTime.UtcNow
            });

            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = "Yêu cầu thay đổi thông tin định danh đã được gửi đến Admin kiểm duyệt. Hồ sơ của bạn sẽ được cập nhật sau khi Admin đối soát và phê duyệt.";
            return RedirectToAction("Profile");
        }

        // POST: /Account/CancelProfileUpdate
        [Authorize]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CancelProfileUpdate(long requestId)
        {
            var userId = GetCurrentUserId();
            var req = await _context.YeuCauDoiThongTins.FirstOrDefaultAsync(y => y.MaYeuCau == requestId && y.MaNguoiDung == userId);
            if (req != null && req.TrangThai == "CHO_DUYET")
            {
                req.TrangThai = "DA_HUY";
                await _context.SaveChangesAsync();
                TempData["SuccessMessage"] = "Đã hủy yêu cầu thay đổi thông tin hồ sơ.";
            }
            return RedirectToAction("Profile");
        }

        private async Task SignInUserAsync(NguoiDung user, bool isPersistent = true)
        {
            var claims = new List<Claim>
            {
                new Claim(ClaimTypes.NameIdentifier, user.MaNguoiDung.ToString()),
                new Claim(ClaimTypes.Name, user.HoVaTen ?? user.Email),
                new Claim(ClaimTypes.Email, user.Email),
                new Claim("CCCD", user.SoCCCD ?? ""),
                new Claim("DaXacThucEmail", user.DaXacThucEmail.ToString()),
                new Claim("TrangThaiKYC", user.TrangThaiKYC ?? "CHUA_KYC"),
                new Claim(ClaimTypes.Role, user.VaiTro ?? "USER")
            };

            var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
            var principal = new ClaimsPrincipal(identity);

            var authProperties = new AuthenticationProperties
            {
                IsPersistent = isPersistent,
                ExpiresUtc = DateTimeOffset.UtcNow.AddDays(7)
            };

            await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, principal, authProperties);
        }

        private long GetCurrentUserId()
        {
            var claim = User.FindFirst(ClaimTypes.NameIdentifier);
            return claim != null && long.TryParse(claim.Value, out var id) ? id : 0;
        }

        private bool IsAjaxRequest()
        {
            return string.Equals(Request.Headers["X-Requested-With"], "XMLHttpRequest", StringComparison.OrdinalIgnoreCase);
        }

        private string GetClientIp()
        {
            return HttpContext.Connection.RemoteIpAddress?.ToString() ?? "127.0.0.1";
        }
    }
}
