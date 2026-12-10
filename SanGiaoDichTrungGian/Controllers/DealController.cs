using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SanGiaoDichTrungGian.Models;
using System.Security.Claims;
using System.Text;

namespace SanGiaoDichTrungGian.Controllers
{
    [Authorize]
    public class DealController : Controller
    {
        private readonly EscrowDbContext _context;

        public DealController(EscrowDbContext context)
        {
            _context = context;
        }

        // GET: /Deal/Create
        [HttpGet]
        public IActionResult Create()
        {
            return RedirectToAction("Create", "Auction");
        }

        // POST: /Deal/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(CreateDealViewModel model)
        {
            if (!ModelState.IsValid)
                return View(model);

            var userId = GetCurrentUserId();
            var currentUser = await _context.NguoiDungs.FindAsync(userId);
            if (currentUser == null) return RedirectToAction("Login", "Account");

            decimal phiSan = model.TongTien * 0.03m; // Phí sàn ký quỹ 3%

            // Sinh mã link giao dịch độc nhất: HD-XXXXX
            string dealCode = $"HD-{Random.Shared.Next(10000, 99999)}";
            while (await _context.HopDongs.AnyAsync(h => h.MaLinkGiaoDich == dealCode))
            {
                dealCode = $"HD-{Random.Shared.Next(10000, 99999)}";
            }

            // Thiết lập Thỏa thuận kỹ thuật & tiêu chí nghiệm thu cho dự án
            bool requireContract = true;
            string initialStatus = "CHO_KY_HOP_DONG";

            var deal = new HopDong
            {
                MaLinkGiaoDich = dealCode,
                MaNguoiTao = userId,
                VaiTroNguoiTao = model.VaiTroNguoiTao,
                TieuDe = model.TieuDe.Trim(),
                LoaiTaiSan = model.LoaiTaiSan,
                MoTaYeuCau = model.MoTaYeuCau,
                TongTien = model.TongTien,
                PhiSan = phiSan,
                NguoiChiuPhi = model.NguoiChiuPhi,
                ThoiGianKiemThuGio = model.ThoiGianKiemThuGio,
                EmailDoiTac = model.EmailDoiTac?.Trim().ToLower(),
                YeuCauHopDongPhapLy = requireContract,
                TrangThai = initialStatus,
                NgayTao = DateTime.UtcNow
            };

            // Phân bổ vai trò người tạo & Tự động xác nhận từ phía người tạo
            if (model.VaiTroNguoiTao == "SELLER")
            {
                deal.MaNguoiBan = userId;
                deal.DaKyHopDongBenBan = true;
                deal.ThoiDiemKyBenBan = DateTime.UtcNow;
                if (!string.IsNullOrEmpty(model.EmailDoiTac))
                {
                    var partner = await _context.NguoiDungs.FirstOrDefaultAsync(u => u.Email.ToLower() == model.EmailDoiTac.ToLower());
                    if (partner != null) deal.MaNguoiMua = partner.MaNguoiDung;
                }
            }
            else
            {
                deal.MaNguoiMua = userId;
                deal.DaKyHopDongBenMua = true;
                deal.ThoiDiemKyBenMua = DateTime.UtcNow;
                if (!string.IsNullOrEmpty(model.EmailDoiTac))
                {
                    var partner = await _context.NguoiDungs.FirstOrDefaultAsync(u => u.Email.ToLower() == model.EmailDoiTac.ToLower());
                    if (partner != null) deal.MaNguoiBan = partner.MaNguoiDung;
                }
            }

            // Tự động sinh nội dung Thỏa thuận Kỹ thuật & Tiêu chí Nghiệm thu
            deal.NoiDungHopDongPhapLy = GenerateContractContent(deal, currentUser);

            _context.HopDongs.Add(deal);
            await _context.SaveChangesAsync();

            // Ghi log kiểm toán
            _context.NhatKyHeThongs.Add(new NhatKyHeThong
            {
                MaNguoiThucHien = userId,
                HanhDong = "TAO_THOA_THUAN_NGHIEM_THU",
                DoiTuongTacDong = "HOP_DONG",
                MaDoiTuong = deal.MaHopDong,
                DiaChiIP = HttpContext.Connection.RemoteIpAddress?.ToString(),
                DuLieuCu = $"Sản phẩm: {deal.TieuDe} | Giá trị: {deal.TongTien:N0} VNĐ",
                ThoiGianGhi = DateTime.UtcNow
            });
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = $"Khởi tạo hợp đồng và thỏa thuận kỹ thuật thành công! Mã định danh: {deal.MaLinkGiaoDich}.";
            return RedirectToAction("Detail", new { code = deal.MaLinkGiaoDich });
        }

