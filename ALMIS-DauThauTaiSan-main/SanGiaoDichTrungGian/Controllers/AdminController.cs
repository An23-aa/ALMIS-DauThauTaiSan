using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SanGiaoDichTrungGian.Models;
using System.Security.Claims;

namespace SanGiaoDichTrungGian.Controllers
{
    [Authorize(Roles = "ADMIN")]
    public class AdminController : Controller
    {
        private readonly EscrowDbContext _context;
        private readonly IWebHostEnvironment _env;

        public AdminController(EscrowDbContext context, IWebHostEnvironment env)
        {
            _context = context;
            _env = env;
        }

        // GET: /Admin/KycDocument?requestId=1&side=front (Chỉ Admin mới có quyền xem ảnh CCCD trong vùng lưu trữ riêng tư)
        [HttpGet]
        public async Task<IActionResult> KycDocument(long requestId, string side = "front")
        {
            var req = await _context.YeuCauDoiThongTins.AsNoTracking().FirstOrDefaultAsync(y => y.MaYeuCau == requestId);
            if (req == null) return NotFound();

            string? rawPath = side.Equals("back", StringComparison.OrdinalIgnoreCase)
                ? req.AnhCCCDMatSauMoi
                : req.AnhCCCDMatTruocMoi;

            if (string.IsNullOrWhiteSpace(rawPath)) return NotFound();

            string fileName = Path.GetFileName(rawPath.Replace('\\', '/'));
            string privateRoot = Path.GetFullPath(Path.Combine(_env.ContentRootPath, "Storage", "PrivateDocs", "kyc"));
            string fullPath = Path.GetFullPath(Path.Combine(privateRoot, fileName));

            if (!fullPath.StartsWith(privateRoot, StringComparison.OrdinalIgnoreCase) || !System.IO.File.Exists(fullPath))
                return NotFound();

            string ext = Path.GetExtension(fullPath).ToLowerInvariant();
            string contentType = ext switch
            {
                ".png" => "image/png",
                ".webp" => "image/webp",
                ".pdf" => "application/pdf",
                _ => "image/jpeg"
            };
            return PhysicalFile(fullPath, contentType);
        }

        // GET: /Admin/ProfileRequests (Danh sách yêu cầu thay đổi thông tin định danh KYC)
        [HttpGet]
        public async Task<IActionResult> ProfileRequests(string? status = "CHO_DUYET")
        {
            var query = _context.YeuCauDoiThongTins
                .Include(y => y.NguoiDung)
                .AsQueryable();

            if (!string.IsNullOrEmpty(status) && status != "ALL")
            {
                query = query.Where(y => y.TrangThai == status);
            }

            var requests = await query
                .OrderByDescending(y => y.ThoiDiemTao)
                .ToListAsync();

            ViewBag.CurrentStatus = status;
            ViewBag.PendingCount = await _context.YeuCauDoiThongTins.CountAsync(y => y.TrangThai == "CHO_DUYET");
            ViewBag.ApprovedCount = await _context.YeuCauDoiThongTins.CountAsync(y => y.TrangThai == "DA_DUYET");
            ViewBag.RejectedCount = await _context.YeuCauDoiThongTins.CountAsync(y => y.TrangThai == "TU_CHOI");

            return View(requests);
        }

