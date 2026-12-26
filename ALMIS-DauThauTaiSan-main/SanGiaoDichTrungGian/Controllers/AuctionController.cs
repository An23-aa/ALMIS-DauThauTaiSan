using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SanGiaoDichTrungGian.Models;
using SanGiaoDichTrungGian.Services;
using System.Data;
using System.Security.Claims;

namespace SanGiaoDichTrungGian.Controllers
{
    public class AuctionController : Controller
    {
        private readonly EscrowDbContext _context;
        private readonly IAiAuctionAdvisorService _aiAdvisor;
        private readonly IWebHostEnvironment _env;
        private readonly IAuctionFinalizerService _finalizer;

        public AuctionController(
            EscrowDbContext context,
            IAiAuctionAdvisorService aiAdvisor,
            IWebHostEnvironment env,
            IAuctionFinalizerService finalizer)
        {
            _context = context;
            _aiAdvisor = aiAdvisor;
            _env = env;
            _finalizer = finalizer;
        }

        // GET: /Auction (Sảnh đấu giá chỉ hiển thị phiên ĐÃ ĐƯỢC HỘI ĐỒNG PHÊ DUYỆT)
        [HttpGet]
        public async Task<IActionResult> Index(string? danhMuc, string? hinhThuc, string? tuKhoa)
        {
            await _finalizer.FinalizeAllExpiredAsync();

            var query = _context.PhienDauGias
                .Include(p => p.TaiSan)
                .Include(p => p.NguoiBan)
                .Include(p => p.NguoiThangCuoc)
                .Where(p => p.TrangThaiKiemDuyet == "DA_DUYET_LEN_SAN")
                .AsNoTracking();

            if (!string.IsNullOrEmpty(danhMuc) && danhMuc != "ALL")
            {
                if (danhMuc == "KHAC")
                    query = query.Where(p => p.TaiSan != null && p.TaiSan.DanhMuc != "XE_CO" && p.TaiSan.DanhMuc != "CONG_NGHE");
                else
                    query = query.Where(p => p.TaiSan != null && p.TaiSan.DanhMuc == danhMuc);
            }

            if (!string.IsNullOrEmpty(hinhThuc) && hinhThuc != "ALL")
            {
                if (hinhThuc == "DANG_DIEN_RA")
                {
                    query = query.Where(p => p.TrangThai == "DANG_DIEN_RA" && p.ThoiDiemKetThuc > DateTime.UtcNow);
                }
                else
                {
                    query = query.Where(p => p.HinhThucDauGia == hinhThuc);
                }
            }

            if (!string.IsNullOrEmpty(tuKhoa))
            {
                query = query.Where(p => p.TaiSan != null &&
                    (p.TaiSan.TenTaiSan.Contains(tuKhoa) ||
                     (p.TaiSan.MoTaKyThuat != null && p.TaiSan.MoTaKyThuat.Contains(tuKhoa))));
            }

            var auctions = await query
                .OrderByDescending(p => p.TrangThai == "DANG_DIEN_RA")
                .ThenBy(p => p.ThoiDiemKetThuc)
                .ToListAsync();

            ViewBag.CurrentDanhMuc = danhMuc ?? "ALL";
            ViewBag.CurrentHinhThuc = hinhThuc ?? "ALL";
            ViewBag.TuKhoa = tuKhoa ?? "";

            ViewBag.TotalActive = auctions.Count(a => a.TrangThai == "DANG_DIEN_RA");
            ViewBag.TotalLive = auctions.Count(a => a.HinhThucDauGia == "TRUC_TIEP" && a.TrangThai == "DANG_DIEN_RA");

            var userId = GetCurrentUserId();
            if (userId > 0)
            {
                var credit = await _context.TinNhiemNguoiDungs.FirstOrDefaultAsync(t => t.MaNguoiDung == userId);
                ViewBag.MyScore = credit?.DiemTinNhiem ?? 5;
            }
            else
            {
                ViewBag.MyScore = 5;
            }

            return View(auctions);
        }

        // GET: /Auction/LegalDocument?maPhien=1&path=documents/abc.pdf
        // Cổng phát chứng từ pháp lý & biên bản bàn giao ngoài wwwroot với kiểm soát quyền nghiêm ngặt
        [Authorize]
        [HttpGet("/Auction/LegalDocument")]
        public async Task<IActionResult> LegalDocument(long maPhien, string path)
        {
            if (maPhien <= 0 || string.IsNullOrWhiteSpace(path))
                return BadRequest();

            var userId = GetCurrentUserId();
            var currentUser = await _context.NguoiDungs.AsNoTracking().FirstOrDefaultAsync(u => u.MaNguoiDung == userId);
            if (currentUser == null || currentUser.IsBlocked)
                return Forbid();

            var auction = await _context.PhienDauGias
                .Include(p => p.TaiSan)
                .Include(p => p.KetQuaDauGia)
                .Include(p => p.MinhChungGiaoNhan)
                .AsNoTracking()
                .FirstOrDefaultAsync(p => p.MaPhien == maPhien);

            if (auction == null)
                return NotFound();

            bool isAdminOrMod = User.IsInRole("ADMIN") || User.IsInRole("MODERATOR");
            bool isSeller = auction.MaNguoiBan == userId;
            bool isWinner = auction.MaNguoiThangCuoc.HasValue && auction.MaNguoiThangCuoc.Value == userId;

            string normalizedReq = NormalizeStoredDocToken(path);
            if (string.IsNullOrWhiteSpace(normalizedReq))
                return NotFound();

            bool isAssetLegalDoc = auction.TaiSan?.HoSoPhapLyList
                .Any(d => string.Equals(NormalizeStoredDocToken(d), normalizedReq, StringComparison.OrdinalIgnoreCase)) == true;

            bool isDeliveryProofDoc =
                (auction.MinhChungGiaoNhan != null &&
                 (string.Equals(NormalizeStoredDocToken(auction.MinhChungGiaoNhan.AnhPhieuGuiHang), normalizedReq, StringComparison.OrdinalIgnoreCase) ||
                  string.Equals(NormalizeStoredDocToken(auction.MinhChungGiaoNhan.AnhNhanHang), normalizedReq, StringComparison.OrdinalIgnoreCase) ||
                  string.Equals(NormalizeStoredDocToken(auction.MinhChungGiaoNhan.AnhHopDongKy), normalizedReq, StringComparison.OrdinalIgnoreCase) ||
                  string.Equals(NormalizeStoredDocToken(auction.MinhChungGiaoNhan.AnhMinhChungKhieuNai), normalizedReq, StringComparison.OrdinalIgnoreCase))) ||
                (auction.KetQuaDauGia != null &&
                 string.Equals(NormalizeStoredDocToken(auction.KetQuaDauGia.AnhPhuLucDieuChinh), normalizedReq, StringComparison.OrdinalIgnoreCase));

            if (!isAssetLegalDoc && !isDeliveryProofDoc)
                return Forbid();

            if (isDeliveryProofDoc)
            {
                // Biên bản giao nhận chỉ dành cho Chủ tài sản, Đối tác thắng cuộc, và Hội đồng
                if (!isAdminOrMod && !isSeller && !isWinner)
                    return Forbid();
            }
            else if (isAssetLegalDoc)
            {
                // Hồ sơ pháp lý tài sản chỉ xem được bởi Hội đồng, Chủ tài sản, hoặc Đối tác đã đăng nhập khi phiên ĐÃ ĐƯỢC DUYỆT LÊN SÀN
                if (!isAdminOrMod && !isSeller && auction.TrangThaiKiemDuyet != "DA_DUYET_LEN_SAN")
                    return Forbid();
            }

            string privateRoot = Path.GetFullPath(Path.Combine(_env.ContentRootPath, "Storage", "PrivateDocs"));
            string[] segments = normalizedReq.Split('/', StringSplitOptions.RemoveEmptyEntries);
            if (segments.Length != 2)
                return NotFound();

            string subFolder = segments[0];
            string fileName = Path.GetFileName(segments[1]);
            if (subFolder != "documents" && subFolder != "delivery")
                return Forbid();

            string targetPath = Path.GetFullPath(Path.Combine(privateRoot, subFolder, fileName));
            if (!targetPath.StartsWith(privateRoot, StringComparison.OrdinalIgnoreCase) || !System.IO.File.Exists(targetPath))
                return NotFound();

            string ext = Path.GetExtension(targetPath).ToLowerInvariant();
            string mimeType = ext switch
            {
                ".pdf" => "application/pdf",
                ".png" => "image/png",
                ".webp" => "image/webp",
                ".gif" => "image/gif",
                _ => "image/jpeg"
            };

            return PhysicalFile(targetPath, mimeType);
        }

        private static string NormalizeStoredDocToken(string? rawPath)
        {
            if (string.IsNullOrWhiteSpace(rawPath)) return string.Empty;
            string cleaned = rawPath.Trim().Replace('\\', '/');
            if (cleaned.StartsWith("/uploads/", StringComparison.OrdinalIgnoreCase))
                cleaned = cleaned.Substring("/uploads/".Length);
            else if (cleaned.StartsWith("uploads/", StringComparison.OrdinalIgnoreCase))
                cleaned = cleaned.Substring("uploads/".Length);

            cleaned = cleaned.TrimStart('/');
            if (cleaned.Contains("..", StringComparison.Ordinal)) return string.Empty;
            return cleaned;
        }

        public static string BuildDocLink(long maPhien, string rawPath)
        {
            if (string.IsNullOrWhiteSpace(rawPath)) return string.Empty;
            string trimmed = rawPath.Trim();
            if (trimmed.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                trimmed.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                return trimmed;
            }
            string token = NormalizeStoredDocToken(trimmed);
            if (string.IsNullOrWhiteSpace(token)) return "#";
            return $"/Auction/LegalDocument?maPhien={maPhien}&path={Uri.EscapeDataString(token)}";
        }

        // GET: /Auction/Create
        [Authorize]
        [HttpGet]
        public IActionResult Create()
        {
            return View(new CreateAuctionViewModel());
        }

        private async Task<string?> SaveUploadedFileAsync(IFormFile? file, string subFolder)
        {
            if (file == null || file.Length == 0 || file.Length > 25 * 1024 * 1024) return null;

            var extension = (Path.GetExtension(file.FileName) ?? string.Empty).ToLowerInvariant();
            string[] allowedExt = subFolder switch
            {
                "videos" => new[] { ".mp4", ".webm", ".mov", ".m4v", ".avi" },
                "documents" or "delivery" => new[] { ".jpg", ".jpeg", ".png", ".webp", ".gif", ".pdf" },
                _ => new[] { ".jpg", ".jpeg", ".png", ".webp", ".gif" }
            };
            if (!allowedExt.Contains(extension)) return null;

            var safeFileName = $"{Guid.NewGuid():N}{extension}";

            // Tài liệu pháp lý & minh chứng giao nhận lưu NGOÀI wwwroot để chặn truy cập URL trực tiếp không xác thực
            if (subFolder == "documents" || subFolder == "delivery" || subFolder == "kyc")
            {
                var privateFolder = Path.Combine(_env.ContentRootPath, "Storage", "PrivateDocs", subFolder);
                if (!Directory.Exists(privateFolder))
                {
                    Directory.CreateDirectory(privateFolder);
                }

                var privateFilePath = Path.Combine(privateFolder, safeFileName);
                using (var stream = new FileStream(privateFilePath, FileMode.Create))
                {
                    await file.CopyToAsync(stream);
                }
                return $"{subFolder}/{safeFileName}";
            }

            string webRoot = string.IsNullOrEmpty(_env.WebRootPath)
                ? Path.Combine(Directory.GetCurrentDirectory(), "wwwroot")
                : _env.WebRootPath;

            var uploadsFolder = Path.Combine(webRoot, "uploads", subFolder);
            if (!Directory.Exists(uploadsFolder))
            {
                Directory.CreateDirectory(uploadsFolder);
            }

            var filePath = Path.Combine(uploadsFolder, safeFileName);
            using (var stream = new FileStream(filePath, FileMode.Create))
            {
                await file.CopyToAsync(stream);
            }

            return $"/uploads/{subFolder}/{safeFileName}";
        }

