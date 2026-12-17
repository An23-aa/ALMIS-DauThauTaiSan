using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SanGiaoDichTrungGian.Models;
using SanGiaoDichTrungGian.Services;
using System.Security.Claims;

namespace SanGiaoDichTrungGian.Controllers
{
    public class AuctionController : Controller
    {
        private readonly EscrowDbContext _context;
        private readonly IAiAuctionAdvisorService _aiAdvisor;

        public AuctionController(EscrowDbContext context, IAiAuctionAdvisorService aiAdvisor)
        {
            _context = context;
            _aiAdvisor = aiAdvisor;
        }

        // GET: /Auction (Sảnh đấu giá chỉ hiển thị phiên ĐÃ ĐƯỢC ADMIN DUYỆT)
        [HttpGet]
        public async Task<IActionResult> Index(string? danhMuc, string? hinhThuc, string? tuKhoa)
        {
            var query = _context.PhienDauGias
                .Include(p => p.NguoiBan)
                .Include(p => p.NguoiThangCuoc)
                .Where(p => p.TrangThaiKiemDuyet == "DA_DUYET_LEN_SAN") // CHỈ HIỂN THỊ PHIÊN ĐÃ DUYỆT GIẤY TỜ & PHÍ SÀN
                .AsNoTracking();

            if (!string.IsNullOrEmpty(danhMuc) && danhMuc != "ALL")
            {
                if (danhMuc == "KHAC")
                    query = query.Where(p => p.DanhMuc != "XE_CO" && p.DanhMuc != "CONG_NGHE");
                else
                    query = query.Where(p => p.DanhMuc == danhMuc);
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
                query = query.Where(p => p.TieuDe.Contains(tuKhoa) || (p.MoTaChiTiet != null && p.MoTaChiTiet.Contains(tuKhoa)));
            }

            var auctions = await query
                .OrderByDescending(p => p.TrangThai == "DANG_DIEN_RA")
                .ThenBy(p => p.ThoiDiemKetThuc)
                .ToListAsync();

            ViewBag.CurrentDanhMuc = danhMuc ?? "ALL";
            ViewBag.CurrentHinhThuc = hinhThuc ?? "ALL";
            ViewBag.TuKhoa = tuKhoa ?? "";

            // Thống kê nhanh
            ViewBag.TotalActive = auctions.Count(a => a.TrangThai == "DANG_DIEN_RA");
            ViewBag.TotalLive = auctions.Count(a => a.HinhThucDauGia == "TRUC_TIEP" && a.TrangThai == "DANG_DIEN_RA");

            // Lấy thông tin điểm tín nhiệm người dùng hiện tại nếu đã đăng nhập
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

        // GET: /Auction/Create
        [Authorize]
        [HttpGet]
        public IActionResult Create()
        {
            return View(new CreateAuctionViewModel());
        }

        private async Task<string?> SaveUploadedFileAsync(IFormFile? file, string subFolder)
        {
            if (file == null || file.Length == 0) return null;

            var uploadsFolder = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "uploads", subFolder);
            if (!Directory.Exists(uploadsFolder))
            {
                Directory.CreateDirectory(uploadsFolder);
            }

            var extension = Path.GetExtension(file.FileName);
            var safeFileName = $"{Guid.NewGuid():N}{extension}";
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
            var imagePaths = new List<string>();
            var videoPaths = new List<string>();
            var docPaths = new List<string>();

            // 1. Xử lý nhiều tệp ảnh sản phẩm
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

            // 2. Xử lý nhiều tệp video thực tế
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

            // 3. Xử lý nhiều tệp giấy tờ kiểm định / cà vẹt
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

            // Bắt buộc phải có ít nhất 1 ảnh sản phẩm (tải lên hoặc link)
            if (imagePaths.Count == 0 && string.IsNullOrWhiteSpace(model.HinhAnhDaiDien))
            {
                ModelState.AddModelError("HinhAnhDaiDien", "Vui lòng chọn ít nhất 1 ảnh sản phẩm tải lên từ thiết bị hoặc dán link ảnh!");
            }

            // Kiểm tra giấy tờ kiểm định với tài sản giá trị cao
            if (model.LoaiHangHoa == "GIA_TRI_CAO" && docPaths.Count == 0 && string.IsNullOrWhiteSpace(model.AnhGiayToKiemDinh))
            {
                ModelState.AddModelError("AnhGiayToKiemDinh", "Đối với tài sản giá trị cao (xe công vụ, máy móc thiết bị), bắt buộc phải tải lên tệp Cà vẹt xe / Hóa đơn VAT / Chứng từ kiểm định để Hội đồng thẩm định phê duyệt!");
            }

            if (!ModelState.IsValid)
                return View(model);

            var userId = GetCurrentUserId();

            var phien = new PhienDauGia
            {
                MaNguoiBan = userId,
                TieuDe = model.TieuDe.Trim(),
                MoTaChiTiet = model.MoTaChiTiet,
                DanhMuc = model.DanhMuc,
                LoaiHangHoa = model.LoaiHangHoa,
                DiemTinNhiemYeuCau = model.DiemTinNhiemYeuCau,
                PhiSan = 0m,
                TrangThaiThanhToanPhi = "MIEN_PHI",
                MaGiaoDichPhi = $"TS{DateTime.UtcNow.Ticks % 1000000}",
                HinhAnhDaiDien = model.HinhAnhDaiDien,
                DanhSachHinhAnh = imagePaths.Count > 0 ? System.Text.Json.JsonSerializer.Serialize(imagePaths) : null,
                VideoDemoUrl = model.VideoDemoUrl,
                DanhSachVideo = videoPaths.Count > 0 ? System.Text.Json.JsonSerializer.Serialize(videoPaths) : null,
                AnhGiayToKiemDinh = docPaths.Count > 0 ? (docPaths.Count == 1 ? docPaths.First() : System.Text.Json.JsonSerializer.Serialize(docPaths)) : model.AnhGiayToKiemDinh,
                TrangThaiKiemDuyet = "CHO_ADMIN_DUYET", // Gửi thẳng cho Hội đồng thẩm định duyệt hồ sơ
                HinhThucDauGia = model.HinhThucDauGia,
                GiaKhoiDiem = model.GiaKhoiDiem,
                BuocGiaToiThieu = model.BuocGiaToiThieu,
                GiaMuaNgay = model.GiaMuaNgay,
                GiaHienTai = model.GiaKhoiDiem,
                ThoiDiemBatDau = DateTime.UtcNow,
                ThoiDiemKetThuc = DateTime.UtcNow.AddHours(model.ThoiLuongGio),
                TrangThai = "DANG_DIEN_RA",
                TongLuotDau = 0,
                NgayTao = DateTime.UtcNow
            };

            _context.PhienDauGias.Add(phien);
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = $"Lập đề xuất thanh lý tài sản #{phien.MaPhien} thành công! Hồ sơ kỹ thuật đã được chuyển đến Hội đồng thẩm định.";
            return RedirectToAction("MyAuctions");
        }