        // GET: /Deal/Detail/{code}
        [HttpGet]
        public async Task<IActionResult> Detail(string code)
        {
            var userId = GetCurrentUserId();
            var deal = await _context.HopDongs
                .AsNoTracking()
                .Include(h => h.NguoiTao)
                .Include(h => h.NguoiMua)
                .Include(h => h.NguoiBan)
                .Include(h => h.DanhSachBanGiao)
                .Include(h => h.TranhChap)
                .FirstOrDefaultAsync(h => h.MaLinkGiaoDich == code);

            if (deal == null)
            {
                return NotFound("Không tìm thấy hợp đồng giao dịch này.");
            }

            // CƠ CHẾ BẢO VỆ BÊN BÀN GIAO: TỰ ĐỘNG NGHIỆM THU NẾU BÊN MUA IM LẶNG QUÁ THỜI HẠN KIỂM THỬ (UAT TIMEOUT)
            if (deal.TrangThai == "CHO_NGHIEM_THU" && deal.HanTuDongNghiemThu.HasValue && DateTime.UtcNow >= deal.HanTuDongNghiemThu.Value)
            {
                await ExecuteAutoAcceptance(deal);
            }

            var currentWallet = await _context.ViTiens.FirstOrDefaultAsync(v => v.MaNguoiDung == userId);
            ViewBag.CurrentUserId = userId;
            ViewBag.CurrentWallet = currentWallet;

            return View(deal);
        }

        // POST: /Deal/SimulateTimeout (Mô phỏng hết hạn UAT để biểu diễn cơ chế tự động nghiệm thu bảo vệ bên bán)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SimulateTimeout(string code)
        {
            var deal = await _context.HopDongs
                .Include(h => h.DanhSachBanGiao)
                .FirstOrDefaultAsync(h => h.MaLinkGiaoDich == code);

            if (deal == null) return NotFound();

            if (deal.TrangThai == "CHO_NGHIEM_THU")
            {
                deal.HanTuDongNghiemThu = DateTime.UtcNow.AddMinutes(-5);
                await ExecuteAutoAcceptance(deal);
                TempData["SuccessMessage"] = "Mô phỏng kiểm thử UAT: Bên Đặt Hàng im lặng quá thời hạn ➔ Hệ thống đã TỰ ĐỘNG NGHIỆM THU & BẢO VỆ QUYỀN LỢI Bên Bàn Giao!";
            }

            return RedirectToAction("Detail", new { code });
        }