        // POST: /Auction/Create
        [Authorize]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(CreateAuctionViewModel model)
        {
            var userId = GetCurrentUserId();
            var currentUser = await _context.NguoiDungs.AsNoTracking().FirstOrDefaultAsync(u => u.MaNguoiDung == userId);
            if (currentUser == null || currentUser.IsBlocked)
            {
                TempData["ErrorMessage"] = "Tài khoản của bạn đang bị khóa quyền lập đề xuất!";
                return RedirectToAction("Index");
            }

            var imagePaths = new List<string>();
            var videoPaths = new List<string>();
            var docPaths = new List<string>();

            if (model.FileAnhDaiDien != null && model.FileAnhDaiDien.Length > 0)
            {
                var path = await SaveUploadedFileAsync(model.FileAnhDaiDien, "auctions");
                if (!string.IsNullOrEmpty(path)) imagePaths.Add(path);
            }

            if (model.FilesHinhAnh != null && model.FilesHinhAnh.Count > 0)
            {
                foreach (var file in model.FilesHinhAnh)
                {
                    if (file.Length > 0)
                    {
                        var path = await SaveUploadedFileAsync(file, "auctions");
                        if (!string.IsNullOrEmpty(path)) imagePaths.Add(path);
                    }
                }
            }

            if (!string.IsNullOrWhiteSpace(model.HinhAnhDaiDien))
            {
                if (!imagePaths.Contains(model.HinhAnhDaiDien.Trim()))
                    imagePaths.Add(model.HinhAnhDaiDien.Trim());
            }

            if (imagePaths.Count > 0)
            {
                model.HinhAnhDaiDien = imagePaths.First();
            }

            if (model.FileVideo != null && model.FileVideo.Length > 0)
            {
                var path = await SaveUploadedFileAsync(model.FileVideo, "videos");
                if (!string.IsNullOrEmpty(path)) videoPaths.Add(path);
            }

            if (model.FilesVideo != null && model.FilesVideo.Count > 0)
            {
                foreach (var file in model.FilesVideo)
                {
                    if (file.Length > 0)
                    {
                        var path = await SaveUploadedFileAsync(file, "videos");
                        if (!string.IsNullOrEmpty(path)) videoPaths.Add(path);
                    }
                }
            }

            if (!string.IsNullOrWhiteSpace(model.VideoDemoUrl))
            {
                if (!videoPaths.Contains(model.VideoDemoUrl.Trim()))
                    videoPaths.Add(model.VideoDemoUrl.Trim());
            }

            if (videoPaths.Count > 0)
            {
                model.VideoDemoUrl = videoPaths.First();
            }

            if (model.FileGiayToKiemDinh != null && model.FileGiayToKiemDinh.Length > 0)
            {
                var path = await SaveUploadedFileAsync(model.FileGiayToKiemDinh, "documents");
                if (!string.IsNullOrEmpty(path)) docPaths.Add(path);
            }

            if (model.FilesGiayToKiemDinh != null && model.FilesGiayToKiemDinh.Count > 0)
            {
                foreach (var file in model.FilesGiayToKiemDinh)
                {
                    if (file.Length > 0)
                    {
                        var path = await SaveUploadedFileAsync(file, "documents");
                        if (!string.IsNullOrEmpty(path)) docPaths.Add(path);
                    }
                }
            }

            if (!string.IsNullOrWhiteSpace(model.AnhGiayToKiemDinh))
            {
                if (!docPaths.Contains(model.AnhGiayToKiemDinh.Trim()))
                    docPaths.Add(model.AnhGiayToKiemDinh.Trim());
            }

            if (docPaths.Count > 0)
            {
                model.AnhGiayToKiemDinh = docPaths.First();
            }

            if (imagePaths.Count == 0 && string.IsNullOrWhiteSpace(model.HinhAnhDaiDien))
            {
                ModelState.AddModelError("HinhAnhDaiDien", "Vui lòng chọn ít nhất 1 ảnh sản phẩm tải lên từ thiết bị hoặc dán link ảnh!");
            }

            if (model.LoaiHangHoa == "GIA_TRI_CAO" && docPaths.Count == 0 && string.IsNullOrWhiteSpace(model.AnhGiayToKiemDinh))
            {
                ModelState.AddModelError("AnhGiayToKiemDinh", "Đối với tài sản giá trị cao (xe công vụ, máy móc thiết bị), bắt buộc phải tải lên tệp Cà vẹt xe / Hóa đơn VAT / Chứng từ kiểm định để Hội đồng thẩm định phê duyệt!");
            }

            if (!ModelState.IsValid)
                return View(model);

            var now = DateTime.UtcNow;
            int thoiLuong = Math.Clamp(model.ThoiLuongGio, 1, 720);

            await using var tx = await _context.Database.BeginTransactionAsync();
            try
            {
                // 1. Khởi tạo bản ghi Tài sản thanh lý (Thực thể TaiSanThanhLy - chuẩn 3NF)
                var asset = new TaiSanThanhLy
                {
                    MaNguoiDeXuat = userId,
                    TenTaiSan = model.TieuDe.Trim(),
                    MoTaKyThuat = model.MoTaChiTiet,
                    DanhMuc = model.DanhMuc,
                    LoaiTaiSan = model.LoaiHangHoa,
                    HinhAnhDaiDien = model.HinhAnhDaiDien,
                    DanhSachHinhAnh = imagePaths.Count > 0 ? System.Text.Json.JsonSerializer.Serialize(imagePaths) : null,
                    VideoDemoUrl = model.VideoDemoUrl,
                    DanhSachVideo = videoPaths.Count > 0 ? System.Text.Json.JsonSerializer.Serialize(videoPaths) : null,
                    HoSoPhapLy = docPaths.Count > 0
                        ? (docPaths.Count == 1 ? docPaths.First() : System.Text.Json.JsonSerializer.Serialize(docPaths))
                        : model.AnhGiayToKiemDinh,
                    TrangThaiTaiSan = "CHO_THAM_DINH",
                    NgayTao = now
                };
                _context.TaiSanThanhLys.Add(asset);
                await _context.SaveChangesAsync();

                // 2. Khởi tạo Phiên đấu giá Lần 1 gắn với Tài sản (chỉ bắt đầu đếm giờ khi Hội đồng duyệt)
                var phien = new PhienDauGia
                {
                    MaTaiSan = asset.MaTaiSan,
                    LanDauGia = 1,
                    MaNguoiBan = userId,
                    DiemTinNhiemYeuCau = model.DiemTinNhiemYeuCau,
                    PhiSan = 0m,
                    TrangThaiKiemDuyet = "CHO_ADMIN_DUYET",
                    HinhThucDauGia = model.HinhThucDauGia,
                    GiaKhoiDiem = model.GiaKhoiDiem,
                    BuocGiaToiThieu = model.BuocGiaToiThieu,
                    GiaMuaNgay = model.GiaMuaNgay,
                    GiaHienTai = model.GiaKhoiDiem,
                    ThoiLuongGio = thoiLuong,
                    ThoiDiemBatDau = now,
                    ThoiDiemKetThuc = now.AddHours(thoiLuong),
                    SoLanGiaHan = 0,
                    TrangThai = "CHO_DUYET",
                    TongLuotDau = 0,
                    NgayTao = now
                };

                _context.PhienDauGias.Add(phien);
                await _context.SaveChangesAsync();
                await tx.CommitAsync();

                TempData["SuccessMessage"] = $"Lập đề xuất thanh lý tài sản TS#{asset.MaTaiSan} (Phiên #{phien.MaPhien} - Lần 1) thành công! Hồ sơ kỹ thuật đã được chuyển đến Hội đồng thẩm định.";
                return RedirectToAction("MyAuctions");
            }
            catch (Exception)
            {
                await tx.RollbackAsync();
                ModelState.AddModelError(string.Empty, "Có lỗi lưu hồ sơ đề xuất tài sản. Vui lòng thử lại!");
                return View(model);
            }
        }

        // POST: /Auction/ReAuction (Tổ chức đấu giá lại trên CÙNG một TaiSanThanhLy khi phiên trước thất bại / hết giờ không có người trả giá)
        [Authorize]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ReAuction(long maTaiSan, decimal giaKhoiDiem, decimal buocGiaToiThieu, int thoiLuongGio = 24)
        {
            var userId = GetCurrentUserId();
            var asset = await _context.TaiSanThanhLys
                .Include(t => t.DanhSachPhien)
                .FirstOrDefaultAsync(t => t.MaTaiSan == maTaiSan);

            if (asset == null)
                return NotFound();

            if (asset.MaNguoiDeXuat != userId && !User.IsInRole("ADMIN"))
                return Forbid();

            if (giaKhoiDiem < 10000m || buocGiaToiThieu < 10000m)
            {
                TempData["ErrorMessage"] = "Giá khởi điểm và bước giá tối thiểu phải từ 10.000 VNĐ.";
                return RedirectToAction("MyAuctions");
            }

            bool hasActiveOrPending = asset.DanhSachPhien.Any(p =>
                p.TrangThai == "CHO_DUYET" || p.TrangThai == "DANG_DIEN_RA" || p.TrangThai == "CHO_GIAO_NHAN" || p.TrangThai == "HOAN_TAT");

            if (hasActiveOrPending)
            {
                TempData["ErrorMessage"] = $"Tài sản #{asset.MaTaiSan} hiện đang có phiên hoạt động, chờ duyệt hoặc đã hoàn tất thanh lý, không thể mở phiên đấu giá lại.";
                return RedirectToAction("MyAuctions");
            }

            var lastSession = asset.DanhSachPhien.OrderByDescending(p => p.LanDauGia).FirstOrDefault();
            int nextRound = (lastSession?.LanDauGia ?? 0) + 1;
            int clampedHours = Math.Clamp(thoiLuongGio, 1, 720);
            var now = DateTime.UtcNow;

            var newSession = new PhienDauGia
            {
                MaTaiSan = asset.MaTaiSan,
                LanDauGia = nextRound,
                MaPhienGoc = lastSession?.MaPhien,
                MaNguoiBan = asset.MaNguoiDeXuat,
                DiemTinNhiemYeuCau = lastSession?.DiemTinNhiemYeuCau ?? 5,
                PhiSan = 0m,
                TrangThaiKiemDuyet = "CHO_ADMIN_DUYET",
                HinhThucDauGia = lastSession?.HinhThucDauGia ?? "HEN_GIO",
                GiaKhoiDiem = giaKhoiDiem,
                BuocGiaToiThieu = buocGiaToiThieu,
                GiaHienTai = giaKhoiDiem,
                ThoiLuongGio = clampedHours,
                ThoiDiemBatDau = now,
                ThoiDiemKetThuc = now.AddHours(clampedHours),
                SoLanGiaHan = 0,
                TrangThai = "CHO_DUYET",
                TongLuotDau = 0,
                NgayTao = now
            };

            asset.TrangThaiTaiSan = "CHO_THAM_DINH";
            _context.PhienDauGias.Add(newSession);
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = $"Đã tạo phiên đấu giá lại Lần {nextRound} (Phiên #{newSession.MaPhien}) cho tài sản \"{asset.TenTaiSan}\" và gửi Hội đồng thẩm định!";
            return RedirectToAction("MyAuctions");
        }