        // GET: /Auction/MyAuctions (Phiên Đấu Giá Của Tôi)
        [Authorize]
        [HttpGet]
        public async Task<IActionResult> MyAuctions()
        {
            var userId = GetCurrentUserId();
            var myAuctions = await _context.PhienDauGias
                .Include(p => p.NguoiThangCuoc)
                .Where(p => p.MaNguoiBan == userId)
                .OrderByDescending(p => p.NgayTao)
                .ToListAsync();

            return View(myAuctions);
        }

        // GET: /Auction/PayFee/5 (Trang nộp phí sàn qua VietQR MBBank 0815393932)
        [Authorize]
        [HttpGet]
        public async Task<IActionResult> PayFee(long id)
        {
            var auction = await _context.PhienDauGias
                .Include(p => p.NguoiBan)
                .FirstOrDefaultAsync(p => p.MaPhien == id);

            if (auction == null) return NotFound();

            var userId = GetCurrentUserId();
            if (auction.MaNguoiBan != userId && !User.IsInRole("ADMIN"))
            {
                TempData["ErrorMessage"] = "Bạn không có quyền truy cập trang thanh toán phí của phiên này!";
                return RedirectToAction("Index");
            }

            return View(auction);
        }

        // POST: /Auction/ConfirmPayFee (Người bán xác nhận đã chuyển khoản phí sàn)
        [Authorize]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ConfirmPayFee(long maPhien)
        {
            var auction = await _context.PhienDauGias.FindAsync(maPhien);
            if (auction == null) return NotFound();

            var userId = GetCurrentUserId();
            if (auction.MaNguoiBan != userId && !User.IsInRole("ADMIN"))
            {
                TempData["ErrorMessage"] = "Không hợp lệ!";
                return RedirectToAction("Index");
            }

            auction.TrangThaiThanhToanPhi = "DA_THANH_TOAN";
            auction.TrangThaiKiemDuyet = "DA_DUYET_LEN_SAN"; // Đưa trực tiếp lên trang chủ sảnh đấu giá
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = $"Xác nhận đã chuyển khoản phí sàn thành công! Phiên #{auction.MaPhien} đã chính thức được đưa lên Sảnh Đấu Giá.";
            return RedirectToAction("PayFee", new { id = maPhien });
        }