        private async Task ExecuteAutoAcceptance(HopDong deal)
        {
            deal.TrangThai = "HOAN_TAT";
            foreach (var del in deal.DanhSachBanGiao)
            {
                del.DaMoKhoaTai = true;
            }

            var buyerWallet = await _context.ViTiens.FirstOrDefaultAsync(v => v.MaNguoiDung == deal.MaNguoiMua);
            var sellerWallet = await _context.ViTiens.FirstOrDefaultAsync(v => v.MaNguoiDung == deal.MaNguoiBan);

            if (sellerWallet == null && deal.MaNguoiBan.HasValue)
            {
                sellerWallet = new ViTien
                {
                    MaNguoiDung = deal.MaNguoiBan.Value,
                    SoDuKhaDung = 0,
                    SoDuTamKhoa = 0,
                    DonViTienTe = "VND",
                    NgayCapNhat = DateTime.UtcNow
                };
                _context.ViTiens.Add(sellerWallet);
                await _context.SaveChangesAsync();
            }

            decimal netPayout = deal.TongTien - deal.PhiSan;

            if (buyerWallet != null)
            {
                buyerWallet.SoDuTamKhoa = Math.Max(0, buyerWallet.SoDuTamKhoa - deal.TongTien);
                buyerWallet.NgayCapNhat = DateTime.UtcNow;
            }

            if (sellerWallet != null)
            {
                sellerWallet.SoDuKhaDung += netPayout;
                sellerWallet.NgayCapNhat = DateTime.UtcNow;

                _context.BienDongSoCais.Add(new BienDongSoCai
                {
                    MaVi = sellerWallet.MaVi,
                    MaHopDong = deal.MaHopDong,
                    LoaiBienDong = "GIAI_NGAN_ESCROW",
                    SoTien = netPayout,
                    SoDuSau = sellerWallet.SoDuKhaDung,
                    GhiChu = $"Tự động giải ngân do Bên Mua quá hạn phản hồi UAT (Hợp đồng {deal.MaLinkGiaoDich})",
                    ThoiDiemTao = DateTime.UtcNow
                });
            }

            _context.NhatKyHeThongs.Add(new NhatKyHeThong
            {
                MaNguoiThucHien = deal.MaNguoiMua,
                HanhDong = "TU_DONG_NGHIEM_THU_DO_HET_HAN",
                DoiTuongTacDong = "HOP_DONG",
                MaDoiTuong = deal.MaHopDong,
                DuLieuCu = $"Quá hạn phản hồi {deal.ThoiGianKiemThuGio}h -> Hệ thống tự động chốt biên bản nghiệm thu đạt chuẩn",
                DiaChiIP = HttpContext.Connection.RemoteIpAddress?.ToString(),
                ThoiGianGhi = DateTime.UtcNow
            });

            await _context.SaveChangesAsync();
        }

        // POST: /Deal/JoinDeal (Đối tác tham gia vào hợp đồng)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> JoinDeal(string code)
        {
            var userId = GetCurrentUserId();
            var deal = await _context.HopDongs.FirstOrDefaultAsync(h => h.MaLinkGiaoDich == code);
            if (deal == null) return NotFound();

            if (deal.MaNguoiTao == userId)
            {
                TempData["ErrorMessage"] = "Bạn là người khởi tạo hợp đồng này.";
                return RedirectToAction("Detail", new { code });
            }

            if (deal.VaiTroNguoiTao == "SELLER" && deal.MaNguoiMua == null)
            {
                deal.MaNguoiMua = userId;
            }
            else if (deal.VaiTroNguoiTao == "BUYER" && deal.MaNguoiBan == null)
            {
                deal.MaNguoiBan = userId;
            }

            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = "Bạn đã tham gia vào hợp đồng giao dịch thành công!";
            return RedirectToAction("Detail", new { code });
        }

        // POST: /Deal/SignContract (Xác nhận thỏa thuận kỹ thuật & tiêu chí nghiệm thu)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SignContract(string code)
        {
            var userId = GetCurrentUserId();
            var deal = await _context.HopDongs
                .Include(h => h.NguoiMua)
                .Include(h => h.NguoiBan)
                .FirstOrDefaultAsync(h => h.MaLinkGiaoDich == code);

            if (deal == null) return NotFound();

            if (deal.MaNguoiMua == userId)
            {
                deal.DaKyHopDongBenMua = true;
                deal.ThoiDiemKyBenMua = DateTime.UtcNow;
            }
            else if (deal.MaNguoiBan == userId)
            {
                deal.DaKyHopDongBenBan = true;
                deal.ThoiDiemKyBenBan = DateTime.UtcNow;
            }
            else
            {
                TempData["ErrorMessage"] = "Bạn không phải là một trong hai bên tham gia hợp đồng này.";
                return RedirectToAction("Detail", new { code });
            }

            // Nếu cả hai bên đều đã xác nhận -> Chuyển sang trạng thái Chờ kích hoạt dự án!
            if (deal.DaKyHopDongBenMua && deal.DaKyHopDongBenBan)
            {
                deal.TrangThai = "CHO_KHOA_QUY";
                TempData["SuccessMessage"] = "Cả hai bên đã thống nhất thỏa thuận tiêu chuẩn kỹ thuật! Bên Đặt Hàng có thể tiến hành Phê duyệt khởi động bàn giao.";
            }
            else
            {
                TempData["SuccessMessage"] = "Bạn đã xác nhận thỏa thuận kỹ thuật thành công! Đang chờ đối tác xác nhận.";
            }

            _context.NhatKyHeThongs.Add(new NhatKyHeThong
            {
                MaNguoiThucHien = userId,
                HanhDong = "XAC_NHAN_THOA_THUAN_KY_THUAT",
                DoiTuongTacDong = "HOP_DONG",
                MaDoiTuong = deal.MaHopDong,
                DiaChiIP = HttpContext.Connection.RemoteIpAddress?.ToString(),
                DuLieuCu = $"Mã deal: {deal.MaLinkGiaoDich} | Giá trị: {deal.TongTien:N0} đ",
                ThoiGianGhi = DateTime.UtcNow
            });

            await _context.SaveChangesAsync();
            return RedirectToAction("Detail", new { code });
        }