        // GET: /Auction/MyAuctions (Phiên Đấu Giá Của Tôi)
        [Authorize]
        [HttpGet]
        public async Task<IActionResult> MyAuctions()
        {
            await _finalizer.FinalizeAllExpiredAsync();

            var userId = GetCurrentUserId();
            var myAuctions = await _context.PhienDauGias
                .Include(p => p.TaiSan)
                .Include(p => p.NguoiThangCuoc)
                .Include(p => p.KetQuaDauGia)
                .Where(p => p.MaNguoiBan == userId || p.MaNguoiThangCuoc == userId)
                .OrderByDescending(p => p.NgayTao)
                .ToListAsync();

            return View(myAuctions);
        }

        // GET: /Auction/PayFee/5 (Đã ngưng cơ chế thu phí tự kích hoạt)
        [Authorize]
        [HttpGet]
        public IActionResult PayFee(long id)
        {
            TempData["ErrorMessage"] = "Cơ chế thu phí tự kích hoạt phiên đã bị đóng để tuân thủ quy trình thẩm định nội bộ. Phiên chỉ mở khi Hội đồng phê duyệt.";
            return RedirectToAction("MyAuctions");
        }

        // POST: /Auction/ConfirmPayFee (Vô hiệu hóa hoàn toàn lỗ hổng tự duyệt lên sàn)
        [Authorize]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult ConfirmPayFee(long maPhien)
        {
            return StatusCode(StatusCodes.Status403Forbidden, "Endpoint đã vô hiệu hóa: Không thể tự phê duyệt phiên mà không qua Hội đồng thẩm định.");
        }

        // GET: /Auction/Room/5 (Yêu cầu đăng nhập mới được xem chi tiết tài sản & lịch sử trò chuyện)
        [Authorize]
        [HttpGet]
        public async Task<IActionResult> Room(long id)
        {
            await _finalizer.FinalizeSessionIfExpiredAsync(id);

            var auction = await _context.PhienDauGias
                .Include(p => p.TaiSan)
                .Include(p => p.NguoiBan)
                .Include(p => p.NguoiThangCuoc)
                .Include(p => p.KetQuaDauGia)
                .Include(p => p.DanhSachLuotDau.OrderByDescending(l => l.GiaDau))
                    .ThenInclude(l => l.NguoiDau)
                        .ThenInclude(u => u!.TinNhiem)
                .Include(p => p.DanhSachBaoLanh)
                    .ThenInclude(b => b.NguoiDuocBaoLanh)
                .Include(p => p.DanhSachTinNhan.OrderBy(t => t.ThoiGianGui))
                .FirstOrDefaultAsync(p => p.MaPhien == id);

            if (auction == null)
                return NotFound();

            var userId = GetCurrentUserId();
            bool isSeller = (userId > 0 && userId == auction.MaNguoiBan);
            bool isAdminOrMod = User.IsInRole("ADMIN") || User.IsInRole("MODERATOR");

            if (auction.TrangThaiKiemDuyet != "DA_DUYET_LEN_SAN" && !isSeller && !isAdminOrMod)
            {
                TempData["ErrorMessage"] = "Phiên đấu giá này chưa được Hội đồng phê duyệt mở sàn hoặc đã bị từ chối.";
                return RedirectToAction("Index");
            }

            var myCredit = userId > 0
                ? await _context.TinNhiemNguoiDungs.FirstOrDefaultAsync(t => t.MaNguoiDung == userId)
                : null;

            int myScore = myCredit?.DiemTinNhiem ?? 5;
            bool duDieuKien = (myScore >= auction.DiemTinNhiemYeuCau) || isSeller;

            decimal approvedVoucher = 0m;
            if (userId > 0)
            {
                approvedVoucher = auction.DanhSachBaoLanh
                    .Where(b => b.MaNguoiDuocBaoLanh == userId && b.TrangThai == "DA_DUYET")
                    .Sum(b => b.SoTienBaoLanhThem);
            }

            var groupedBids = auction.DanhSachLuotDau
                .GroupBy(l => l.MaNguoiDau)
                .Select(g =>
                {
                    var activeBids = g.Where(x => x.TrangThai != "HUY_BO").ToList();
                    var bestBid = activeBids.Any()
                        ? activeBids.OrderByDescending(x => x.GiaDau).ThenBy(x => x.ThoiDiemDau).First()
                        : g.OrderByDescending(x => x.GiaDau).ThenBy(x => x.ThoiDiemDau).First();
                    var user = bestBid.NguoiDau;
                    return new
                    {
                        MaNguoiDau = g.Key,
                        User = user,
                        BestBid = bestBid,
                        DaHuyQuyen = !activeBids.Any()
                    };
                })
                .OrderBy(x => x.DaHuyQuyen)
                .ThenByDescending(x => x.BestBid.GiaDau)
                .ThenBy(x => x.BestBid.ThoiDiemDau)
                .ToList();

            var leaderboard = new List<RunnerUpBidderItem>();
            int rank = 1;
            foreach (var item in groupedBids)
            {
                leaderboard.Add(new RunnerUpBidderItem
                {
                    Hang = item.DaHuyQuyen ? 0 : rank++,
                    MaNguoiDau = item.MaNguoiDau,
                    HoVaTen = item.User?.HoVaTen ?? $"Đối tác #{item.MaNguoiDau}",
                    TenAnDanh = MaskDisplayName(item.User?.HoVaTen),
                    Email = item.User?.Email ?? "",
                    SoDienThoai = item.User?.SoDienThoai ?? "",
                    DiemTinNhiem = item.User?.TinNhiem?.DiemTinNhiem ?? 5,
                    GiaCaoNhat = item.BestBid.GiaDau,
                    ThoiDiemDat = item.BestBid.ThoiDiemDau,
                    TrangThai = item.BestBid.TrangThai,
                    DaHuyQuyen = item.DaHuyQuyen
                });
            }

            var vm = new AuctionRoomViewModel
            {
                Phien = auction,
                TinNhiemCuaToi = myCredit,
                DiemTinNhiemCuaToi = myScore,
                DiemTinNhiemYeuCau = auction.DiemTinNhiemYeuCau,
                DuDieuKienDatGia = duDieuKien,
                HanMucKhaDungCuaToi = myCredit?.HanMucKhaDung ?? 20000000m,
                HanMucDuocBaoLanhCuaToi = approvedVoucher,
                IsSeller = isSeller,
                IsAdminOrMod = isAdminOrMod,
                IsCurrentWinner = (userId > 0 && userId == auction.MaNguoiThangCuoc),
                CurrentUserId = userId,
                LichSuDauGia = auction.DanhSachLuotDau.OrderByDescending(l => l.GiaDau).Take(15).ToList(),
                BangXepHangDoiTac = leaderboard,
                LichSuChat = auction.DanhSachTinNhan.TakeLast(30).ToList(),
                DanhSachXinBaoLanh = auction.DanhSachBaoLanh.OrderByDescending(b => b.ThoiDiemYeuCau).ToList()
            };

            return View(vm);
        }