        // GET: /Auction/Room/5 (Yêu cầu đăng nhập mới được xem chi tiết tài sản & lịch sử trò chuyện)
        [Authorize]
        [HttpGet]
        public async Task<IActionResult> Room(long id)
        {
            var auction = await _context.PhienDauGias
                .Include(p => p.NguoiBan)
                .Include(p => p.NguoiThangCuoc)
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
            var myCredit = userId > 0
                ? await _context.TinNhiemNguoiDungs.FirstOrDefaultAsync(t => t.MaNguoiDung == userId)
                : null;

            // Mặc định người dùng mới có điểm 5
            int myScore = myCredit?.DiemTinNhiem ?? 5;
            bool duDieuKien = (myScore >= auction.DiemTinNhiemYeuCau) || (userId > 0 && userId == auction.MaNguoiBan);

            decimal approvedVoucher = 0m;
            if (userId > 0)
            {
                approvedVoucher = auction.DanhSachBaoLanh
                    .Where(b => b.MaNguoiDuocBaoLanh == userId && b.TrangThai == "DA_DUYET")
                    .Sum(b => b.SoTienBaoLanhThem);
            }

            // Bảng xếp hạng đối tác trả giá từ cao xuống thấp (phục vụ mở thông tin & kích hoạt Runner-up khi hết giờ)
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
                IsSeller = (userId > 0 && userId == auction.MaNguoiBan),
                IsAdminOrMod = User.IsInRole("ADMIN") || User.IsInRole("MODERATOR"),
                IsCurrentWinner = (userId > 0 && userId == auction.MaNguoiThangCuoc),
                CurrentUserId = userId,
                LichSuDauGia = auction.DanhSachLuotDau.OrderByDescending(l => l.GiaDau).Take(15).ToList(),
                BangXepHangDoiTac = leaderboard,
                LichSuChat = auction.DanhSachTinNhan.TakeLast(30).ToList(),
                DanhSachXinBaoLanh = auction.DanhSachBaoLanh.OrderByDescending(b => b.ThoiDiemYeuCau).ToList()
            };

            return View(vm);
        }