        // POST: /Admin/ApproveProfileRequest (Admin phê duyệt thay đổi thông tin tài khoản)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ApproveProfileRequest(long requestId, string? ghiChu)
        {
            var adminId = GetCurrentUserId();
            var req = await _context.YeuCauDoiThongTins
                .Include(y => y.NguoiDung)
                .FirstOrDefaultAsync(y => y.MaYeuCau == requestId);

            if (req == null || req.TrangThai != "CHO_DUYET")
            {
                TempData["ErrorMessage"] = "Yêu cầu không tồn tại hoặc đã được xử lý trước đó.";
                return RedirectToAction(nameof(ProfileRequests));
            }

            var user = req.NguoiDung;
            if (user == null)
            {
                TempData["ErrorMessage"] = "Không tìm thấy người dùng sở hữu yêu cầu này.";
                return RedirectToAction(nameof(ProfileRequests));
            }

            // Kiểm tra trùng CCCD nếu người dùng đổi số CCCD sang người khác
            if (user.SoCCCD != req.SoCCCDMoi)
            {
                bool exists = await _context.NguoiDungs.AnyAsync(u => u.MaNguoiDung != user.MaNguoiDung && u.SoCCCD == req.SoCCCDMoi);
                if (exists)
                {
                    TempData["ErrorMessage"] = $"Không thể duyệt: Số CCCD mới '{req.SoCCCDMoi}' đã tồn tại trên một tài khoản khác trong hệ thống!";
                    return RedirectToAction(nameof(ProfileRequests));
                }
            }

            using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                string oldDataSummary = $"Họ tên cũ: {user.HoVaTen} | CCCD cũ: {user.SoCCCD} | SĐT cũ: {user.SoDienThoai} | STK cũ: {user.SoTaiKhoanNganHang} ({user.TenNganHang})";

                // Cập nhật thông tin chính thức của người dùng theo yêu cầu đã duyệt
                user.HoVaTen = req.HoVaTenMoi;
                user.SoDienThoai = req.SoDienThoaiMoi;
                user.SoCCCD = req.SoCCCDMoi;
                user.NgaySinh = req.NgaySinhMoi;

                if (!string.IsNullOrEmpty(req.NoiCapCCCDMoi))
                    user.NoiCapCCCD = req.NoiCapCCCDMoi;

                if (!string.IsNullOrEmpty(req.DiaChiThuongTruMoi))
                    user.DiaChiThuongTru = req.DiaChiThuongTruMoi;

                if (!string.IsNullOrEmpty(req.TenNganHangMoi))
                    user.TenNganHang = req.TenNganHangMoi;

                if (!string.IsNullOrEmpty(req.SoTaiKhoanNganHangMoi))
                    user.SoTaiKhoanNganHang = req.SoTaiKhoanNganHangMoi;

                if (!string.IsNullOrEmpty(req.TenChuTaiKhoanMoi))
                    user.TenChuTaiKhoan = req.TenChuTaiKhoanMoi;

                if (!string.IsNullOrEmpty(req.AnhCCCDMatTruocMoi))
                    user.AnhCCCDMatTruoc = req.AnhCCCDMatTruocMoi;

                if (!string.IsNullOrEmpty(req.AnhCCCDMatSauMoi))
                    user.AnhCCCDMatSau = req.AnhCCCDMatSauMoi;

                // Cập nhật trạng thái yêu cầu
                req.TrangThai = "DA_DUYET";
                req.ThoiDiemDuyet = DateTime.UtcNow;
                req.MaAdminDuyet = adminId;
                req.GhiChuAdmin = !string.IsNullOrWhiteSpace(ghiChu) ? ghiChu : "Admin đã phê duyệt thay đổi thông tin định danh hợp lệ.";

                // Ghi vết kiểm toán hệ thống
                _context.NhatKyHeThongs.Add(new NhatKyHeThong
                {
                    MaNguoiThucHien = adminId,
                    HanhDong = "ADMIN_PHE_DUYET_DOI_THONG_TIN",
                    DoiTuongTacDong = "NGUOI_DUNG",
                    MaDoiTuong = user.MaNguoiDung,
                    DiaChiIP = HttpContext.Connection.RemoteIpAddress?.ToString(),
                    DuLieuCu = oldDataSummary,
                    ThoiGianGhi = DateTime.UtcNow
                });

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                TempData["SuccessMessage"] = $"Đã phê duyệt và cập nhật thông tin hồ sơ cho người dùng {user.HoVaTen} ({user.Email}) thành công!";
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                TempData["ErrorMessage"] = "Lỗi khi phê duyệt hồ sơ: " + ex.Message;
            }

            return RedirectToAction(nameof(ProfileRequests));
        }

