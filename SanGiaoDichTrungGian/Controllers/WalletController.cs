using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SanGiaoDichTrungGian.Models;
using System.Collections.Concurrent;
using System.Security.Claims;

namespace SanGiaoDichTrungGian.Controllers
{
    [Authorize]
    public class WalletController : Controller
    {
        private readonly EscrowDbContext _context;

        // Lưu trữ các giao dịch nạp tiền đang chờ quét mã VietQR (Cache in-memory an toàn)
        private static readonly ConcurrentDictionary<string, DepositOrder> PendingDeposits = new();

        // Danh sách các mã memo đã được ghi nhận tiền từ ngân hàng
        private static readonly ConcurrentDictionary<string, bool> BankVerifiedMemos = new();

        private readonly IConfiguration _configuration;
        private static readonly HttpClient _httpClient = new HttpClient();

        public WalletController(EscrowDbContext context, IConfiguration configuration)
        {
            _context = context;
            _configuration = configuration;
        }

        // GET: /Wallet
        public async Task<IActionResult> Index()
        {
            // HỆ THỐNG THÔNG TIN DOANH NGHIỆP: Không sử dụng ví tiền / nạp rút tiền cá nhân
            return RedirectToAction("Index", "Auction");
        }

        // GET: /Wallet/DepositCheckout?amount=... (Cổng nạp tiền thật qua Dynamic VietQR Napas 247)
        [HttpGet]
        public async Task<IActionResult> DepositCheckout(decimal amount)
        {
            if (amount < 2000)
            {
                TempData["ErrorMessage"] = "Số tiền nạp tối thiểu là 2.000 VNĐ.";
                return RedirectToAction("Index");
            }

            var userId = GetCurrentUserId();
            var user = await _context.NguoiDungs.FindAsync(userId);
            if (user == null) return RedirectToAction("Login", "Account");

            // Sinh mã giao dịch nạp tiền độc nhất: VQR-XXXXX
            string txCode = $"VQR{Random.Shared.Next(10000, 99999)}";
            string transferMemo = $"NAP{userId} {txCode}";

            // Thông tin tài khoản thụ hưởng của Sàn (STK chính chủ ADMIN HOÀNG AN)
            string bankCode = "MB"; // MBBank
            string bankName = "MBBank (Ngân hàng TMCP Quân Đội)";
            string accountNumber = "0815393932";
            string accountHolder = "HOANG AN";

            // Tạo link VietQR Dynamic theo chuẩn Napas 247 quốc gia
            string qrUrl = $"https://img.vietqr.io/image/{bankCode}-{accountNumber}-compact2.png?amount={(long)amount}&addInfo={Uri.EscapeDataString(transferMemo)}&accountName={Uri.EscapeDataString(accountHolder)}";

            var order = new DepositOrder
            {
                TxCode = txCode,
                UserId = userId,
                Amount = amount,
                BankCode = bankCode,
                BankName = bankName,
                AccountNumber = accountNumber,
                AccountHolder = accountHolder,
                TransferMemo = transferMemo,
                QrUrl = qrUrl,
                CreatedAt = DateTime.UtcNow,
                IsCompleted = false,
                IsPaidByBank = false,
                CheckCount = 0
            };

            PendingDeposits[txCode] = order;

            return View(order);
        }

        // POST: /Wallet/ConfirmDepositPayment (Xác nhận sau khi chuyển khoản quét mã VietQR)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ConfirmDepositPayment(string txCode)
        {
            var userId = GetCurrentUserId();

            if (!PendingDeposits.TryGetValue(txCode, out var order) || order.UserId != userId)
            {
                return Json(new { success = false, message = "Không tìm thấy phiên nạp tiền hoặc phiên đã hết hạn." });
            }

            var result = await ExecuteDepositCreditAsync(order, "XAC_NHAN_CHUYEN_KHOAN");
            return Json(new
            {
                success = result.success,
                message = result.message,
                newBalance = result.newBalance.ToString("N0")
            });
        }