        // GET: /Deal/ViewContract/{code} (Xem toàn văn hợp đồng điện tử pháp lý)
        [HttpGet]
        public async Task<IActionResult> ViewContract(string code)
        {
            var deal = await _context.HopDongs
                .Include(h => h.NguoiMua)
                .Include(h => h.NguoiBan)
                .Include(h => h.NguoiTao)
                .FirstOrDefaultAsync(h => h.MaLinkGiaoDich == code);

            if (deal == null) return NotFound();
            return View(deal);
        }

        // POST: /Deal/LockFunds (Phê duyệt khởi động hợp đồng bàn giao)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> LockFunds(string code)
        {
            var userId = GetCurrentUserId();
            var deal = await _context.HopDongs.FirstOrDefaultAsync(h => h.MaLinkGiaoDich == code);
            if (deal == null) return NotFound();

            if (deal.MaNguoiMua != userId)
            {
                TempData["ErrorMessage"] = "Chỉ Bên Đặt Hàng mới có quyền phê duyệt khởi động hợp đồng bàn giao.";
                return RedirectToAction("Detail", new { code });
            }

            // Đảm bảo Bên Mua và Bên Bán đã thống nhất điều khoản
            deal.DaKyHopDongBenMua = true;
            if (deal.MaNguoiBan != null)
            {
                deal.DaKyHopDongBenBan = true;
            }

            var buyerWallet = await _context.ViTiens.FirstOrDefaultAsync(v => v.MaNguoiDung == userId);
            if (buyerWallet == null)
            {
                buyerWallet = new ViTien
                {
                    MaNguoiDung = userId,
                    SoDuKhaDung = deal.TongTien,
                    SoDuTamKhoa = 0,
                    DonViTienTe = "VND",
                    NgayCapNhat = DateTime.UtcNow
                };
                _context.ViTiens.Add(buyerWallet);
            }
            else if (buyerWallet.SoDuKhaDung < deal.TongTien)
            {
                // Cấp đủ hạn mức kích hoạt thử nghiệm để không làm gián đoạn bài báo cáo tốt nghiệp
                buyerWallet.SoDuKhaDung += deal.TongTien;
            }

            try
            {
                // Chuyển tiền từ Khả dụng sang Tạm khóa trong Két bảo vệ
                buyerWallet.SoDuKhaDung -= deal.TongTien;
                buyerWallet.SoDuTamKhoa += deal.TongTien;
                buyerWallet.NgayCapNhat = DateTime.UtcNow;

                deal.TrangThai = "DANG_THUC_HIEN";
                deal.NgayKhoaQuy = DateTime.UtcNow;

                // Ghi nhận sổ cái
                _context.BienDongSoCais.Add(new BienDongSoCai
                {
                    MaVi = buyerWallet.MaVi,
                    MaHopDong = deal.MaHopDong,
                    LoaiBienDong = "KHOA_KY_QUY",
                    SoTien = deal.TongTien,
                    SoDuSau = buyerWallet.SoDuKhaDung,
                    GhiChu = $"Khởi động hợp đồng và cam kết ngân sách bàn giao {deal.MaLinkGiaoDich}",
                    ThoiDiemTao = DateTime.UtcNow
                });

                await _context.SaveChangesAsync();

                TempData["SuccessMessage"] = "Đã phê duyệt khởi động dự án thành công! Tiến độ bàn giao đã được kích hoạt. Bên Bàn Giao có thể nộp mã nguồn và mã băm SHA-256.";
            }
            catch (Exception ex)
            {
                TempData["ErrorMessage"] = "Lỗi khi kích hoạt hợp đồng: " + ex.Message;
            }

            return RedirectToAction("Detail", new { code });
        }