        // POST: /Admin/RejectProfileRequest (Admin từ chối yêu cầu thay đổi thông tin)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RejectProfileRequest(long requestId, string? lyDoTuChoi)
        {
            var adminId = GetCurrentUserId();
            var req = await _context.YeuCauDoiThongTins
                .Include(y => y.NguoiDung)
                .FirstOrDefaultAsync(y => y.MaYeuCau == requestId);

            if (req == null || req.TrangThai != "CHO_DUYET")
            {
                TempData["ErrorMessage"] = "Yêu cầu không tồn tại hoặc đã được xử lý trước đó.";
                return RedirectToAction(nameof(ProfileRequests));
            }

            req.TrangThai = "TU_CHOI";
            req.ThoiDiemDuyet = DateTime.UtcNow;
            req.MaAdminDuyet = adminId;
            req.GhiChuAdmin = !string.IsNullOrWhiteSpace(lyDoTuChoi) ? lyDoTuChoi : "Thông tin định danh đối soát không khớp hoặc ảnh căn cước không hợp lệ.";

            // Ghi vết nhật ký
            _context.NhatKyHeThongs.Add(new NhatKyHeThong
            {
                MaNguoiThucHien = adminId,
                HanhDong = "ADMIN_TU_CHOI_DOI_THONG_TIN",
                DoiTuongTacDong = "NGUOI_DUNG",
                MaDoiTuong = req.MaNguoiDung,
                DiaChiIP = HttpContext.Connection.RemoteIpAddress?.ToString(),
                DuLieuCu = $"Lý do từ chối: {req.GhiChuAdmin}",
                ThoiGianGhi = DateTime.UtcNow
            });

            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = $"Đã từ chối yêu cầu cập nhật hồ sơ của người dùng {req.NguoiDung?.HoVaTen} ({req.NguoiDung?.Email}).";
            return RedirectToAction(nameof(ProfileRequests));
        }

        // GET: /Admin/Withdrawals (Danh sách yêu cầu rút tiền - Quản lý duyệt & giải ngân)
        [HttpGet]
        public async Task<IActionResult> Withdrawals(string? status = "CHO_DUYET")
        {
            var query = _context.YeuCauRutTiens
                .Include(y => y.NguoiDung)
                .AsQueryable();

            if (!string.IsNullOrEmpty(status) && status != "ALL")
            {
                query = query.Where(y => y.TrangThai == status);
            }

            var list = await query
                .OrderByDescending(y => y.ThoiDiemTao)
                .ToListAsync();

            ViewBag.CurrentStatus = status;
            ViewBag.PendingCount = await _context.YeuCauRutTiens.CountAsync(y => y.TrangThai == "CHO_DUYET");
            ViewBag.CompletedCount = await _context.YeuCauRutTiens.CountAsync(y => y.TrangThai == "DA_GIAI_NGAN");
            ViewBag.RejectedCount = await _context.YeuCauRutTiens.CountAsync(y => y.TrangThai == "TU_CHOI");

            return View(list);
        }

        // POST: /Admin/ApproveWithdrawal (Admin xác nhận đã quét mã QR chuyển tiền thật)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ApproveWithdrawal(long requestId, string? ghiChu)
        {
            var adminId = GetCurrentUserId();
            var req = await _context.YeuCauRutTiens
                .Include(y => y.NguoiDung)
                .FirstOrDefaultAsync(y => y.MaYeuCau == requestId);

            if (req == null || req.TrangThai != "CHO_DUYET")
            {
                TempData["ErrorMessage"] = "Yêu cầu rút tiền không tồn tại hoặc đã được xử lý trước đó.";
                return RedirectToAction(nameof(Withdrawals));
            }

            req.TrangThai = "DA_GIAI_NGAN";
            req.ThoiDiemDuyet = DateTime.UtcNow;
            req.MaAdminDuyet = adminId;
            req.GhiChuAdmin = !string.IsNullOrWhiteSpace(ghiChu) ? ghiChu : "Admin đã quét mã QR giải ngân chuyển tiền thật thành công.";

            // Ghi nhật ký kiểm toán hệ thống
            _context.NhatKyHeThongs.Add(new NhatKyHeThong
            {
                MaNguoiThucHien = adminId,
                HanhDong = "ADMIN_DA_GIAI_NGAN_RUT_TIEN",
                DoiTuongTacDong = "YEU_CAU_RUT_TIEN",
                MaDoiTuong = req.MaYeuCau,
                DiaChiIP = HttpContext.Connection.RemoteIpAddress?.ToString(),
                DuLieuCu = $"Số tiền: {req.SoTien:N0} đ | Phương thức: {req.PhuongThuc} | Người nhận: {req.NguoiDung?.HoVaTen}",
                ThoiGianGhi = DateTime.UtcNow
            });

            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = $"Đã duyệt và xác nhận giải ngân thành công cho Lệnh Rút #{req.MaYeuCau} ({req.SoTien:N0} VNĐ)!";
            return RedirectToAction(nameof(Withdrawals));
        }