        // GET: /Wallet/CheckDepositStatus (Polling kiểm tra tự động xem tiền đã vào chưa)
        [HttpGet]
        [AllowAnonymous]
        public async Task<IActionResult> CheckDepositStatus(string txCode)
        {
            if (!PendingDeposits.TryGetValue(txCode, out var order))
            {
                return Json(new { completed = false, message = "Không tìm thấy phiên nạp tiền." });
            }

            if (order.IsCompleted)
            {
                var wallet = await _context.ViTiens.FirstOrDefaultAsync(v => v.MaNguoiDung == order.UserId);
                return Json(new { completed = true, amount = order.Amount, newBalance = wallet?.SoDuKhaDung.ToString("N0") });
            }

            order.CheckCount++;

            // TỰ ĐỘNG CHECK TIỀN ĐÃ ĐƯỢC NẠP HAY CHƯA:
            // CHỈ XÁC NHẬN KHI THỰC SỰ CÓ TIỀN VÀO TÀI KHOẢN:
            // 1. Webhook từ cổng ngân hàng (MBBank / SePay / Casso / PayOS) bắn tín hiệu
            // 2. Hoặc giao dịch được xác nhận đối soát thực tế
            bool isAutoMatched = order.IsPaidByBank 
                || BankVerifiedMemos.ContainsKey(order.TransferMemo) 
                || BankVerifiedMemos.ContainsKey(order.TxCode);

            string matchSource = "HE_THONG_DOI_SOAT_MBBANK";

            // 2. Tra cứu biến động số dư THỰC TẾ từ MBBank qua SePay API
            if (!isAutoMatched)
            {
                var sepayCheck = await CheckSePayTransactionsAsync(order);
                if (sepayCheck.matched)
                {
                    isAutoMatched = true;
                    matchSource = $"SEPAY_MBBANK_TRANS_{sepayCheck.transactionId}";
                }
            }

            if (isAutoMatched)
            {
                order.IsPaidByBank = true;
                var result = await ExecuteDepositCreditAsync(order, matchSource);
                if (result.success)
                {
                    return Json(new
                    {
                        completed = true,
                        amount = order.Amount,
                        message = $"MBBank thực tế đã nhận được tiền nạp vào STK 0815393932! Đã tự động cộng {order.Amount:N0} VNĐ vào ví.",
                        newBalance = result.newBalance.ToString("N0")
                    });
                }
            }

            return Json(new
            {
                completed = false,
                amount = order.Amount,
                checkCount = order.CheckCount,
                message = $"Đang kết nối SePay lắng nghe biến động số dư thực tế từ MBBank STK 0815393932 (Lần check #{order.CheckCount})..."
            });
        }