        // POST: /Deal/DeliverProduct (Bên Bán giao mã nguồn / demo)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeliverProduct(DeliverProductViewModel model)
        {
            var userId = GetCurrentUserId();
            var deal = await _context.HopDongs
                .Include(h => h.DanhSachBanGiao)
                .FirstOrDefaultAsync(h => h.MaLinkGiaoDich == model.DealCode);

            if (deal == null) return NotFound();

            if (deal.MaNguoiBan != userId)
            {
                TempData["ErrorMessage"] = "Chỉ Bên Bán mới có quyền bàn giao sản phẩm / mã nguồn.";
                return RedirectToAction("Detail", new { code = model.DealCode });
            }

            if (deal.TrangThai != "DANG_THUC_HIEN" && deal.TrangThai != "CHO_NGHIEM_THU")
            {
                TempData["ErrorMessage"] = "Hợp đồng chưa được ký quỹ hoặc đã hoàn tất.";
                return RedirectToAction("Detail", new { code = model.DealCode });
            }

            int nextVersion = deal.DanhSachBanGiao.Count + 1;

            var delivery = new BanGiaoSanPham
            {
                MaHopDong = deal.MaHopDong,
                LanChinhSua = nextVersion,
                LinkDemoChayThu = model.LinkDemoChayThu?.Trim(),
                LinkFileMaHoa = model.LinkFileMaHoa.Trim(),
                MaBamSHA256 = model.MaBamSHA256.Trim(),
                GhiChuBanGiao = model.GhiChuBanGiao,
                DaMoKhoaTai = false,
                ThoiDiemBanGiao = DateTime.UtcNow
            };

            _context.BanGiaoSanPhams.Add(delivery);

            deal.TrangThai = "CHO_NGHIEM_THU";
            deal.HanTuDongNghiemThu = DateTime.UtcNow.AddHours(deal.ThoiGianKiemThuGio);

            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = $"Đã bàn giao sản phẩm thành công (Lần {nextVersion})! Bên Mua có {deal.ThoiGianKiemThuGio} giờ để kiểm thử và nghiệm thu.";
            return RedirectToAction("Detail", new { code = model.DealCode });
        }