        // POST: /Admin/RejectWithdrawal (Admin từ chối và hoàn tiền lại ví người dùng)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RejectWithdrawal(long requestId, string? lyDoTuChoi)
        {
            var adminId = GetCurrentUserId();
            var req = await _context.YeuCauRutTiens
                .Include(y => y.NguoiDung)
                .FirstOrDefaultAsync(y => y.MaYeuCau == requestId);

            if (req == null || req.TrangThai != "CHO_DUYET")
            {
                TempData["ErrorMessage"] = "Yêu cầu rút tiền không tồn tại hoặc đã được xử lý trước đó.";
                return RedirectToAction(nameof(Withdrawals));
            }

            var wallet = await _context.ViTiens.FirstOrDefaultAsync(v => v.MaNguoiDung == req.MaNguoiDung);
            if (wallet != null)
            {
                // Hoàn tiền vào ví
                wallet.SoDuKhaDung += req.SoTien;
                wallet.NgayCapNhat = DateTime.UtcNow;

                _context.BienDongSoCais.Add(new BienDongSoCai
                {
                    MaVi = wallet.MaVi,
                    LoaiBienDong = "HOAN_TIEN_RUT_TU_CHOI",
                    SoTien = req.SoTien,
                    SoDuSau = wallet.SoDuKhaDung,
                    GhiChu = $"Hoàn tiền lệnh rút #{req.MaYeuCau} do bị từ chối: {lyDoTuChoi ?? "Thông tin tài khoản nhận không hợp lệ"}",
                    ThoiDiemTao = DateTime.UtcNow
                });
            }

            req.TrangThai = "TU_CHOI";
            req.ThoiDiemDuyet = DateTime.UtcNow;
            req.MaAdminDuyet = adminId;
            req.GhiChuAdmin = !string.IsNullOrWhiteSpace(lyDoTuChoi) ? lyDoTuChoi : "Thông tin nhận tiền không khớp hoặc tài khoản thụ hưởng không hợp lệ.";

            _context.NhatKyHeThongs.Add(new NhatKyHeThong
            {
                MaNguoiThucHien = adminId,
                HanhDong = "ADMIN_TU_CHOI_RUT_TIEN",
                DoiTuongTacDong = "YEU_CAU_RUT_TIEN",
                MaDoiTuong = req.MaYeuCau,
                DiaChiIP = HttpContext.Connection.RemoteIpAddress?.ToString(),
                DuLieuCu = $"Lý do từ chối: {req.GhiChuAdmin} | Đã hoàn lại {req.SoTien:N0} đ vào ví người dùng.",
                ThoiGianGhi = DateTime.UtcNow
            });

            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = $"Đã từ chối lệnh rút #{req.MaYeuCau} và hoàn lại {req.SoTien:N0} VNĐ vào ví người dùng.";
            return RedirectToAction(nameof(Withdrawals));
        }

        private long GetCurrentUserId()
        {
            var claim = User.FindFirst(ClaimTypes.NameIdentifier);
            return claim != null && long.TryParse(claim.Value, out var id) ? id : 0;
        }
    }
}