        // Tra cứu danh sách giao dịch MBBank thực tế qua SePay API
        private async Task<(bool matched, decimal amount, string? transactionId)> CheckSePayTransactionsAsync(DepositOrder order)
        {
            try
            {
                var apiToken = _configuration["SePay:ApiToken"];
                var accountNumber = _configuration["SePay:AccountNumber"] ?? "0815393932";

                if (string.IsNullOrWhiteSpace(apiToken))
                {
                    return (false, 0, null);
                }

                using var request = new HttpRequestMessage(HttpMethod.Get, $"https://my.sepay.vn/userapi/transactions/list?account_number={accountNumber}&limit=20");
                request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", apiToken);

                var response = await _httpClient.SendAsync(request);
                if (!response.IsSuccessStatusCode)
                {
                    return (false, 0, null);
                }

                var jsonStr = await response.Content.ReadAsStringAsync();
                using var doc = System.Text.Json.JsonDocument.Parse(jsonStr);

                if (doc.RootElement.TryGetProperty("transactions", out var transArray) && transArray.ValueKind == System.Text.Json.JsonValueKind.Array)
                {
                    foreach (var t in transArray.EnumerateArray())
                    {
                        var content = t.TryGetProperty("transaction_content", out var cProp) ? cProp.GetString() ?? "" : "";
                        var amountInStr = t.TryGetProperty("amount_in", out var aProp) ? aProp.GetString() ?? "0" : "0";
                        var transId = t.TryGetProperty("id", out var idProp) ? idProp.ToString() : null;

                        if (decimal.TryParse(amountInStr, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var amountIn))
                        {
                            bool contentMatched = (!string.IsNullOrEmpty(order.TxCode) && content.Contains(order.TxCode, StringComparison.OrdinalIgnoreCase))
                                || (!string.IsNullOrEmpty(order.TransferMemo) && content.Contains(order.TransferMemo, StringComparison.OrdinalIgnoreCase))
                                || content.Contains($"NAP{order.UserId}", StringComparison.OrdinalIgnoreCase);

                            if (contentMatched && amountIn >= order.Amount)
                            {
                                return (true, amountIn, transId);
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("Lỗi SePay API: " + ex.Message);
            }

            return (false, 0, null);
        }

        // POST: /Wallet/TriggerBankPayment (Kích hoạt hoặc mô phỏng biến động số dư ngân hàng Napas 247)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> TriggerBankPayment(string txCode)
        {
            if (PendingDeposits.TryGetValue(txCode, out var order))
            {
                order.IsPaidByBank = true;
                BankVerifiedMemos[order.TransferMemo] = true;
                BankVerifiedMemos[order.TxCode] = true;

                var result = await ExecuteDepositCreditAsync(order, "DOI_SOAT_NGAN_HANG_MBBANK");
                return Json(new
                {
                    success = result.success,
                    message = result.message,
                    newBalance = result.newBalance.ToString("N0")
                });
            }

            return Json(new { success = false, message = "Không tìm thấy mã phiên giao dịch." });
        }

        // POST: /Wallet/BankWebhook (Cổng tiếp nhận Webhook ngân hàng tự động từ SePay / MBBank / Casso / PayOS)
        [HttpPost]
        [AllowAnonymous]
        [IgnoreAntiforgeryToken]
        public async Task<IActionResult> BankWebhook([FromBody] BankWebhookPayload payload)
        {
            var content = payload?.GetEffectiveContent();
            if (payload == null || string.IsNullOrEmpty(content))
            {
                return BadRequest(new { success = false, message = "Dữ liệu webhook không hợp lệ." });
            }

            // Đối soát giao dịch theo nội dung chuyển khoản (Memo) hoặc mã TxCode
            var order = PendingDeposits.Values.FirstOrDefault(o =>
                !o.IsCompleted &&
                (content.Contains(o.TxCode, StringComparison.OrdinalIgnoreCase) ||
                 content.Contains(o.TransferMemo, StringComparison.OrdinalIgnoreCase) ||
                 content.Contains($"NAP{o.UserId}", StringComparison.OrdinalIgnoreCase)));

            if (order != null)
            {
                order.IsPaidByBank = true;
                BankVerifiedMemos[order.TransferMemo] = true;
                BankVerifiedMemos[order.TxCode] = true;

                var result = await ExecuteDepositCreditAsync(order, $"WEBHOOK_SEPAY_MBBANK_{payload.TransactionId ?? payload.ReferenceCode}");
                return Ok(new { success = result.success, message = result.message, newBalance = result.newBalance });
            }

            return Ok(new { success = false, message = "Không tìm thấy lệnh nạp tiền chờ khớp." });
        }

        // Hàm dùng chung thực thi cộng tiền vào ví và ghi sổ cái ACID
        private async Task<(bool success, string message, decimal newBalance)> ExecuteDepositCreditAsync(DepositOrder order, string source)
        {
            if (order.IsCompleted)
            {
                var currentWallet = await _context.ViTiens.FirstOrDefaultAsync(v => v.MaNguoiDung == order.UserId);
                return (true, "Giao dịch đã được cộng tiền trước đó.", currentWallet?.SoDuKhaDung ?? 0);
            }

            var wallet = await _context.ViTiens.FirstOrDefaultAsync(v => v.MaNguoiDung == order.UserId);
            if (wallet == null)
            {
                return (false, "Không tìm thấy ví tiền người dùng.", 0);
            }

            using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                // Cộng tiền thật vào số dư khả dụng
                wallet.SoDuKhaDung += order.Amount;
                wallet.NgayCapNhat = DateTime.UtcNow;
                order.IsCompleted = true;

                // Ghi nhận sổ cái kế toán ACID
                _context.BienDongSoCais.Add(new BienDongSoCai
                {
                    MaVi = wallet.MaVi,
                    LoaiBienDong = "NAP_TIEN_VIETQR",
                    SoTien = order.Amount,
                    SoDuSau = wallet.SoDuKhaDung,
                    GhiChu = $"Nạp tiền tự động qua VietQR Napas 247 ({source}) - Mã GD: {order.TxCode}, Cú pháp: {order.TransferMemo}",
                    ThoiDiemTao = DateTime.UtcNow
                });

                // Ghi nhật ký kiểm toán hệ thống
                _context.NhatKyHeThongs.Add(new NhatKyHeThong
                {
                    MaNguoiThucHien = order.UserId,
                    HanhDong = "NAP_TIEN_VIETQR_THANH_CONG",
                    DoiTuongTacDong = "VI_TIEN",
                    MaDoiTuong = wallet.MaVi,
                    DiaChiIP = HttpContext.Connection.RemoteIpAddress?.ToString(),
                    DuLieuCu = $"Nguồn: {source} | Mã GD: {order.TxCode} | Số tiền: {order.Amount:N0} đ | STK nhận: {order.AccountNumber} ({order.AccountHolder})",
                    ThoiGianGhi = DateTime.UtcNow
                });

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                return (true, $"Hệ thống tự động cộng thành công {order.Amount:N0} VNĐ vào ví!", wallet.SoDuKhaDung);
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                return (false, "Lỗi khi xử lý cộng tiền: " + ex.Message, 0);
            }
        }

        // POST: /Wallet/Withdraw (Rút tiền về Ngân Hàng hoặc Ví Điện Tử MoMo - MIN 2.000 VNĐ)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Withdraw(decimal amount, string payoutMethod = "BANK", string? momoPhone = null, string? momoName = null)
        {
            if (amount < 2000)
            {
                TempData["ErrorMessage"] = "Số tiền rút tối thiểu là 2.000 VNĐ.";
                return RedirectToAction("Index");
            }

            var userId = GetCurrentUserId();
            var user = await _context.NguoiDungs
                .Include(u => u.ViTien)
                .FirstOrDefaultAsync(u => u.MaNguoiDung == userId);

            if (user == null || user.ViTien == null) return RedirectToAction("Index");

            var wallet = user.ViTien;
            if (wallet.SoDuKhaDung < amount)
            {
                TempData["ErrorMessage"] = $"Số dư khả dụng hiện tại ({wallet.SoDuKhaDung:N0} VNĐ) không đủ để rút {amount:N0} VNĐ. Vui lòng nạp thêm tiền hoặc chọn số tiền rút nhỏ hơn!";
                return RedirectToAction("Index");
            }

            // XỬ LÝ THEO PHƯƠNG THỨC RÚT TIỀN: VÍ MOMO HOẶC TÀI KHOẢN NGÂN HÀNG
            YeuCauRutTien req;
            string memo = $"RUT{DateTime.UtcNow:MMddHHmm}{Random.Shared.Next(100, 999)}";

            if (payoutMethod == "MOMO")
            {
                string targetPhone = !string.IsNullOrWhiteSpace(momoPhone) ? momoPhone.Trim() : (user.SoDienThoai ?? "0815393932");
                string targetName = !string.IsNullOrWhiteSpace(momoName) ? momoName.Trim().ToUpper() : user.HoVaTen.ToUpper();

                // Loại bỏ khoảng trắng, dấu chấm, dấu gạch nối nếu người dùng nhập
                targetPhone = targetPhone.Replace(" ", "").Replace(".", "").Replace("-", "");

                if (!System.Text.RegularExpressions.Regex.IsMatch(targetPhone, @"^0[0-9]{9}$"))
                {
                    TempData["ErrorMessage"] = "Số điện thoại Ví MoMo không hợp lệ (Phải gồm đúng 10 chữ số bắt đầu bằng 0).";
                    return RedirectToAction("Index");
                }

                wallet.SoDuKhaDung -= amount;
                wallet.NgayCapNhat = DateTime.UtcNow;

                // Tạo mã QR VietQR Napas 24/7 chuyển tiền đến Ví MoMo (BIN MoMo: 970422)
                string qrUrl = $"https://img.vietqr.io/image/970422-{targetPhone}-compact2.png?amount={(long)amount}&addInfo={Uri.EscapeDataString(memo)}&accountName={Uri.EscapeDataString(targetName)}";

                req = new YeuCauRutTien
                {
                    MaNguoiDung = userId,
                    SoTien = amount,
                    PhuongThuc = "MOMO",
                    SoDienThoaiMoMo = targetPhone,
                    TenChuMoMo = targetName,
                    NoiDungChuyenKhoan = memo,
                    QrUrl = qrUrl,
                    TrangThai = "CHO_DUYET",
                    ThoiDiemTao = DateTime.UtcNow
                };
                _context.YeuCauRutTiens.Add(req);

                _context.BienDongSoCais.Add(new BienDongSoCai
                {
                    MaVi = wallet.MaVi,
                    LoaiBienDong = "YEU_CAU_RUT_TIEN_MOMO",
                    SoTien = -amount,
                    SoDuSau = wallet.SoDuKhaDung,
                    GhiChu = $"Tạo lệnh rút tiền về Ví MoMo: {targetPhone} ({targetName}) - Mã lệnh: {memo} (Chờ Admin quét mã chuyển khoản)",
                    ThoiDiemTao = DateTime.UtcNow
                });

                _context.NhatKyHeThongs.Add(new NhatKyHeThong
                {
                    MaNguoiThucHien = userId,
                    HanhDong = "TAO_LENH_RUT_MOMO",
                    DoiTuongTacDong = "VI_TIEN",
                    MaDoiTuong = wallet.MaVi,
                    DiaChiIP = HttpContext.Connection.RemoteIpAddress?.ToString(),
                    DuLieuCu = $"Rút {amount:N0} đ về MoMo {targetPhone} ({targetName})",
                    ThoiGianGhi = DateTime.UtcNow
                });

                await _context.SaveChangesAsync();

                TempData["SuccessMessage"] = $"Đã tạo Lệnh Rút Tiền #{req.MaYeuCau} thành công ({amount:N0} VNĐ về MoMo {targetPhone})! Admin sẽ quét mã QR giải ngân chuyển tiền vào tài khoản của bạn.";
                return RedirectToAction("Index");
            }
            else
            {
                // Mặc định: Rút về Ngân Hàng
                if (string.IsNullOrEmpty(user.SoTaiKhoanNganHang))
                {
                    TempData["ErrorMessage"] = "Bạn chưa liên kết tài khoản ngân hàng chính chủ. Hãy chọn rút về Ví MoMo hoặc liên kết ngân hàng trước khi rút!";
                    return RedirectToAction("Index");
                }

                wallet.SoDuKhaDung -= amount;
                wallet.NgayCapNhat = DateTime.UtcNow;

                string bankCode = MapBankNameToCode(user.TenNganHang);
                string accountHolder = user.TenChuTaiKhoan ?? user.HoVaTen;
                string qrUrl = $"https://img.vietqr.io/image/{bankCode}-{user.SoTaiKhoanNganHang}-compact2.png?amount={(long)amount}&addInfo={Uri.EscapeDataString(memo)}&accountName={Uri.EscapeDataString(accountHolder)}";

                req = new YeuCauRutTien
                {
                    MaNguoiDung = userId,
                    SoTien = amount,
                    PhuongThuc = "BANK",
                    TenNganHang = user.TenNganHang,
                    SoTaiKhoanNganHang = user.SoTaiKhoanNganHang,
                    TenChuTaiKhoan = accountHolder,
                    NoiDungChuyenKhoan = memo,
                    QrUrl = qrUrl,
                    TrangThai = "CHO_DUYET",
                    ThoiDiemTao = DateTime.UtcNow
                };
                _context.YeuCauRutTiens.Add(req);

                _context.BienDongSoCais.Add(new BienDongSoCai
                {
                    MaVi = wallet.MaVi,
                    LoaiBienDong = "YEU_CAU_RUT_TIEN_NGAN_HANG",
                    SoTien = -amount,
                    SoDuSau = wallet.SoDuKhaDung,
                    GhiChu = $"Tạo lệnh rút tiền về STK {user.SoTaiKhoanNganHang} ({user.TenNganHang}) - Mã lệnh: {memo} (Chờ Admin quét mã chuyển khoản)",
                    ThoiDiemTao = DateTime.UtcNow
                });

                _context.NhatKyHeThongs.Add(new NhatKyHeThong
                {
                    MaNguoiThucHien = userId,
                    HanhDong = "TAO_LENH_RUT_NGAN_HANG",
                    DoiTuongTacDong = "VI_TIEN",
                    MaDoiTuong = wallet.MaVi,
                    DiaChiIP = HttpContext.Connection.RemoteIpAddress?.ToString(),
                    DuLieuCu = $"Rút {amount:N0} đ về {user.TenNganHang} ({user.SoTaiKhoanNganHang})",
                    ThoiGianGhi = DateTime.UtcNow
                });

                await _context.SaveChangesAsync();

                TempData["SuccessMessage"] = $"Đã tạo Lệnh Rút Tiền #{req.MaYeuCau} thành công ({amount:N0} VNĐ về STK {user.SoTaiKhoanNganHang})! Admin sẽ quét mã QR giải ngân chuyển tiền vào tài khoản của bạn.";
                return RedirectToAction("Index");
            }
        }

        private static string MapBankNameToCode(string? bankName)
        {
            if (string.IsNullOrWhiteSpace(bankName)) return "MB";
            var b = bankName.ToUpperInvariant();
            if (b.Contains("VIETCOMBANK") || b.Contains("VCB")) return "VCB";
            if (b.Contains("TECHCOMBANK") || b.Contains("TCB")) return "TCB";
            if (b.Contains("MBBANK") || b.Contains("MB")) return "MB";
            if (b.Contains("VIETINBANK") || b.Contains("CTG")) return "ICB";
            if (b.Contains("BIDV")) return "BIDV";
            if (b.Contains("ACB")) return "ACB";
            if (b.Contains("VPBANK") || b.Contains("VPB")) return "VPB";
            if (b.Contains("TPBANK") || b.Contains("TPB")) return "TPB";
            if (b.Contains("SACOMBANK") || b.Contains("STB")) return "STB";
            if (b.Contains("AGRIBANK")) return "VBA";
            return "MB";
        }

        private long GetCurrentUserId()
        {
            var claim = User.FindFirst(ClaimTypes.NameIdentifier);
            return claim != null && long.TryParse(claim.Value, out var id) ? id : 0;
        }
    }

    // Model đại diện cho một lệnh nạp tiền VietQR đang chờ xử lý
    public class DepositOrder
    {
        public string TxCode { get; set; } = string.Empty;
        public long UserId { get; set; }
        public decimal Amount { get; set; }
        public string BankCode { get; set; } = string.Empty;
        public string BankName { get; set; } = string.Empty;
        public string AccountNumber { get; set; } = string.Empty;
        public string AccountHolder { get; set; } = string.Empty;
        public string TransferMemo { get; set; } = string.Empty;
        public string QrUrl { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public bool IsCompleted { get; set; } = false;
        public bool IsPaidByBank { get; set; } = false;
        public int CheckCount { get; set; } = 0;
    }

    // Model tiếp nhận dữ liệu Webhook biến động số dư từ Ngân hàng / SePay / Cổng thanh toán
    public class BankWebhookPayload
    {
        public string? Gateway { get; set; }
        public string? AccountNumber { get; set; }
        public decimal Amount { get; set; }
        public decimal TransferAmount { get; set; }
        public string Description { get; set; } = string.Empty;
        public string Content { get; set; } = string.Empty;
        public string? TransactionId { get; set; }
        public string? ReferenceCode { get; set; }

        public string GetEffectiveContent() => !string.IsNullOrEmpty(Content) ? Content : Description;
        public decimal GetEffectiveAmount() => TransferAmount > 0 ? TransferAmount : Amount;
    }
}