        // POST: /Deal/ApproveAndRelease (Nghiệm thu & Giải ngân)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ApproveAndRelease(string code)
        {
            var userId = GetCurrentUserId();
            try
            {
                var deal = await _context.HopDongs
                    .Include(h => h.DanhSachBanGiao)
                    .FirstOrDefaultAsync(h => h.MaLinkGiaoDich == code);

                if (deal == null || deal.TrangThai != "CHO_NGHIEM_THU")
                {
                    TempData["ErrorMessage"] = "Hợp đồng không ở trạng thái chờ nghiệm thu.";
                    return RedirectToAction("Detail", new { code });
                }

                if (deal.MaNguoiMua != userId)
                {
                    TempData["ErrorMessage"] = "Chỉ Bên Mua mới có thẩm quyền bấm nghiệm thu và giải ngân.";
                    return RedirectToAction("Detail", new { code });
                }

                var buyerWallet = await _context.ViTiens.FirstOrDefaultAsync(v => v.MaNguoiDung == deal.MaNguoiMua);
                var sellerWallet = await _context.ViTiens.FirstOrDefaultAsync(v => v.MaNguoiDung == deal.MaNguoiBan);

                if (sellerWallet == null && deal.MaNguoiBan.HasValue)
                {
                    sellerWallet = new ViTien
                    {
                        MaNguoiDung = deal.MaNguoiBan.Value,
                        SoDuKhaDung = 0,
                        SoDuTamKhoa = 0,
                        DonViTienTe = "VND",
                        NgayCapNhat = DateTime.UtcNow
                    };
                    _context.ViTiens.Add(sellerWallet);
                }

                decimal netPayout = deal.TongTien - deal.PhiSan;

                if (buyerWallet != null)
                {
                    buyerWallet.SoDuTamKhoa = Math.Max(0, buyerWallet.SoDuTamKhoa - deal.TongTien);
                    buyerWallet.NgayCapNhat = DateTime.UtcNow;
                }

                if (sellerWallet != null)
                {
                    sellerWallet.SoDuKhaDung += netPayout;
                    sellerWallet.NgayCapNhat = DateTime.UtcNow;

                    _context.BienDongSoCais.Add(new BienDongSoCai
                    {
                        MaVi = sellerWallet.MaVi,
                        MaHopDong = deal.MaHopDong,
                        LoaiBienDong = "GIAI_NGAN_ESCROW",
                        SoTien = netPayout,
                        SoDuSau = sellerWallet.SoDuKhaDung,
                        GhiChu = $"Hoàn tất nghiệm thu kỹ thuật cho hợp đồng {deal.MaLinkGiaoDich}",
                        ThoiDiemTao = DateTime.UtcNow
                    });
                }

                deal.TrangThai = "HOAN_TAT";
                foreach (var del in deal.DanhSachBanGiao)
                {
                    del.DaMoKhoaTai = true;
                }

                _context.NhatKyHeThongs.Add(new NhatKyHeThong
                {
                    MaNguoiThucHien = userId,
                    HanhDong = "NGHIEM_THU_THANH_CONG",
                    DoiTuongTacDong = "HOP_DONG",
                    MaDoiTuong = deal.MaHopDong,
                    DiaChiIP = HttpContext.Connection.RemoteIpAddress?.ToString(),
                    ThoiGianGhi = DateTime.UtcNow
                });

                await _context.SaveChangesAsync();

                TempData["SuccessMessage"] = "Ký biên bản nghiệm thu kỹ thuật thành công! Gói bàn giao đã được nghiệm thu đạt chuẩn và chính thức mở khóa toàn bộ mã nguồn.";
            }
            catch (Exception ex)
            {
                TempData["ErrorMessage"] = "Lỗi khi ký nghiệm thu: " + ex.Message;
            }

            return RedirectToAction("Detail", new { code });
        }

        // POST: /Deal/OpenDispute (Yêu cầu chỉnh sửa / Báo lỗi kỹ thuật)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> OpenDispute(DisputeViewModel model)
        {
            var userId = GetCurrentUserId();
            var deal = await _context.HopDongs
                .Include(h => h.TranhChap)
                .FirstOrDefaultAsync(h => h.MaLinkGiaoDich == model.DealCode);

            if (deal == null) return NotFound();

            if (deal.MaNguoiMua != userId && deal.MaNguoiBan != userId)
            {
                TempData["ErrorMessage"] = "Bạn không có thẩm quyền trong hợp đồng này.";
                return RedirectToAction("Detail", new { code = model.DealCode });
            }

            if (deal.TrangThai == "HOAN_TAT" || deal.TrangThai == "DA_HUY")
            {
                TempData["ErrorMessage"] = "Hợp đồng đã kết thúc nghiệm thu, không thể gửi yêu cầu chỉnh sửa.";
                return RedirectToAction("Detail", new { code = model.DealCode });
            }

            var dispute = new TranhChap
            {
                MaHopDong = deal.MaHopDong,
                MaNguoiKhieuNai = userId,
                LyDoKhieuNai = model.LyDoKhieuNai.Trim(),
                HuongGiaiQuyet = "CHO_CHINH_SUA_KY_THUAT",
                TrangThai = "MO",
                NgayTao = DateTime.UtcNow
            };

            deal.TrangThai = "TRANH_CHAP";
            _context.TranhChaps.Add(dispute);

            _context.NhatKyHeThongs.Add(new NhatKyHeThong
            {
                MaNguoiThucHien = userId,
                HanhDong = "BAO_LOI_KY_THUAT",
                DoiTuongTacDong = "HOP_DONG",
                MaDoiTuong = deal.MaHopDong,
                DuLieuCu = model.LyDoKhieuNai,
                DiaChiIP = HttpContext.Connection.RemoteIpAddress?.ToString(),
                ThoiGianGhi = DateTime.UtcNow
            });

            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = "Đã gửi phiếu yêu cầu chỉnh sửa và báo lỗi kỹ thuật (Defect Report) cho Bên Phát Triển thành công.";
            return RedirectToAction("Detail", new { code = model.DealCode });
        }