        // POST: /Auction/ActivateRunnerUp (Hủy quyền người thắng bỏ thầu, hạ tín nhiệm 1 sao & chuyển quyền sang đối tác Hạng 2)
        [Authorize]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ActivateRunnerUp(long maPhien, long defaultedUserId, string? lyDo)
        {
            var auction = await _context.PhienDauGias
                .Include(p => p.DanhSachLuotDau)
                    .ThenInclude(l => l.NguoiDau)
                .FirstOrDefaultAsync(p => p.MaPhien == maPhien);

            if (auction == null) return NotFound();

            var userId = GetCurrentUserId();
            bool isAllowed = (userId > 0 && userId == auction.MaNguoiBan) || User.IsInRole("ADMIN") || User.IsInRole("MODERATOR");
            if (!isAllowed)
            {
                TempData["ErrorMessage"] = "Chỉ Chủ tài sản (Cán bộ đề xuất) hoặc Hội đồng thẩm định mới có quyền chuyển giao đối tác kế cận!";
                return RedirectToAction("Room", new { id = maPhien });
            }

            // 1. Hủy hiệu lực toàn bộ lượt đặt giá của đối tác vi phạm trong phiên này
            var defaultedBids = auction.DanhSachLuotDau.Where(l => l.MaNguoiDau == defaultedUserId).ToList();
            foreach (var b in defaultedBids)
            {
                b.TrangThai = "HUY_BO";
            }

            // 2. Hạ điểm tín nhiệm đối tác bỏ thầu xuống mức cảnh báo (1/7 sao)
            var penaltyReason = lyDo ?? $"Từ chối ký hợp đồng / bỏ thầu phiên #{maPhien}";
            var defaultedCredit = await _context.TinNhiemNguoiDungs.FirstOrDefaultAsync(t => t.MaNguoiDung == defaultedUserId);
            if (defaultedCredit == null)
            {
                defaultedCredit = new TinNhiemNguoiDung
                {
                    MaNguoiDung = defaultedUserId,
                    DiemTinNhiem = 1,
                    SoLanBungKeo = 1,
                    LyDoKhoa = penaltyReason,
                    NgayCapNhat = DateTime.UtcNow
                };
                _context.TinNhiemNguoiDungs.Add(defaultedCredit);
            }
            else
            {
                defaultedCredit.SoLanBungKeo += 1;
                defaultedCredit.DiemTinNhiem = 1;
                defaultedCredit.LyDoKhoa = penaltyReason;
                if (defaultedCredit.SoLanBungKeo >= 2)
                {
                    defaultedCredit.IsBlacklisted = true;
                }
                defaultedCredit.NgayCapNhat = DateTime.UtcNow;
            }

            // 3. Tìm đối tác xếp hạng kế cận (Runner-up) có mức giá cao nhất tiếp theo
            var nextRunnerUp = auction.DanhSachLuotDau
                .Where(l => l.TrangThai != "HUY_BO")
                .OrderByDescending(l => l.GiaDau)
                .ThenBy(l => l.ThoiDiemDau)
                .FirstOrDefault();

            if (nextRunnerUp != null)
            {
                nextRunnerUp.TrangThai = "DANG_DAN_DAU";
                auction.MaNguoiThangCuoc = nextRunnerUp.MaNguoiDau;
                auction.GiaHienTai = nextRunnerUp.GiaDau;
                TempData["SuccessMessage"] = $"Đã hủy quyền đối tác vi phạm (hạ xuống 1/7 ⭐) và chuyển quyền mua cho đối tác kế cận: {nextRunnerUp.NguoiDau?.HoVaTen} (SĐT: {nextRunnerUp.NguoiDau?.SoDienThoai}) với mức giá {nextRunnerUp.GiaDau:N0} VNĐ!";
            }
            else
            {
                auction.MaNguoiThangCuoc = null;
                TempData["ErrorMessage"] = "Đã hạ điểm tín nhiệm đối tác vi phạm xuống 1/7 ⭐. Hiện không còn đối tác dự phòng nào khác trong phiên này.";
            }

            await _context.SaveChangesAsync();
            return RedirectToAction("Room", new { id = maPhien });
        }

        // GET: /Auction/Delivery/5
        [Authorize]
        [HttpGet]
        public async Task<IActionResult> Delivery(long id)
        {
            var auction = await _context.PhienDauGias
                .Include(p => p.NguoiBan)
                .Include(p => p.NguoiThangCuoc)
                .Include(p => p.MinhChungGiaoNhan)
                .FirstOrDefaultAsync(p => p.MaPhien == id);

            if (auction == null) return NotFound();

            var userId = GetCurrentUserId();
            bool isSeller = (userId == auction.MaNguoiBan);
            bool isBuyer = (userId == auction.MaNguoiThangCuoc);

            var vm = new AuctionDeliveryViewModel
            {
                Phien = auction,
                MinhChung = auction.MinhChungGiaoNhan,
                IsSeller = isSeller,
                IsBuyer = isBuyer,
                IsAdmin = User.IsInRole("ADMIN") || User.IsInRole("MODERATOR"),
                DonViVanChuyen = auction.MinhChungGiaoNhan?.DonViVanChuyen ?? "GIAO_TRUC_TIEP",
                MaVanDon = auction.MinhChungGiaoNhan?.MaVanDon ?? "",
                AnhPhieuGuiHang = auction.MinhChungGiaoNhan?.AnhPhieuGuiHang ?? "",
                AnhNhanHang = auction.MinhChungGiaoNhan?.AnhNhanHang ?? "",
                GhiChu = auction.MinhChungGiaoNhan?.GhiChu
            };

            return View(vm);
        }