        // POST: /Auction/ActivateRunnerUp (CHỈ HỘI ĐỒNG ĐỘC LẬP mới có quyền phạt -2 sao đối tác vi phạm & chuyển Hạng 2 — chặn Bên bán tự ép/hạ điểm Bên mua)
        [Authorize(Roles = "ADMIN,MODERATOR")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ActivateRunnerUp(long maPhien, long defaultedUserId, string? lyDo)
        {
            await _finalizer.FinalizeSessionIfExpiredAsync(maPhien);

            var userId = GetCurrentUserId();

            await using var tx = await _context.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
            try
            {
                var auction = await _context.PhienDauGias
                    .FromSqlInterpolated($"SELECT * FROM PhienDauGia WITH (UPDLOCK, ROWLOCK) WHERE MaPhien = {maPhien}")
                    .FirstOrDefaultAsync();

                if (auction == null)
                {
                    await tx.RollbackAsync();
                    return NotFound();
                }

                // Kiểm soát nội bộ: Người bán hoặc đối tượng bị phạt không thể tự duyệt chuyển kế cận / phạt sao
                if (auction.MaNguoiBan == userId || defaultedUserId == userId)
                {
                    await tx.RollbackAsync();
                    return Forbid();
                }

                if (auction.TrangThai == "DANG_DIEN_RA" && DateTime.UtcNow < auction.ThoiDiemKetThuc)
                {
                    await tx.RollbackAsync();
                    TempData["ErrorMessage"] = "Phiên đấu giá chưa kết thúc, chưa thể kích hoạt đối tác kế cận!";
                    return RedirectToAction("Room", new { id = maPhien });
                }

                if (auction.TrangThai == "HOAN_TAT" || auction.TrangThai == "THAT_BAI_BUNG_KEO" || auction.TrangThai == "THAT_BAI_KHONG_NGUOI_MUA")
                {
                    await tx.RollbackAsync();
                    TempData["ErrorMessage"] = $"Phiên đang ở trạng thái [{auction.TrangThai}], không thể kích hoạt đối tác kế cận.";
                    return RedirectToAction("Room", new { id = maPhien });
                }

                if (!auction.MaNguoiThangCuoc.HasValue || auction.MaNguoiThangCuoc.Value != defaultedUserId)
                {
                    await tx.RollbackAsync();
                    TempData["ErrorMessage"] = "Chỉ có thể hủy quyền đối tác đang giữ vị trí trúng thầu hiện tại!";
                    return RedirectToAction("Room", new { id = maPhien });
                }

                var now = DateTime.UtcNow;
                var asset = await _context.TaiSanThanhLys.FirstOrDefaultAsync(t => t.MaTaiSan == auction.MaTaiSan);
                var resultRecord = await _context.KetQuaDauGias.FirstOrDefaultAsync(k => k.MaPhien == maPhien);
                var mc = await _context.MinhChungGiaoNhans.FirstOrDefaultAsync(m => m.MaPhien == maPhien);

                // 1. Hủy hiệu lực toàn bộ lượt đặt giá của đối tác vi phạm
                var allBids = await _context.LuotDauGias
                    .Include(l => l.NguoiDau)
                    .Where(l => l.MaPhien == maPhien)
                    .ToListAsync();

                foreach (var b in allBids.Where(l => l.MaNguoiDau == defaultedUserId))
                {
                    b.TrangThai = "HUY_BO";
                }

                // 2. Hạ tín nhiệm theo quy tắc cố định (-2 sao, tối thiểu 1 sao) & lưu vết LichSuTinNhiem
                var penaltyReason = string.IsNullOrWhiteSpace(lyDo)
                    ? $"Từ chối ký hợp đồng / bỏ nhận tài sản phiên #{maPhien}"
                    : lyDo.Trim();

                var defCredit = await _context.TinNhiemNguoiDungs.FirstOrDefaultAsync(t => t.MaNguoiDung == defaultedUserId);
                int curDefScore = defCredit?.DiemTinNhiem ?? 5;
                int newDefScore = Math.Max(1, curDefScore - 2);

                await ApplyTrustScoreChangeAsync(
                    targetUserId: defaultedUserId,
                    newScore: newDefScore,
                    maPhien: maPhien,
                    approvedByUserId: userId,
                    loaiBienDong: "BUNG_KEO_VI_PHAM",
                    lyDo: penaltyReason,
                    incrementSuccess: false,
                    incrementDefault: true,
                    deltaPrecheckBlacklist: true);

                // 3. Tìm đối tác xếp hạng kế cận (Runner-up) cao nhất còn lại
                var nextRunnerUp = allBids
                    .Where(l => l.TrangThai != "HUY_BO" && l.MaNguoiDau != defaultedUserId)
                    .OrderByDescending(l => l.GiaDau)
                    .ThenBy(l => l.ThoiDiemDau)
                    .FirstOrDefault();

                if (nextRunnerUp != null)
                {
                    nextRunnerUp.TrangThai = "THANG_CUOC";
                    auction.MaNguoiThangCuoc = nextRunnerUp.MaNguoiDau;
                    auction.GiaHienTai = nextRunnerUp.GiaDau;
                    auction.TrangThai = "CHO_GIAO_NHAN";
                    if (asset != null) asset.TrangThaiTaiSan = "CHO_BAN_GIAO";

                    if (resultRecord != null)
                    {
                        resultRecord.MaNguoiTrungThau = nextRunnerUp.MaNguoiDau;
                        resultRecord.GiaChot = nextRunnerUp.GiaDau;
                        resultRecord.ThuTuUuTien += 1;
                        resultRecord.TrangThaiKetQua = "CHUYEN_KE_CAN";
                        resultRecord.DaXacNhanThanhToan = false;
                        resultRecord.NgayXacNhanThanhToan = null;
                        resultRecord.MaGiaoDichThanhToan = null;
                        resultRecord.GhiChuKetQua = $"Chuyển giao đối tác kế cận hạng {resultRecord.ThuTuUuTien} sau khi đối tác trước vi phạm.";
                    }

                    if (mc != null && mc.TrangThaiAdminDuyet == "CHO_ADMIN_DUYET")
                    {
                        mc.NguoiMuaXacNhan = false;
                        mc.AnhNhanHang = null;
                        mc.TrangThai = "CHO_XAC_NHAN";
                    }

                    TempData["SuccessMessage"] = $"Đã hủy quyền đối tác vi phạm (trừ -2 ⭐ còn {newDefScore}/7 ⭐) và chuyển quyền mua cho đối tác kế cận: {nextRunnerUp.NguoiDau?.HoVaTen} (SĐT: {nextRunnerUp.NguoiDau?.SoDienThoai}) với mức giá {nextRunnerUp.GiaDau:N0} VNĐ!";
                }
                else
                {
                    auction.MaNguoiThangCuoc = null;
                    auction.TrangThai = "THAT_BAI_BUNG_KEO";
                    if (asset != null) asset.TrangThaiTaiSan = "CO_THE_DAU_LAI";
                    if (resultRecord != null)
                    {
                        resultRecord.MaNguoiTrungThau = null;
                        resultRecord.TrangThaiKetQua = "THAT_BAI_KHONG_CO_KE_CAN";
                        resultRecord.GhiChuKetQua = "Người thắng vi phạm và không còn đối tác dự phòng; tài sản mở khóa đấu giá lại.";
                    }

                    TempData["ErrorMessage"] = $"Đã áp dụng chế tài trừ -2 ⭐ (còn {newDefScore}/7 ⭐) với đối tác vi phạm. Không còn đối tác dự phòng nên phiên thất bại — bạn có thể Tổ chức đấu giá lại.";
                }

                await _context.SaveChangesAsync();
                await tx.CommitAsync();
                return RedirectToAction("Room", new { id = maPhien });
            }
            catch (Exception)
            {
                await tx.RollbackAsync();
                TempData["ErrorMessage"] = "Có lỗi khi xử lý đối tác kế cận. Vui lòng thử lại!";
                return RedirectToAction("Room", new { id = maPhien });
            }
        }

        // GET: /Auction/Delivery/5
        [Authorize]
        [HttpGet]
        public async Task<IActionResult> Delivery(long id)
        {
            await _finalizer.FinalizeSessionIfExpiredAsync(id);

            var auction = await _context.PhienDauGias
                .Include(p => p.TaiSan)
                .Include(p => p.NguoiBan)
                .Include(p => p.NguoiThangCuoc)
                .Include(p => p.KetQuaDauGia)
                .Include(p => p.MinhChungGiaoNhan)
                .FirstOrDefaultAsync(p => p.MaPhien == id);

            if (auction == null) return NotFound();

            var userId = GetCurrentUserId();
            bool isSeller = (userId == auction.MaNguoiBan);
            bool isBuyer = (userId == auction.MaNguoiThangCuoc);
            bool isAdmin = User.IsInRole("ADMIN") || User.IsInRole("MODERATOR");

            // BẢO MẬT: Chỉ Chủ tài sản, Đối tác thắng cuộc, hoặc Hội đồng mới được truy cập trang bàn giao & hợp đồng
            if (!isSeller && !isBuyer && !isAdmin)
            {
                return Forbid();
            }

            var vm = new AuctionDeliveryViewModel
            {
                Phien = auction,
                MinhChung = auction.MinhChungGiaoNhan,
                KetQua = auction.KetQuaDauGia,
                IsSeller = isSeller,
                IsBuyer = isBuyer,
                IsAdmin = isAdmin,
                DonViVanChuyen = auction.MinhChungGiaoNhan?.DonViVanChuyen ?? "GIAO_TRUC_TIEP",
                MaVanDon = auction.MinhChungGiaoNhan?.MaVanDon ?? "",
                AnhPhieuGuiHang = auction.MinhChungGiaoNhan?.AnhPhieuGuiHang ?? "",
                AnhNhanHang = auction.MinhChungGiaoNhan?.AnhNhanHang ?? "",
                GhiChu = auction.MinhChungGiaoNhan?.GhiChu
            };

            return View(vm);
        }

        // GET: /Auction/Contract/5 (Hợp đồng mua bán / Biên bản trúng đấu giá điện tử in PDF)
        [Authorize]
        [HttpGet]
        public async Task<IActionResult> Contract(long id)
        {
            await _finalizer.FinalizeSessionIfExpiredAsync(id);

            var auction = await _context.PhienDauGias
                .Include(p => p.TaiSan)
                .Include(p => p.NguoiBan)
                .Include(p => p.NguoiThangCuoc)
                .Include(p => p.KetQuaDauGia)
                .Include(p => p.MinhChungGiaoNhan)
                .FirstOrDefaultAsync(p => p.MaPhien == id);

            if (auction == null) return NotFound();

            var userId = GetCurrentUserId();
            bool isSeller = (userId == auction.MaNguoiBan);
            bool isBuyer = (userId == auction.MaNguoiThangCuoc);
            bool isAdmin = User.IsInRole("ADMIN") || User.IsInRole("MODERATOR");

            if (!isSeller && !isBuyer && !isAdmin)
                return Forbid();

            var vm = new AuctionDeliveryViewModel
            {
                Phien = auction,
                MinhChung = auction.MinhChungGiaoNhan,
                KetQua = auction.KetQuaDauGia,
                IsSeller = isSeller,
                IsBuyer = isBuyer,
                IsAdmin = isAdmin
            };

            return View(vm);
        }

        // POST: /Auction/ConfirmPaymentReceived (Xác nhận đã nhận thanh toán chuyển khoản B2B cho tài sản thắng thầu)
        [Authorize]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ConfirmPaymentReceived(long maPhien, string? maGiaoDichThanhToan)
        {
            var auction = await _context.PhienDauGias
                .Include(p => p.KetQuaDauGia)
                .FirstOrDefaultAsync(p => p.MaPhien == maPhien);

            var userId = GetCurrentUserId();
            if (auction == null || (auction.MaNguoiBan != userId && !User.IsInRole("ADMIN") && !User.IsInRole("MODERATOR")))
                return Forbid();

            if (auction.KetQuaDauGia == null)
            {
                auction.KetQuaDauGia = new KetQuaDauGia
                {
                    MaPhien = maPhien,
                    MaNguoiTrungThau = auction.MaNguoiThangCuoc,
                    GiaChot = auction.GiaHienTai,
                    ThuTuUuTien = 1,
                    MaHopDongNoiBo = $"HD-ALMIS-{DateTime.UtcNow:yyyy}-{maPhien:D4}",
                    NgayChotPhien = DateTime.UtcNow
                };
                _context.KetQuaDauGias.Add(auction.KetQuaDauGia);
            }

            auction.KetQuaDauGia.DaXacNhanThanhToan = true;
            auction.KetQuaDauGia.NgayXacNhanThanhToan = DateTime.UtcNow;
            auction.KetQuaDauGia.MaGiaoDichThanhToan = string.IsNullOrWhiteSpace(maGiaoDichThanhToan)
                ? $"CK-{DateTime.UtcNow:yyyyMMddHHmmss}"
                : maGiaoDichThanhToan.Trim();
            auction.KetQuaDauGia.TrangThaiKetQua = "DA_XAC_NHAN_TT_CHO_GIAO";

            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = "Đã xác nhận đối tác hoàn tất thanh toán hợp đồng. Có thể tiến hành xuất kho & nộp biên bản bàn giao!";
            return RedirectToAction("Delivery", new { id = maPhien });
        }

        // POST: /Auction/ProposePriceAdjustment (Đề xuất Phụ lục điều chỉnh giá thực tế kèm minh chứng bắt buộc — giữ nguyên GiaChot gốc)
        [Authorize]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ProposePriceAdjustment(long maPhien, decimal giaDieuChinh, string lyDoDieuChinh, IFormFile? filePhuLuc)
        {
            var auction = await _context.PhienDauGias
                .Include(p => p.KetQuaDauGia)
                .FirstOrDefaultAsync(p => p.MaPhien == maPhien);

            var userId = GetCurrentUserId();
            bool isSeller = auction != null && auction.MaNguoiBan == userId;
            bool isBuyer = auction != null && auction.MaNguoiThangCuoc.HasValue && auction.MaNguoiThangCuoc.Value == userId;
            if (auction == null || (!isSeller && !isBuyer))
                return Forbid();

            if (auction.TrangThai == "HOAN_TAT" || auction.TrangThai == "THAT_BAI_BUNG_KEO" || auction.TrangThai == "DA_HUY")
            {
                TempData["ErrorMessage"] = "Phiên đấu giá đã kết thúc hoàn tất hoặc đã hủy, không thể tạo phụ lục điều chỉnh giá.";
                return RedirectToAction("Delivery", new { id = maPhien });
            }

            if (giaDieuChinh <= 0 || giaDieuChinh >= auction.GiaHienTai)
            {
                TempData["ErrorMessage"] = $"Giá điều chỉnh phụ lục phải > 0 và nhỏ hơn giá chốt gốc ({auction.GiaHienTai:N0} VNĐ).";
                return RedirectToAction("Delivery", new { id = maPhien });
            }

            if (string.IsNullOrWhiteSpace(lyDoDieuChinh))
            {
                TempData["ErrorMessage"] = "Vui lòng ghi rõ lý do điều chỉnh giá (VD: hư hỏng 1 máy khi vận chuyển, khấu trừ theo biên bản đồng kiểm).";
                return RedirectToAction("Delivery", new { id = maPhien });
            }

            if (filePhuLuc == null || filePhuLuc.Length == 0)
            {
                TempData["ErrorMessage"] = "Chống thông đồng giá: Bắt buộc đính kèm ảnh chụp hiện trạng hư hỏng hoặc biên bản đồng kiểm (Ảnh/PDF) để Ban Giám đốc / Hội đồng kiểm tra!";
                return RedirectToAction("Delivery", new { id = maPhien });
            }

            string? savedAddendum = await SaveUploadedFileAsync(filePhuLuc, "delivery");
            if (string.IsNullOrEmpty(savedAddendum))
            {
                TempData["ErrorMessage"] = "Tệp minh chứng phụ lục không hợp lệ (chỉ hỗ trợ ảnh JPG/PNG/WEBP hoặc PDF <= 20MB).";
                return RedirectToAction("Delivery", new { id = maPhien });
            }

            if (auction.KetQuaDauGia == null)
            {
                auction.KetQuaDauGia = new KetQuaDauGia
                {
                    MaPhien = maPhien,
                    MaNguoiTrungThau = auction.MaNguoiThangCuoc,
                    GiaChot = auction.GiaHienTai,
                    ThuTuUuTien = 1,
                    MaHopDongNoiBo = $"HD-ALMIS-{DateTime.UtcNow:yyyy}-{maPhien:D4}",
                    NgayChotPhien = DateTime.UtcNow
                };
                _context.KetQuaDauGias.Add(auction.KetQuaDauGia);
            }

            auction.KetQuaDauGia.GiaThucTeThanhToan = giaDieuChinh;
            auction.KetQuaDauGia.LyDoDieuChinhGia = lyDoDieuChinh.Trim();
            auction.KetQuaDauGia.AnhPhuLucDieuChinh = savedAddendum;
            auction.KetQuaDauGia.MaNguoiDeXuatDieuChinh = userId;
            auction.KetQuaDauGia.TrangThaiDieuChinhGia = "CHO_XAC_NHAN";

            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = $"Đã gửi đề xuất Phụ lục điều chỉnh thực thu {giaDieuChinh:N0} VNĐ (giá gốc {auction.KetQuaDauGia.GiaChot:N0} VNĐ giữ nguyên). Đang chờ đối tác xác nhận trước khi trình Ban Giám đốc / Hội đồng phê duyệt!";
            return RedirectToAction("Delivery", new { id = maPhien });
        }

        // POST: /Auction/RespondPriceAdjustment (Bên còn lại thống nhất đề xuất -> chuyển lên Ban Giám đốc / Hội đồng duyệt cuối cùng)
        [Authorize]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RespondPriceAdjustment(long maPhien, bool approve)
        {
            var auction = await _context.PhienDauGias
                .Include(p => p.KetQuaDauGia)
                .FirstOrDefaultAsync(p => p.MaPhien == maPhien);

            var userId = GetCurrentUserId();
            bool isSeller = auction != null && auction.MaNguoiBan == userId;
            bool isBuyer = auction != null && auction.MaNguoiThangCuoc.HasValue && auction.MaNguoiThangCuoc.Value == userId;
            if (auction?.KetQuaDauGia == null || (!isSeller && !isBuyer))
                return Forbid();

            if (auction.KetQuaDauGia.TrangThaiDieuChinhGia != "CHO_XAC_NHAN")
            {
                TempData["ErrorMessage"] = "Không có đề xuất điều chỉnh giá nào đang chờ xác nhận.";
                return RedirectToAction("Delivery", new { id = maPhien });
            }

            if (auction.KetQuaDauGia.MaNguoiDeXuatDieuChinh == userId)
            {
                TempData["ErrorMessage"] = "Bên tự đề xuất điều chỉnh giá không thể tự xác nhận thay cho phía đối tác!";
                return RedirectToAction("Delivery", new { id = maPhien });
            }

            if (approve)
            {
                auction.KetQuaDauGia.TrangThaiDieuChinhGia = "CHO_HOI_DONG_DUYET";
                _context.NhatKyHeThongs.Add(new NhatKyHeThong
                {
                    MaNguoiThucHien = userId,
                    HanhDong = "THONG_NHAT_PHU_LUC_CHO_DUYET",
                    DoiTuongTacDong = "KET_QUA_DAU_GIA",
                    MaDoiTuong = maPhien,
                    DuLieuCu = $"GiaChot={auction.KetQuaDauGia.GiaChot:N0} -> DeXuatThucThu={auction.KetQuaDauGia.GiaThucTeThanhToan:N0} | LyDo={auction.KetQuaDauGia.LyDoDieuChinhGia}",
                    ThoiGianGhi = DateTime.UtcNow
                });
                TempData["SuccessMessage"] = $"Hai bên đã thống nhất sơ bộ mức thực thu {auction.KetQuaDauGia.GiaThucTeThanhToan:N0} VNĐ. Để chống thông đồng hạ giá, Phụ lục đã được trình lên Ban Giám đốc / Hội đồng thẩm định kiểm tra chứng từ và phê duyệt cuối cùng!";
            }
            else
            {
                auction.KetQuaDauGia.TrangThaiDieuChinhGia = "NONE";
                auction.KetQuaDauGia.GiaThucTeThanhToan = null;
                auction.KetQuaDauGia.LyDoDieuChinhGia = null;
                auction.KetQuaDauGia.MaNguoiDeXuatDieuChinh = null;
                TempData["ErrorMessage"] = "Đã từ chối phụ lục giảm giá. Nếu có tranh chấp hư hỏng hàng, hai bên có thể gửi Minh chứng khiếu nại để Hội đồng phân xử công bằng (0 ⭐ nếu lỗi khách quan)!";
            }

            await _context.SaveChangesAsync();
            return RedirectToAction("Delivery", new { id = maPhien });
        }

        // POST: /Auction/AdminApprovePriceAdjustment (Ban Giám đốc / Hội đồng thẩm định phê duyệt hoặc bác bỏ Phụ lục giảm giá để chống thông đồng)
        [Authorize(Roles = "ADMIN,MODERATOR")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AdminApprovePriceAdjustment(long maPhien, bool approve, string? ghiChu)
        {
            var adminId = GetCurrentUserId();
            var auction = await _context.PhienDauGias
                .Include(p => p.KetQuaDauGia)
                .FirstOrDefaultAsync(p => p.MaPhien == maPhien);

            if (auction?.KetQuaDauGia == null)
                return NotFound();

            if (auction.MaNguoiBan == adminId || auction.MaNguoiThangCuoc == adminId)
            {
                TempData["ErrorMessage"] = "Xung đột lợi ích (Segregation of Duties): Thành viên tham gia phiên không được tự duyệt phụ lục giảm giá cho chính mình!";
                return RedirectToAction("AdminApprovals", new { tab = "deliveries" });
            }

            if (auction.KetQuaDauGia.TrangThaiDieuChinhGia != "CHO_HOI_DONG_DUYET")
            {
                TempData["ErrorMessage"] = $"Phụ lục phiên #{maPhien} không ở trạng thái chờ Hội đồng duyệt ({auction.KetQuaDauGia.TrangThaiDieuChinhGia}).";
                return RedirectToAction("AdminApprovals", new { tab = "deliveries" });
            }

            decimal? proposed = auction.KetQuaDauGia.GiaThucTeThanhToan;
            string note = string.IsNullOrWhiteSpace(ghiChu)
                ? (approve ? "Chứng từ hư hỏng & biên bản đồng kiểm hợp lệ" : "Mức giảm giá chưa đủ cơ sở / nghi vấn thông đồng")
                : ghiChu.Trim();

            if (approve)
            {
                auction.KetQuaDauGia.TrangThaiDieuChinhGia = "DA_DONG_THUAN";
                _context.NhatKyHeThongs.Add(new NhatKyHeThong
                {
                    MaNguoiThucHien = adminId,
                    HanhDong = "DUYET_PHU_LUC_DIEU_CHINH_GIA",
                    DoiTuongTacDong = "KET_QUA_DAU_GIA",
                    MaDoiTuong = maPhien,
                    DuLieuCu = $"GiaChotGoc={auction.KetQuaDauGia.GiaChot:N0} | ThucThuPheDuyet={proposed:N0} | GhiChu={note}",
                    ThoiGianGhi = DateTime.UtcNow
                });
                TempData["SuccessMessage"] = $"Ban Giám đốc / Hội đồng đã phê duyệt Phụ lục điều chỉnh thực thu phiên #{maPhien} còn {proposed:N0} VNĐ (giá gốc {auction.KetQuaDauGia.GiaChot:N0} VNĐ giữ nguyên)!";
            }
            else
            {
                auction.KetQuaDauGia.TrangThaiDieuChinhGia = "BI_TU_CHOI";
                auction.KetQuaDauGia.GiaThucTeThanhToan = null;
                auction.KetQuaDauGia.LyDoDieuChinhGia = $"[Hội đồng bác bỏ đề xuất {proposed:N0} VNĐ]: {note}";
                _context.NhatKyHeThongs.Add(new NhatKyHeThong
                {
                    MaNguoiThucHien = adminId,
                    HanhDong = "TU_CHOI_PHU_LUC_DIEU_CHINH_GIA",
                    DoiTuongTacDong = "KET_QUA_DAU_GIA",
                    MaDoiTuong = maPhien,
                    DuLieuCu = $"GiaChotGoc={auction.KetQuaDauGia.GiaChot:N0} | BacBoDeXuat={proposed:N0} | LyDo={note}",
                    ThoiGianGhi = DateTime.UtcNow
                });
                TempData["ErrorMessage"] = $"Đã BÁC BỎ Phụ lục giảm giá phiên #{maPhien}! Giá hợp đồng giữ nguyên {auction.KetQuaDauGia.GiaChot:N0} VNĐ và đã lưu vết kiểm toán.";
            }

            await _context.SaveChangesAsync();
            return RedirectToAction("AdminApprovals", new { tab = "deliveries" });
        }

        // POST: /Auction/SubmitDeliveryProof (Cán bộ / Chủ tài sản tải lên hợp đồng đã ký & biên bản bàn giao)
        [Authorize]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SubmitDeliveryProof(long maPhien, string donViVanChuyen, string maVanDon, string? anhPhieuGuiHang, IFormFile? fileBienBan, IFormFile? fileHopDongKy, string? ghiChu)
        {
            var auction = await _context.PhienDauGias
                .Include(p => p.MinhChungGiaoNhan)
                .FirstOrDefaultAsync(p => p.MaPhien == maPhien);

            var userId = GetCurrentUserId();
            if (auction == null || (auction.MaNguoiBan != userId && !User.IsInRole("ADMIN") && !User.IsInRole("MODERATOR")))
                return Forbid();

            string? savedBienBanUrl = await SaveUploadedFileAsync(fileBienBan, "delivery");
            string? savedContractUrl = await SaveUploadedFileAsync(fileHopDongKy, "delivery");
            string finalDocPath = !string.IsNullOrEmpty(savedBienBanUrl) ? savedBienBanUrl : (anhPhieuGuiHang ?? "");

            if (string.IsNullOrWhiteSpace(finalDocPath) && string.IsNullOrWhiteSpace(savedContractUrl))
            {
                TempData["ErrorMessage"] = "Vui lòng tải lên ít nhất tệp Biên bản bàn giao hoặc Bản scan Hợp đồng đã ký!";
                return RedirectToAction("Delivery", new { id = maPhien });
            }

            if (string.IsNullOrWhiteSpace(finalDocPath))
            {
                finalDocPath = savedContractUrl!;
            }

            if (auction.MinhChungGiaoNhan == null)
            {
                auction.MinhChungGiaoNhan = new MinhChungGiaoNhan
                {
                    MaPhien = maPhien,
                    DonViVanChuyen = donViVanChuyen,
                    MaVanDon = maVanDon,
                    AnhPhieuGuiHang = finalDocPath,
                    AnhHopDongKy = savedContractUrl,
                    GhiChu = ghiChu,
                    NguoiBanXacNhan = true,
                    TrangThai = "CHO_XAC_NHAN",
                    TrangThaiAdminDuyet = "CHO_ADMIN_DUYET",
                    NgayTao = DateTime.UtcNow
                };
                _context.MinhChungGiaoNhans.Add(auction.MinhChungGiaoNhan);
            }
            else
            {
                if (auction.MinhChungGiaoNhan.TrangThaiAdminDuyet == "DA_DUYET_TANG_DIEM")
                {
                    TempData["ErrorMessage"] = "Hồ sơ giao nhận này đã được Hội đồng chốt cộng sao trước đó, không thể sửa đổi!";
                    return RedirectToAction("Delivery", new { id = maPhien });
                }

                auction.MinhChungGiaoNhan.DonViVanChuyen = donViVanChuyen;
                auction.MinhChungGiaoNhan.MaVanDon = maVanDon;
                auction.MinhChungGiaoNhan.AnhPhieuGuiHang = finalDocPath;
                if (!string.IsNullOrEmpty(savedContractUrl))
                    auction.MinhChungGiaoNhan.AnhHopDongKy = savedContractUrl;
                auction.MinhChungGiaoNhan.GhiChu = ghiChu;
                auction.MinhChungGiaoNhan.NguoiBanXacNhan = true;
                auction.MinhChungGiaoNhan.TrangThai = "CHO_XAC_NHAN";
            }

            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = "Đã lưu hợp đồng & biên bản bàn giao vào kho lưu trữ bảo mật! Đối tác trúng giá có thể đối chứng và xác nhận nghiệm thu.";
            return RedirectToAction("Delivery", new { id = maPhien });
        }

        // POST: /Auction/ConfirmReceived (Đối tác trúng giá tải ảnh nghiệm thu / hợp đồng & xác nhận hoàn tất)
        [Authorize]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ConfirmReceived(long maPhien, string? anhNhanHang, IFormFile? fileAnhNhanHang, IFormFile? fileHopDongKy)
        {
            var auction = await _context.PhienDauGias
                .Include(p => p.TaiSan)
                .Include(p => p.KetQuaDauGia)
                .Include(p => p.MinhChungGiaoNhan)
                .FirstOrDefaultAsync(p => p.MaPhien == maPhien);

            var userId = GetCurrentUserId();
            if (auction == null || auction.MaNguoiThangCuoc != userId)
                return Forbid();

            if (auction.MinhChungGiaoNhan == null || string.IsNullOrWhiteSpace(auction.MinhChungGiaoNhan.AnhPhieuGuiHang))
            {
                TempData["ErrorMessage"] = "Chưa có biên bản xuất kho/bàn giao từ Chủ tài sản! Vui lòng yêu cầu Chủ tài sản tải lên biên bản bàn giao trước khi nghiệm thu.";
                return RedirectToAction("Delivery", new { id = maPhien });
            }

            if (auction.MinhChungGiaoNhan.TrangThaiAdminDuyet == "DA_DUYET_TANG_DIEM")
            {
                TempData["ErrorMessage"] = "Giao dịch này đã được Hội đồng hoàn tất thẩm định trước đó.";
                return RedirectToAction("Delivery", new { id = maPhien });
            }

            string? savedReceiveUrl = await SaveUploadedFileAsync(fileAnhNhanHang, "delivery");
            string? savedContractUrl = await SaveUploadedFileAsync(fileHopDongKy, "delivery");
            string? finalReceivePath = !string.IsNullOrEmpty(savedReceiveUrl) ? savedReceiveUrl : anhNhanHang;

            auction.MinhChungGiaoNhan.NguoiMuaXacNhan = true;
            auction.MinhChungGiaoNhan.AnhNhanHang = finalReceivePath;
            if (!string.IsNullOrEmpty(savedContractUrl))
            {
                auction.MinhChungGiaoNhan.AnhHopDongKy = savedContractUrl;
            }
            auction.MinhChungGiaoNhan.TrangThai = "HOAN_TAT_HOP_LE";
            auction.MinhChungGiaoNhan.TrangThaiAdminDuyet = "CHO_ADMIN_DUYET";
            auction.MinhChungGiaoNhan.NgayHoanTat = DateTime.UtcNow;

            auction.TrangThai = "HOAN_TAT";
            if (auction.TaiSan != null) auction.TaiSan.TrangThaiTaiSan = "DA_THANH_LY";
            if (auction.KetQuaDauGia != null) auction.KetQuaDauGia.TrangThaiKetQua = "DA_BAN_GIAO_HOAN_TAT";

            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = "Xác nhận nghiệm thu bàn giao tài sản thành công! Hồ sơ đã gửi Hội đồng thẩm định phê duyệt nâng điểm tín nhiệm (+1 ⭐, tối đa 7/7 ⭐).";
            return RedirectToAction("Delivery", new { id = maPhien });
        }

        // POST: /Auction/ReportDeadbeat (Giữ tương thích route cũ & chuyển về luồng khiếu nại có minh chứng)
        [Authorize]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public Task<IActionResult> ReportDeadbeat(long maPhien, string lyDo, IFormFile? fileMinhChung)
            => SubmitDisputeReport(maPhien, lyDo, fileMinhChung);

        // POST: /Auction/SubmitDisputeReport (Cả Bên bán và Bên mua đều có quyền đăng chứng từ khiếu nại / bùng kèo / thất bại lên Hội đồng)
        [Authorize]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SubmitDisputeReport(long maPhien, string lyDo, IFormFile? fileMinhChung)
        {
            var auction = await _context.PhienDauGias
                .Include(p => p.TaiSan)
                .Include(p => p.MinhChungGiaoNhan)
                .FirstOrDefaultAsync(p => p.MaPhien == maPhien);

            var userId = GetCurrentUserId();
            bool isSeller = auction != null && auction.MaNguoiBan == userId;
            bool isBuyer = auction != null && auction.MaNguoiThangCuoc.HasValue && auction.MaNguoiThangCuoc.Value == userId;
            bool isAdminOrMod = User.IsInRole("ADMIN") || User.IsInRole("MODERATOR");

            if (auction == null || (!isSeller && !isBuyer && !isAdminOrMod))
                return Forbid();

            if (string.IsNullOrWhiteSpace(lyDo))
            {
                TempData["ErrorMessage"] = "Vui lòng nhập lý do khiếu nại / báo cáo sự cố giao dịch.";
                return RedirectToAction("Delivery", new { id = maPhien });
            }

            if (auction.MinhChungGiaoNhan != null && auction.MinhChungGiaoNhan.TrangThaiAdminDuyet != "CHO_ADMIN_DUYET")
            {
                TempData["ErrorMessage"] = "Hồ sơ giao nhận này đã được Hội đồng ra quyết định cuối cùng, không thể gửi khiếu nại lại.";
                return RedirectToAction("Delivery", new { id = maPhien });
            }

            string? disputeFile = await SaveUploadedFileAsync(fileMinhChung, "delivery");

            if (auction.MinhChungGiaoNhan == null)
            {
                auction.MinhChungGiaoNhan = new MinhChungGiaoNhan
                {
                    MaPhien = maPhien,
                    DonViVanChuyen = "KHIEU_NAI_SU_CO",
                    MaVanDon = $"KN-{maPhien}-{DateTime.UtcNow:yyyyMMdd}",
                    TrangThai = "KHIEU_NAI_BUNG_KEO",
                    TrangThaiAdminDuyet = "CHO_ADMIN_DUYET",
                    AnhMinhChungKhieuNai = disputeFile,
                    VaiTroNguoiKhieuNai = isSeller ? "SELLER" : (isBuyer ? "BUYER" : "COUNCIL"),
                    LyDoKhieuNai = lyDo.Trim(),
                    GhiChu = lyDo.Trim(),
                    NgayTao = DateTime.UtcNow
                };
                _context.MinhChungGiaoNhans.Add(auction.MinhChungGiaoNhan);
            }
            else
            {
                auction.MinhChungGiaoNhan.TrangThai = "KHIEU_NAI_BUNG_KEO";
                auction.MinhChungGiaoNhan.TrangThaiAdminDuyet = "CHO_ADMIN_DUYET";
                if (!string.IsNullOrEmpty(disputeFile))
                    auction.MinhChungGiaoNhan.AnhMinhChungKhieuNai = disputeFile;
                auction.MinhChungGiaoNhan.VaiTroNguoiKhieuNai = isSeller ? "SELLER" : (isBuyer ? "BUYER" : "COUNCIL");
                auction.MinhChungGiaoNhan.LyDoKhieuNai = lyDo.Trim();
                auction.MinhChungGiaoNhan.GhiChu = lyDo.Trim();
            }

            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = "Đã gửi hồ sơ khiếu nại & tài liệu đối chứng lên Hội đồng thẩm định để xem xét cộng/trừ điểm tín nhiệm công bằng theo quy định!";
            return RedirectToAction("Delivery", new { id = maPhien });
        }

        // GET: /Auction/AdminApprovals (Bảng điều khiển Admin & Hội đồng kiểm duyệt)
        [Authorize(Roles = "ADMIN,MODERATOR")]
        [HttpGet]
        public async Task<IActionResult> AdminApprovals()
        {
            await _finalizer.FinalizeAllExpiredAsync();

            var pendingAuctions = await _context.PhienDauGias
                .Include(p => p.TaiSan)
                .Include(p => p.NguoiBan)
                .Where(p => p.TrangThaiKiemDuyet == "CHO_ADMIN_DUYET")
                .OrderByDescending(p => p.NgayTao)
                .ToListAsync();

            var pendingDeliveries = await _context.MinhChungGiaoNhans
                .Include(m => m.PhienDauGia)
                    .ThenInclude(p => p!.TaiSan)
                .Include(m => m.PhienDauGia)
                    .ThenInclude(p => p!.NguoiBan)
                .Include(m => m.PhienDauGia)
                    .ThenInclude(p => p!.NguoiThangCuoc)
                .Where(m => m.TrangThaiAdminDuyet == "CHO_ADMIN_DUYET")
                .OrderByDescending(m => m.NgayTao)
                .ToListAsync();

            var pendingAddendums = await _context.PhienDauGias
                .Include(p => p.TaiSan)
                .Include(p => p.NguoiBan)
                .Include(p => p.NguoiThangCuoc)
                .Include(p => p.KetQuaDauGia)
                .Where(p => p.KetQuaDauGia != null && p.KetQuaDauGia.TrangThaiDieuChinhGia == "CHO_HOI_DONG_DUYET")
                .OrderByDescending(p => p.NgayTao)
                .ToListAsync();

            var users = await _context.NguoiDungs
                .Include(u => u.TinNhiem)
                .OrderByDescending(u => u.MaNguoiDung)
                .ToListAsync();

            var trustLogs = await _context.LichSuTinNhiems
                .Include(l => l.NguoiDung)
                .Include(l => l.NguoiDuyet)
                .OrderByDescending(l => l.ThoiGian)
                .Take(20)
                .ToListAsync();

            var vm = new AdminApprovalsViewModel
            {
                DanhSachPhienChoDuyet = pendingAuctions,
                DanhSachGiaoNhanChoDuyet = pendingDeliveries,
                DanhSachPhuLucChoDuyet = pendingAddendums,
                DanhSachThanhVien = users,
                LichSuTinNhiemGanDay = trustLogs
            };

            return View(vm);
        }

        // POST: /Auction/UpdateUserRole
        [Authorize(Roles = "ADMIN")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateUserRole(long maNguoiDung, string vaiTroMoi)
        {
            var user = await _context.NguoiDungs.FindAsync(maNguoiDung);
            if (user == null) return NotFound();

            string normalized = vaiTroMoi.Trim().ToUpperInvariant();
            if (normalized != "USER" && normalized != "MODERATOR" && normalized != "ADMIN")
                return BadRequest();

            user.VaiTro = normalized;
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = $"Đã cập nhật vai trò của thành viên {user.HoVaTen} ({user.Email}) thành [{user.VaiTro}] thành công!";
            return RedirectToAction("AdminApprovals");
        }

        // POST: /Auction/AdjustUserScore (Điều chỉnh Điểm Tín Nhiệm + ghi lịch sử LichSuTinNhiem)
        [Authorize(Roles = "ADMIN,MODERATOR")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AdjustUserScore(long maNguoiDung, int diemMoi, string? lyDo)
        {
            var adminId = GetCurrentUserId();
            if (maNguoiDung == adminId)
            {
                TempData["ErrorMessage"] = "Cơ chế kiểm soát nội bộ: Bạn không được tự điều chỉnh điểm tín nhiệm cho tài khoản của chính mình!";
                return RedirectToAction("AdminApprovals");
            }

            if (string.IsNullOrWhiteSpace(lyDo))
            {
                TempData["ErrorMessage"] = "Quy định kiểm toán: Bắt buộc phải nhập lý do rõ ràng khi điều chỉnh điểm tín nhiệm thủ công!";
                return RedirectToAction("AdminApprovals", new { tab = "roles" });
            }

            int clampedScore = Math.Clamp(diemMoi, 1, 7);
            string reason = lyDo.Trim();

            await ApplyTrustScoreChangeAsync(
                targetUserId: maNguoiDung,
                newScore: clampedScore,
                maPhien: null,
                approvedByUserId: adminId,
                loaiBienDong: "HOI_DONG_DIEU_CHINH",
                lyDo: reason,
                incrementSuccess: false,
                incrementDefault: false,
                deltaPrecheckBlacklist: false);

            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = $"Đã điều chỉnh Điểm Tín Nhiệm thành {clampedScore}/7 ⭐ và ghi nhận vào nhật ký kiểm toán!";
            return RedirectToAction("AdminApprovals");
        }

        // POST: /Auction/ToggleUserBlock
        [Authorize(Roles = "ADMIN,MODERATOR")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleUserBlock(long maNguoiDung, string? lyDo)
        {
            var adminId = GetCurrentUserId();
            if (maNguoiDung == adminId)
            {
                TempData["ErrorMessage"] = "Không thể tự khóa tài khoản đang đăng nhập của chính mình!";
                return RedirectToAction("AdminApprovals");
            }

            var user = await _context.NguoiDungs.FindAsync(maNguoiDung);
            if (user == null) return NotFound();

            user.IsBlocked = !user.IsBlocked;
            user.LyDoKhoa = user.IsBlocked ? (lyDo ?? "Bị khóa bởi Hội đồng kiểm duyệt do vi phạm quy chế") : null;

            _context.NhatKyHeThongs.Add(new NhatKyHeThong
            {
                MaNguoiThucHien = adminId,
                HanhDong = user.IsBlocked ? "KHOA_TAI_KHOAN" : "MO_KHOA_TAI_KHOAN",
                DoiTuongTacDong = "NGUOI_DUNG",
                MaDoiTuong = maNguoiDung,
                DuLieuCu = user.LyDoKhoa ?? "Mở khóa tài khoản",
                ThoiGianGhi = DateTime.UtcNow
            });

            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = user.IsBlocked
                ? $"Đã khóa tài khoản {user.HoVaTen}!"
                : $"Đã mở khóa tài khoản {user.HoVaTen} thành công!";
            return RedirectToAction("AdminApprovals");
        }

        // POST: /Auction/UpdateRoleByEmail
        [Authorize(Roles = "ADMIN")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateRoleByEmail(string email, string vaiTroMoi)
        {
            if (string.IsNullOrWhiteSpace(email))
            {
                TempData["ErrorMessage"] = "Vui lòng nhập địa chỉ Email thành viên cần phân quyền!";
                return RedirectToAction("AdminApprovals");
            }

            var user = await _context.NguoiDungs.FirstOrDefaultAsync(u => u.Email.ToLower() == email.Trim().ToLower());
            if (user == null)
            {
                TempData["ErrorMessage"] = $"Không tìm thấy thành viên nào có Email là: {email}";
                return RedirectToAction("AdminApprovals");
            }

            string normalized = vaiTroMoi.Trim().ToUpperInvariant();
            if (normalized != "USER" && normalized != "MODERATOR" && normalized != "ADMIN")
                return BadRequest();

            user.VaiTro = normalized;
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = $"Đã phân quyền thành công! Thành viên [{user.HoVaTen}] ({user.Email}) hiện có vai trò [{user.VaiTro}].";
            return RedirectToAction("AdminApprovals");
        }

        // POST: /Auction/AdminApproveAuction (Hội đồng thẩm định phê duyệt hồ sơ & BẮT ĐẦU TÍNH GIỜ ĐẤU GIÁ)
        [Authorize(Roles = "ADMIN,MODERATOR")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AdminApproveAuction(long maPhien, string approveType, string? ghiChu)
        {
            var adminId = GetCurrentUserId();
            var auction = await _context.PhienDauGias
                .Include(p => p.TaiSan)
                .FirstOrDefaultAsync(p => p.MaPhien == maPhien);

            if (auction == null) return NotFound();

            if (auction.MaNguoiBan == adminId)
            {
                TempData["ErrorMessage"] = "Xung đột lợi ích (Segregation of Duties): Cán bộ lập đề xuất không được tự thẩm định hồ sơ tài sản của chính mình!";
                return RedirectToAction("AdminApprovals");
            }

            if (auction.TrangThaiKiemDuyet != "CHO_ADMIN_DUYET")
            {
                TempData["ErrorMessage"] = $"Hồ sơ #{maPhien} đã được xử lý trước đó ({auction.TrangThaiKiemDuyet}), không thể phê duyệt trùng!";
                return RedirectToAction("AdminApprovals");
            }

            var now = DateTime.UtcNow;
            auction.MaNguoiDuyet = adminId;
            auction.NgayDuyet = now;

            if (approveType == "PHE_DUYET" || approveType == "DUYET_MIEN_PHI" || approveType == "DUYET_THU_PHI")
            {
                int hours = Math.Clamp(auction.ThoiLuongGio, 1, 720);
                auction.TrangThaiKiemDuyet = "DA_DUYET_LEN_SAN";
                auction.TrangThai = "DANG_DIEN_RA";
                auction.ThoiDiemBatDau = now;
                auction.ThoiDiemKetThuc = now.AddHours(hours);
                auction.PhiSan = 0m;
                auction.GhiChuKiemDuyet = ghiChu ?? "Hồ sơ kỹ thuật và chứng từ xuất xứ tài sản đã được Hội đồng thẩm định phê duyệt mở sàn.";
                if (auction.TaiSan != null) auction.TaiSan.TrangThaiTaiSan = "DANG_MO_PHIEN";

                TempData["SuccessMessage"] = $"Đã phê duyệt hồ sơ #{auction.MaPhien}! Đồng hồ đếm ngược {hours} giờ bắt đầu chạy công khai trên Sảnh Đấu Giá.";
            }
            else
            {
                auction.TrangThaiKiemDuyet = "TU_CHOI";
                auction.TrangThai = "DA_HUY";
                auction.GhiChuKiemDuyet = ghiChu ?? "Hồ sơ pháp lý hoặc chứng từ kiểm định chưa đạt tiêu chuẩn.";
                if (auction.TaiSan != null) auction.TaiSan.TrangThaiTaiSan = "CO_THE_DAU_LAI";

                TempData["ErrorMessage"] = $"Đã từ chối hồ sơ tài sản #{auction.MaPhien}. Lý do: {auction.GhiChuKiemDuyet}";
            }

            await _context.SaveChangesAsync();
            return RedirectToAction("AdminApprovals");
        }

        // POST: /Auction/AdminApproveDelivery (Hội đồng duyệt hoàn tất +1⭐, phạt bên vi phạm -2⭐, hoặc hủy khách quan 0⭐ do sự cố vận chuyển)
        [Authorize(Roles = "ADMIN,MODERATOR")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AdminApproveDelivery(long maMinhChung, bool isSuccess, string? ghiChu, string? targetViolation = "BUYER", bool isNeutralCancel = false)
        {
            var adminId = GetCurrentUserId();

            await using var tx = await _context.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
            try
            {
                var mc = await _context.MinhChungGiaoNhans
                    .FromSqlInterpolated($"SELECT * FROM MinhChungGiaoNhan WITH (UPDLOCK, ROWLOCK) WHERE MaMinhChung = {maMinhChung}")
                    .FirstOrDefaultAsync();

                if (mc == null)
                {
                    await tx.RollbackAsync();
                    return NotFound();
                }

                // CHỐNG DUYỆT TRÙNG NÂNG SAO NHIỀU LẦN
                if (mc.TrangThaiAdminDuyet != "CHO_ADMIN_DUYET")
                {
                    await tx.RollbackAsync();
                    TempData["ErrorMessage"] = $"Hồ sơ giao nhận #{maMinhChung} đã được Hội đồng chốt quyết định trước đó ({mc.TrangThaiAdminDuyet}). Không thể duyệt trùng!";
                    return RedirectToAction("AdminApprovals");
                }

                var auction = await _context.PhienDauGias
                    .Include(p => p.TaiSan)
                    .Include(p => p.KetQuaDauGia)
                    .FirstOrDefaultAsync(p => p.MaPhien == mc.MaPhien);

                if (auction == null)
                {
                    await tx.RollbackAsync();
                    return NotFound();
                }

                // CHỐNG TỰ DUYỆT SAO CHO CHÍNH MÌNH
                if (auction.MaNguoiBan == adminId || auction.MaNguoiThangCuoc == adminId)
                {
                    await tx.RollbackAsync();
                    TempData["ErrorMessage"] = "Xung đột lợi ích: Thành viên tham gia phiên (Bên bán hoặc Bên thắng) không được tự duyệt cộng điểm tín nhiệm cho chính mình!";
                    return RedirectToAction("AdminApprovals");
                }

                mc.AdminGhiChu = ghiChu;
                mc.NgayAdminDuyet = DateTime.UtcNow;

                if (isSuccess)
                {
                    if (auction.KetQuaDauGia?.TrangThaiDieuChinhGia == "CHO_XAC_NHAN" || auction.KetQuaDauGia?.TrangThaiDieuChinhGia == "CHO_HOI_DONG_DUYET")
                    {
                        await tx.RollbackAsync();
                        TempData["ErrorMessage"] = $"Phiên #{auction.MaPhien} đang có Phụ lục điều chỉnh giảm giá chưa hoàn tất phê duyệt chống thông đồng ({auction.KetQuaDauGia.TrangThaiDieuChinhGia}). Vui lòng xử lý Phụ lục trước khi duyệt hoàn tất!";
                        return RedirectToAction("AdminApprovals", new { tab = "deliveries" });
                    }

                    mc.TrangThaiAdminDuyet = "DA_DUYET_TANG_DIEM";
                    auction.TrangThai = "HOAN_TAT";
                    if (auction.TaiSan != null) auction.TaiSan.TrangThaiTaiSan = "DA_THANH_LY";
                    if (auction.KetQuaDauGia != null)
                    {
                        auction.KetQuaDauGia.TrangThaiKetQua = "DA_BAN_GIAO_HOAN_TAT";
                        auction.KetQuaDauGia.DaXacNhanThanhToan = true;
                        auction.KetQuaDauGia.NgayXacNhanThanhToan ??= DateTime.UtcNow;
                    }

                    if (auction.MaNguoiThangCuoc.HasValue)
                    {
                        var buyerCredit = await _context.TinNhiemNguoiDungs.FirstOrDefaultAsync(t => t.MaNguoiDung == auction.MaNguoiThangCuoc.Value);
                        int curBuyerScore = buyerCredit?.DiemTinNhiem ?? 5;
                        await ApplyTrustScoreChangeAsync(
                            targetUserId: auction.MaNguoiThangCuoc.Value,
                            newScore: Math.Min(7, curBuyerScore + 1),
                            maPhien: auction.MaPhien,
                            approvedByUserId: adminId,
                            loaiBienDong: "HOAN_TAT_GIAO_NHAN",
                            lyDo: $"Hoàn tất thanh toán, hợp đồng & nghiệm thu phiên #{auction.MaPhien}: {ghiChu ?? "Hồ sơ hợp lệ"}",
                            incrementSuccess: true,
                            incrementDefault: false,
                            deltaPrecheckBlacklist: false,
                            releaseBlockedCredit: auction.GiaHienTai);
                    }

                    var sellerCredit = await _context.TinNhiemNguoiDungs.FirstOrDefaultAsync(t => t.MaNguoiDung == auction.MaNguoiBan);
                    int curSellerScore = sellerCredit?.DiemTinNhiem ?? 5;
                    await ApplyTrustScoreChangeAsync(
                        targetUserId: auction.MaNguoiBan,
                        newScore: Math.Min(7, curSellerScore + 1),
                        maPhien: auction.MaPhien,
                        approvedByUserId: adminId,
                        loaiBienDong: "HOAN_TAT_GIAO_NHAN",
                        lyDo: $"Hoàn tất bàn giao tài sản phiên #{auction.MaPhien}: {ghiChu ?? "Hồ sơ hợp lệ"}",
                        incrementSuccess: true,
                        incrementDefault: false,
                        deltaPrecheckBlacklist: false);

                    TempData["SuccessMessage"] = "Duyệt giao dịch thành công! Điểm tín nhiệm của Bên thắng & Chủ tài sản đã được cộng (+1 ⭐, tối đa 7/7 ⭐) và lưu vết lịch sử.";
                }
                else if (isNeutralCancel)
                {
                    mc.TrangThaiAdminDuyet = "HUY_KHACH_QUAN";
                    auction.TrangThai = "DA_HUY";
                    if (auction.TaiSan != null) auction.TaiSan.TrangThaiTaiSan = "CO_THE_DAU_LAI";
                    if (auction.KetQuaDauGia != null)
                    {
                        auction.KetQuaDauGia.TrangThaiKetQua = "HUY_KHACH_QUAN_KHONG_PHAT";
                        auction.KetQuaDauGia.GhiChuKetQua = $"Hủy giao dịch khách quan (sự cố vận chuyển/thỏa thuận 0⭐): {ghiChu ?? "Không bên nào bị trừ điểm"}";
                    }

                    TempData["SuccessMessage"] = "Đã chốt Hủy Giao Dịch Khách Quan (0 ⭐ thay đổi cho cả Bên bán & Bên mua) và mở khóa tài sản để đấu giá lại đúng hiện trạng!";
                }
                else
                {
                    bool penalizeSeller = string.Equals(targetViolation, "SELLER", StringComparison.OrdinalIgnoreCase);
                    mc.TrangThaiAdminDuyet = penalizeSeller ? "BAC_BO_LOI_BEN_BAN" : "BAC_BO_BUNG_KEO";
                    auction.TrangThai = "THAT_BAI_BUNG_KEO";
                    if (auction.TaiSan != null) auction.TaiSan.TrangThaiTaiSan = penalizeSeller ? "BI_TU_CHOI" : "CO_THE_DAU_LAI";

                    long? penalizedUserId = penalizeSeller ? auction.MaNguoiBan : auction.MaNguoiThangCuoc;
                    if (penalizedUserId.HasValue)
                    {
                        var ghostCredit = await _context.TinNhiemNguoiDungs.FirstOrDefaultAsync(t => t.MaNguoiDung == penalizedUserId.Value);
                        int curGhostScore = ghostCredit?.DiemTinNhiem ?? 5;
                        await ApplyTrustScoreChangeAsync(
                            targetUserId: penalizedUserId.Value,
                            newScore: Math.Max(1, curGhostScore - 2),
                            maPhien: auction.MaPhien,
                            approvedByUserId: adminId,
                            loaiBienDong: penalizeSeller ? "VI_PHAM_HO_SO_NOI_BO" : "BUNG_KEO_VI_PHAM",
                            lyDo: penalizeSeller
                                ? $"Ban Giám đốc / Hội đồng ghi nhận lỗi Cán bộ / Phòng ban đề xuất (sai mô tả hoặc từ chối bàn giao) phiên #{auction.MaPhien}: {ghiChu ?? "Theo minh chứng khiếu nại"}"
                                : $"Hội đồng xác nhận Bên thắng vi phạm/từ chối ký hợp đồng phiên #{auction.MaPhien}: {ghiChu ?? "Theo hồ sơ đối soát"}",
                            incrementSuccess: false,
                            incrementDefault: !penalizeSeller,
                            deltaPrecheckBlacklist: !penalizeSeller);
                    }

                    TempData["ErrorMessage"] = penalizeSeller
                        ? "Đã xử lý khiếu nại: ghi nhận lỗi kiểm toán nội bộ phía Cán bộ/Đơn vị đề xuất (-2 ⭐, không đưa doanh nghiệp vào Blacklist) và bảo toàn nguyên vẹn điểm tín nhiệm cho Đối tác mua!"
                        : "Đã xác nhận Bên thắng vi phạm bỏ thầu, áp dụng chế tài cố định (-2 ⭐) và lưu vết kiểm toán!";
                }

                await _context.SaveChangesAsync();
                await tx.CommitAsync();
                return RedirectToAction("AdminApprovals");
            }
            catch (Exception)
            {
                await tx.RollbackAsync();
                TempData["ErrorMessage"] = "Có lỗi khi phê duyệt hồ sơ giao nhận. Vui lòng thử lại!";
                return RedirectToAction("AdminApprovals");
            }
        }

        private async Task ApplyTrustScoreChangeAsync(
            long targetUserId,
            int newScore,
            long? maPhien,
            long? approvedByUserId,
            string loaiBienDong,
            string lyDo,
            bool incrementSuccess,
            bool incrementDefault,
            bool deltaPrecheckBlacklist,
            decimal releaseBlockedCredit = 0m)
        {
            var now = DateTime.UtcNow;
            var credit = await _context.TinNhiemNguoiDungs.FirstOrDefaultAsync(t => t.MaNguoiDung == targetUserId);
            var user = await _context.NguoiDungs.FirstOrDefaultAsync(u => u.MaNguoiDung == targetUserId);

            if (credit == null)
            {
                credit = new TinNhiemNguoiDung
                {
                    MaNguoiDung = targetUserId,
                    DiemTinNhiem = 5,
                    DiemUyTin = 50,
                    NgayCapNhat = now
                };
                _context.TinNhiemNguoiDungs.Add(credit);
            }

            int oldScore = credit.DiemTinNhiem;
            int finalScore = Math.Clamp(newScore, 1, 7);

            credit.DiemTinNhiem = finalScore;
            if (incrementSuccess)
            {
                credit.SoDonThanhCong += 1;
                credit.DiemUyTin = Math.Min(100, credit.DiemUyTin + 10);
            }
            if (incrementDefault)
            {
                credit.SoLanBungKeo += 1;
                credit.DiemUyTin = Math.Max(0, credit.DiemUyTin - 30);
                credit.HanMucTamKhoa = 0;
                if (deltaPrecheckBlacklist && (finalScore <= 2 || credit.SoLanBungKeo >= 2))
                {
                    credit.IsBlacklisted = true;
                    credit.LyDoKhoa = lyDo;
                }
            }
            if (releaseBlockedCredit > 0m)
            {
                credit.HanMucTamKhoa = Math.Max(0, credit.HanMucTamKhoa - releaseBlockedCredit);
            }
            credit.NgayCapNhat = now;

            if (user != null)
            {
                user.DiemUyTin = finalScore;
            }

            _context.LichSuTinNhiems.Add(new LichSuTinNhiem
            {
                MaNguoiDung = targetUserId,
                MaPhien = maPhien,
                MaNguoiDuyet = approvedByUserId,
                DiemCu = oldScore,
                DiemMoi = finalScore,
                ChenhLech = finalScore - oldScore,
                LoaiBienDong = loaiBienDong,
                LyDo = lyDo.Length > 500 ? lyDo.Substring(0, 500) : lyDo,
                ThoiGian = now
            });
        }

        // GET: /Auction/AiPriceAdvice
        [HttpGet]
        public IActionResult AiPriceAdvice(decimal giaKhoiDiem, string danhMuc)
        {
            var advice = _aiAdvisor.SuggestAuctionPricing(danhMuc, giaKhoiDiem);
            return Json(advice);
        }

        private long GetCurrentUserId()
        {
            var claim = User.FindFirst(ClaimTypes.NameIdentifier);
            if (claim != null && long.TryParse(claim.Value, out long id))
            {
                return id;
            }
            return 0;
        }

        private static string MaskDisplayName(string? fullName)
        {
            if (string.IsNullOrWhiteSpace(fullName)) return "Đối tác ẩn danh";
            var parts = fullName.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length <= 1) return fullName[0] + "***";
            return $"{parts[0]} *** {parts[^1]}";
        }
    }
}