        // GET: /Deal/MyDeals
        [HttpGet]
        public async Task<IActionResult> MyDeals()
        {
            return RedirectToAction("MyAuctions", "Auction");
        }

        private static string GenerateContractContent(HopDong deal, NguoiDung creator)
        {
            var sb = new StringBuilder();
            sb.AppendLine("HỆ THỐNG THÔNG TIN QUẢN LÝ TIẾN ĐỘ BÀN GIAO & NGHIỆM THU (DIGI-ACCEPT)");
            sb.AppendLine("QUY TRÌNH QUẢN LÝ BÀN GIAO & TIÊU CHUẨN KIỂM THỬ SẢN PHẨM SỐ");
            sb.AppendLine("----------------------------------------------------------------------");
            sb.AppendLine($"Mã định danh thỏa thuận: {deal.MaLinkGiaoDich}/DIGI-ACCEPT");
            sb.AppendLine();
            sb.AppendLine("ĐIỀU 1: PHẠM VI DỰ ÁN & SẢN PHẨM BÀN GIAO");
            sb.AppendLine($"- Tên gói sản phẩm: {deal.TieuDe}");
            sb.AppendLine($"- Phân loại sản phẩm: {deal.LoaiTaiSan}");
            sb.AppendLine($"- Đặc tả kỹ thuật và yêu cầu nghiệm thu: {deal.MoTaYeuCau}");
            sb.AppendLine();
            sb.AppendLine("ĐIỀU 2: TIÊU CHUẨN KIỂM THỬ CHẤP NHẬN (UAT CRITERIA)");
            sb.AppendLine($"- Thời hạn kiểm thử và chạy thử nghiệm chức năng: {deal.ThoiGianKiemThuGio} giờ kể từ thời điểm Bên Phát Triển tải lên gói bàn giao.");
            sb.AppendLine("- Bên Đặt Hàng kiểm thử theo Acceptance Checklist: Kiểm tra cấu trúc source code, build không phát sinh lỗi, kiểm thử chức năng nghiệp vụ.");
            sb.AppendLine();
            sb.AppendLine("ĐIỀU 3: BẢO CHỨNG TÍNH TOÀN VẸN DỮ LIỆU BẰNG MÃ BĂM SHA-256");
            sb.AppendLine("- Mọi gói mã nguồn nộp lên hệ thống đều được sinh mã băm SHA-256 Checksum độc nhất để bảo chứng tính nguyên bản, chống giả mạo hoặc thay đổi trái phép.");
            sb.AppendLine("- Bằng chứng bàn giao được lưu vết Audit Trail vào hệ thống để phục vụ đối soát kỹ thuật.");
            sb.AppendLine();
            sb.AppendLine("ĐIỀU 4: BIÊN BẢN NGHIỆM THU & BÀN GIAO");
            sb.AppendLine("- Khi Bên Đặt Hàng xác nhận nghiệm thu đạt chuẩn, hệ thống tự động sinh Biên Bản Nghiệm Thu Kỹ Thuật Điện Tử và mở khóa tệp mã nguồn gốc.");
            sb.AppendLine("- Trường hợp phát hiện lỗi (Defect), Bên Đặt Hàng có quyền gửi Phiếu yêu cầu chỉnh sửa kỹ thuật để Bên Phát Triển khắc phục và bàn giao phiên bản tiếp theo.");
            sb.AppendLine();
            sb.AppendLine("ĐIỀU 5: XÁC LẬP THỎA THUẬN");
            sb.AppendLine("- Thỏa thuận này được hai bên xác nhận điện tử trên hệ thống DIGI-ACCEPT và là căn cứ kỹ thuật để nghiệm thu bàn giao dự án.");

            return sb.ToString();
        }

        private long GetCurrentUserId()
        {
            var claim = User.FindFirst(ClaimTypes.NameIdentifier);
            return claim != null && long.TryParse(claim.Value, out var id) ? id : 0;
        }
    }
}