        // POST: /Auction/SubmitDeliveryProof (Cán bộ / Chủ tài sản tải lên ảnh biên bản bàn giao có chữ ký 2 bên)
        [Authorize]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SubmitDeliveryProof(long maPhien, string donViVanChuyen, string maVanDon, string? anhPhieuGuiHang, IFormFile? fileBienBan, string? ghiChu)
        {
            var auction = await _context.PhienDauGias
                .Include(p => p.MinhChungGiaoNhan)
                .FirstOrDefaultAsync(p => p.MaPhien == maPhien);

            var userId = GetCurrentUserId();
            if (auction == null || (auction.MaNguoiBan != userId && !User.IsInRole("ADMIN") && !User.IsInRole("MODERATOR")))
            {
                TempData["ErrorMessage"] = "Chỉ Cán bộ đề xuất / Chủ tài sản hoặc Hội đồng mới có quyền tải biên bản bàn giao.";
                return RedirectToAction("Delivery", new { id = maPhien });
            }

            string? savedBienBanUrl = await SaveUploadedFileAsync(fileBienBan, "documents");
            string finalDocPath = !string.IsNullOrEmpty(savedBienBanUrl) ? savedBienBanUrl : (anhPhieuGuiHang ?? "");

            if (string.IsNullOrWhiteSpace(finalDocPath))
            {
                TempData["ErrorMessage"] = "Vui lòng chọn tệp ảnh chụp biên bản bàn giao có chữ ký hoặc nhập đường dẫn minh chứng.";
                return RedirectToAction("Delivery", new { id = maPhien });
            }

            if (auction.MinhChungGiaoNhan == null)
            {
                auction.MinhChungGiaoNhan = new MinhChungGiaoNhan
                {
                    MaPhien = maPhien,
                    DonViVanChuyen = donViVanChuyen,
                    MaVanDon = maVanDon,
                    AnhPhieuGuiHang = finalDocPath,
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
                auction.MinhChungGiaoNhan.DonViVanChuyen = donViVanChuyen;
                auction.MinhChungGiaoNhan.MaVanDon = maVanDon;
                auction.MinhChungGiaoNhan.AnhPhieuGuiHang = finalDocPath;
                auction.MinhChungGiaoNhan.GhiChu = ghiChu;
                auction.MinhChungGiaoNhan.NguoiBanXacNhan = true;
                auction.MinhChungGiaoNhan.TrangThai = "CHO_XAC_NHAN";
                auction.MinhChungGiaoNhan.TrangThaiAdminDuyet = "CHO_ADMIN_DUYET";
            }

            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = "Đã lưu biên bản bàn giao có chữ ký lên hệ thống! Đối tác nhận tài sản có thể đối chứng và xác nhận nghiệm thu.";
            return RedirectToAction("Delivery", new { id = maPhien });
        }

        // POST: /Auction/ConfirmReceived (Đối tác trúng thầu tải ảnh hiện trạng thực tế & xác nhận nghiệm thu)
        [Authorize]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ConfirmReceived(long maPhien, string? anhNhanHang, IFormFile? fileAnhNhanHang)
        {
            var auction = await _context.PhienDauGias
                .Include(p => p.MinhChungGiaoNhan)
                .FirstOrDefaultAsync(p => p.MaPhien == maPhien);

            var userId = GetCurrentUserId();
            if (auction == null || auction.MaNguoiThangCuoc != userId)
            {
                TempData["ErrorMessage"] = "Chỉ đối tác trúng thầu mới có quyền xác nhận nghiệm thu bàn giao tài sản.";
                return RedirectToAction("Delivery", new { id = maPhien });
            }

            string? savedReceiveUrl = await SaveUploadedFileAsync(fileAnhNhanHang, "documents");
            string? finalReceivePath = !string.IsNullOrEmpty(savedReceiveUrl) ? savedReceiveUrl : anhNhanHang;

            if (auction.MinhChungGiaoNhan != null)
            {
                auction.MinhChungGiaoNhan.NguoiMuaXacNhan = true;
                auction.MinhChungGiaoNhan.AnhNhanHang = finalReceivePath;
                auction.MinhChungGiaoNhan.TrangThai = "HOAN_TAT_HOP_LE";
                auction.MinhChungGiaoNhan.TrangThaiAdminDuyet = "CHO_ADMIN_DUYET";
                auction.MinhChungGiaoNhan.NgayHoanTat = DateTime.UtcNow;
            }

            auction.TrangThai = "HOAN_TAT";
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = "Xác nhận nghiệm thu bàn giao tài sản thành công! Hồ sơ đã gửi Hội đồng thẩm định phê duyệt nâng điểm tín nhiệm (tối đa 7/7 ⭐).";
            return RedirectToAction("Delivery", new { id = maPhien });
        }

        // POST: /Auction/ReportDeadbeat (Báo cáo đối tác bỏ thầu / từ chối ký hợp đồng)
        [Authorize]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ReportDeadbeat(long maPhien, string lyDo)
        {
            var auction = await _context.PhienDauGias
                .Include(p => p.MinhChungGiaoNhan)
                .FirstOrDefaultAsync(p => p.MaPhien == maPhien);

            var userId = GetCurrentUserId();
            if (auction == null || (auction.MaNguoiBan != userId && !User.IsInRole("ADMIN") && !User.IsInRole("MODERATOR")))
            {
                TempData["ErrorMessage"] = "Chỉ Chủ tài sản hoặc Hội đồng mới có quyền ghi nhận vi phạm hợp đồng.";
                return RedirectToAction("Delivery", new { id = maPhien });
            }

            auction.TrangThai = "THAT_BAI_BUNG_KEO";
            if (auction.MinhChungGiaoNhan != null)
            {
                auction.MinhChungGiaoNhan.TrangThai = "KHIEU_NAI_BUNG_KEO";
                auction.MinhChungGiaoNhan.TrangThaiAdminDuyet = "CHO_ADMIN_DUYET";
                auction.MinhChungGiaoNhan.GhiChu = lyDo;
            }

            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = "Đã gửi báo cáo đối tác bỏ thầu lên Hội đồng thẩm định để hạ điểm tín nhiệm. Bạn có thể quay lại Phòng đấu giá để chuyển quyền sang Đối tác Hạng 2 (Runner-up).";
            return RedirectToAction("Delivery", new { id = maPhien });
        }

        // GET: /Auction/AdminApprovals (Bảng điều khiển Admin kiểm duyệt & phân quyền)
        [HttpGet]
        public async Task<IActionResult> AdminApprovals()
        {
            // BẢO VỆ PHÂN QUYỀN: Bắt buộc phải là ADMIN hoặc MODERATOR
            if (!User.Identity?.IsAuthenticated == true || (!User.IsInRole("ADMIN") && !User.IsInRole("MODERATOR")))
            {
                TempData["ErrorMessage"] = "Khu vực này yêu cầu quyền Quản Trị Viên (Admin) hoặc Kiểm Duyệt Viên. Vui lòng đăng nhập tài khoản Admin để truy cập!";
                return RedirectToAction("Login", "Account");
            }

            var pendingAuctions = await _context.PhienDauGias
                .Include(p => p.NguoiBan)
                .Where(p => p.TrangThaiKiemDuyet == "CHO_ADMIN_DUYET" || p.TrangThaiKiemDuyet == "CHO_THANH_TOAN_PHI")
                .OrderByDescending(p => p.NgayTao)
                .ToListAsync();

            var pendingDeliveries = await _context.MinhChungGiaoNhans
                .Include(m => m.PhienDauGia)
                    .ThenInclude(p => p.NguoiBan)
                .Include(m => m.PhienDauGia)
                    .ThenInclude(p => p.NguoiThangCuoc)
                .Where(m => m.TrangThaiAdminDuyet == "CHO_ADMIN_DUYET")
                .OrderByDescending(m => m.NgayTao)
                .ToListAsync();

            // Lấy danh sách thành viên để phân quyền
            var users = await _context.NguoiDungs
                .Include(u => u.TinNhiem)
                .OrderByDescending(u => u.MaNguoiDung)
                .ToListAsync();

            var vm = new AdminApprovalsViewModel
            {
                DanhSachPhienChoDuyet = pendingAuctions,
                DanhSachGiaoNhanChoDuyet = pendingDeliveries,
                DanhSachThanhVien = users
            };

            return View(vm);
        }

        // POST: /Auction/UpdateUserRole (Phân quyền người dùng)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateUserRole(long maNguoiDung, string vaiTroMoi)
        {
            if (!User.IsInRole("ADMIN"))
            {
                TempData["ErrorMessage"] = "Chỉ Admin tối cao mới có quyền phân quyền vai trò!";
                return RedirectToAction("AdminApprovals");
            }

            var user = await _context.NguoiDungs.FindAsync(maNguoiDung);
            if (user == null) return NotFound();

            user.VaiTro = vaiTroMoi.ToUpper();
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = $"Đã cập nhật vai trò của thành viên {user.HoVaTen} ({user.Email}) thành [{user.VaiTro}] thành công!";
            return RedirectToAction("AdminApprovals");
        }

        // POST: /Auction/AdjustUserScore (Chỉnh sửa Điểm Tín Nhiệm thành viên)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AdjustUserScore(long maNguoiDung, int diemMoi, string? lyDo)
        {
            if (!User.IsInRole("ADMIN") && !User.IsInRole("MODERATOR"))
            {
                TempData["ErrorMessage"] = "Bạn không có quyền chỉnh sửa điểm tín nhiệm!";
                return RedirectToAction("AdminApprovals");
            }

            var credit = await _context.TinNhiemNguoiDungs.FirstOrDefaultAsync(t => t.MaNguoiDung == maNguoiDung);
            if (credit == null)
            {
                credit = new TinNhiemNguoiDung
                {
                    MaNguoiDung = maNguoiDung,
                    DiemTinNhiem = Math.Clamp(diemMoi, 1, 7),
                    NgayCapNhat = DateTime.UtcNow
                };
                _context.TinNhiemNguoiDungs.Add(credit);
            }
            else
            {
                credit.DiemTinNhiem = Math.Clamp(diemMoi, 1, 7);
                credit.NgayCapNhat = DateTime.UtcNow;
            }

            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = $"Đã điều chỉnh Điểm Tín Nhiệm của thành viên thành {credit.DiemTinNhiem}/7 ⭐!";
            return RedirectToAction("AdminApprovals");
        }

        // POST: /Auction/ToggleUserBlock (Khóa / Mở khóa thành viên)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleUserBlock(long maNguoiDung, string? lyDo)
        {
            if (!User.IsInRole("ADMIN") && !User.IsInRole("MODERATOR"))
            {
                TempData["ErrorMessage"] = "Bạn không có quyền khóa thành viên!";
                return RedirectToAction("AdminApprovals");
            }

            var user = await _context.NguoiDungs.FindAsync(maNguoiDung);
            if (user == null) return NotFound();

            user.IsBlocked = !user.IsBlocked;
            user.LyDoKhoa = user.IsBlocked ? (lyDo ?? "Bị khóa bởi Admin do nghi vấn gian lận") : null;
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = user.IsBlocked 
                ? $"Đã khóa tài khoản {user.HoVaTen}!" 
                : $"Đã mở khóa tài khoản {user.HoVaTen} thành công!";
            return RedirectToAction("AdminApprovals");
        }

        // POST: /Auction/UpdateRoleByEmail (Phân quyền người dùng dựa vào Email)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateRoleByEmail(string email, string vaiTroMoi)
        {
            if (!User.IsInRole("ADMIN"))
            {
                TempData["ErrorMessage"] = "Chỉ Admin tối cao mới có quyền phân quyền vai trò!";
                return RedirectToAction("AdminApprovals");
            }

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

            user.VaiTro = vaiTroMoi.ToUpper();
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = $"Đã phân quyền thành công! Thành viên [{user.HoVaTen}] ({user.Email}) hiện có vai trò [{user.VaiTro}].";
            return RedirectToAction("AdminApprovals");
        }

        // POST: /Auction/AdminApproveAuction (Admin duyệt phiên đấu giá lên sàn)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AdminApproveAuction(long maPhien, string approveType, string? ghiChu)
        {
            if (!User.IsInRole("ADMIN") && !User.IsInRole("MODERATOR"))
            {
                TempData["ErrorMessage"] = "Bạn không có quyền kiểm duyệt!";
                return RedirectToAction("AdminApprovals");
            }

            var auction = await _context.PhienDauGias.FindAsync(maPhien);
            if (auction == null) return NotFound();

            if (approveType == "PHE_DUYET" || approveType == "DUYET_MIEN_PHI" || approveType == "DUYET_THU_PHI")
            {
                auction.TrangThaiKiemDuyet = "DA_DUYET_LEN_SAN";
                auction.TrangThaiThanhToanPhi = "MIEN_PHI";
                auction.PhiSan = 0m;
                auction.GhiChuKiemDuyet = ghiChu ?? "Hồ sơ kỹ thuật và chứng từ xuất xứ tài sản đã được Hội đồng thẩm định phê duyệt đủ điều kiện đưa lên phiên đấu giá.";
                TempData["SuccessMessage"] = $"Đã phê duyệt hồ sơ tài sản #{auction.MaPhien}! Tài sản đã chính thức được mở đấu giá công khai.";
            }
            else // TU_CHOI
            {
                auction.TrangThaiKiemDuyet = "TU_CHOI";
                auction.GhiChuKiemDuyet = ghiChu ?? "Hồ sơ pháp lý hoặc chứng từ kiểm định chưa đạt tiêu chuẩn theo quy chế quản lý tài sản.";
                TempData["ErrorMessage"] = $"Đã từ chối hồ sơ tài sản #{auction.MaPhien}. Lý do: {auction.GhiChuKiemDuyet}";
            }

            await _context.SaveChangesAsync();
            return RedirectToAction("AdminApprovals");
        }

        // POST: /Auction/AdminApproveDelivery (Admin duyệt tay minh chứng bưu cục để TĂNG ĐIỂM TÍN NHIỆM)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AdminApproveDelivery(long maMinhChung, bool isSuccess, string? ghiChu)
        {
            var mc = await _context.MinhChungGiaoNhans
                .Include(m => m.PhienDauGia)
                .FirstOrDefaultAsync(m => m.MaMinhChung == maMinhChung);

            if (mc == null) return NotFound();

            mc.AdminGhiChu = ghiChu;
            mc.NgayAdminDuyet = DateTime.UtcNow;

            if (isSuccess)
            {
                mc.TrangThaiAdminDuyet = "DA_DUYET_TANG_DIEM";

                // TĂNG ĐIỂM TÍN NHIỆM CHO NGƯỜI MUA (TỐI ĐA 7 ĐIỂM)
                if (mc.PhienDauGia?.MaNguoiThangCuoc != null)
                {
                    var buyerCredit = await _context.TinNhiemNguoiDungs.FirstOrDefaultAsync(t => t.MaNguoiDung == mc.PhienDauGia.MaNguoiThangCuoc.Value);
                    if (buyerCredit != null)
                    {
                        buyerCredit.DiemTinNhiem = Math.Min(7, buyerCredit.DiemTinNhiem + 1); // TĂNG LÊN TỐI ĐA 7
                        buyerCredit.SoDonThanhCong += 1;
                        buyerCredit.DiemUyTin = Math.Min(100, buyerCredit.DiemUyTin + 10);
                        buyerCredit.HanMucTamKhoa = Math.Max(0, buyerCredit.HanMucTamKhoa - mc.PhienDauGia.GiaHienTai);
                        buyerCredit.NgayCapNhat = DateTime.UtcNow;
                    }
                }

                // CỘNG ĐIỂM CHO NGƯỜI BÁN
                if (mc.PhienDauGia?.MaNguoiBan != null)
                {
                    var sellerCredit = await _context.TinNhiemNguoiDungs.FirstOrDefaultAsync(t => t.MaNguoiDung == mc.PhienDauGia.MaNguoiBan);
                    if (sellerCredit != null)
                    {
                        sellerCredit.DiemTinNhiem = Math.Min(7, sellerCredit.DiemTinNhiem + 1);
                        sellerCredit.SoDonThanhCong += 1;
                        sellerCredit.NgayCapNhat = DateTime.UtcNow;
                    }
                }

                TempData["SuccessMessage"] = $"Duyệt giao dịch thành công! Điểm tín nhiệm của các bên đã được nâng lên (Tối đa 7/7 ⭐).";
            }
            else
            {
                // PHẠT BÙNG KÈO COD
                mc.TrangThaiAdminDuyet = "BAC_BO_BUNG_KEO";
                if (mc.PhienDauGia?.MaNguoiThangCuoc != null)
                {
                    var ghostCredit = await _context.TinNhiemNguoiDungs.FirstOrDefaultAsync(t => t.MaNguoiDung == mc.PhienDauGia.MaNguoiThangCuoc.Value);
                    if (ghostCredit != null)
                    {
                        ghostCredit.SoLanBungKeo += 1;
                        ghostCredit.DiemTinNhiem = Math.Max(1, ghostCredit.DiemTinNhiem - 3); // TRỪ 3 ĐIỂM TÍN NHIỆM
                        ghostCredit.DiemUyTin = Math.Max(0, ghostCredit.DiemUyTin - 30);
                        ghostCredit.HanMucTamKhoa = 0;

                        if (ghostCredit.DiemTinNhiem <= 2 || ghostCredit.SoLanBungKeo >= 2)
                        {
                            ghostCredit.IsBlacklisted = true;
                            ghostCredit.LyDoKhoa = $"Từ chối ký hợp đồng / bỏ thầu phiên #{mc.MaPhien}: {ghiChu}";
                        }
                        ghostCredit.NgayCapNhat = DateTime.UtcNow;
                    }
                }

                TempData["ErrorMessage"] = "Đã xác nhận vi phạm bỏ thầu và áp dụng chế tài hạ điểm tín nhiệm!";
            }

            await _context.SaveChangesAsync();
            return RedirectToAction("AdminApprovals");
        }

        // GET: /Auction/AiPriceAdvice (API trợ lý AI gợi ý bước giá)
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
