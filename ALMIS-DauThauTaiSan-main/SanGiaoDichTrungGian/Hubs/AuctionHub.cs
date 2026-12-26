using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using SanGiaoDichTrungGian.Models;
using SanGiaoDichTrungGian.Services;
using System.Collections.Concurrent;
using System.Data;
using System.Security.Claims;

namespace SanGiaoDichTrungGian.Hubs
{
    public class AuctionHub : Hub
    {
        private readonly EscrowDbContext _context;
        private readonly IAiAuctionAdvisorService _aiAdvisor;
        private static readonly ConcurrentDictionary<long, (string HostConnId, string HostName)> _liveHosts = new();
        private static readonly ConcurrentDictionary<string, long> _connectionRooms = new();

        public AuctionHub(EscrowDbContext context, IAiAuctionAdvisorService aiAdvisor)
        {
            _context = context;
            _aiAdvisor = aiAdvisor;
        }

        public async Task JoinAuction(long maPhien)
        {
            var userId = GetCurrentUserId();
            if (userId == 0)
            {
                await Clients.Caller.SendAsync("ReceiveBidError", "Vui lòng đăng nhập để tham gia phòng đấu giá!");
                return;
            }

            var user = await _context.NguoiDungs.AsNoTracking().FirstOrDefaultAsync(u => u.MaNguoiDung == userId);
            if (user == null || user.IsBlocked)
            {
                await Clients.Caller.SendAsync("ReceiveBidError", "Tài khoản của bạn đã bị khóa quyền truy cập phòng đấu giá!");
                return;
            }

            var auction = await _context.PhienDauGias.AsNoTracking().FirstOrDefaultAsync(p => p.MaPhien == maPhien);
            bool isPrivileged = auction != null &&
                (auction.MaNguoiBan == userId || Context.User?.IsInRole("ADMIN") == true || Context.User?.IsInRole("MODERATOR") == true);
            if (auction == null || (auction.TrangThaiKiemDuyet != "DA_DUYET_LEN_SAN" && !isPrivileged))
            {
                await Clients.Caller.SendAsync("ReceiveBidError", "Phiên đấu giá chưa được phép mở hoặc bạn không có quyền truy cập!");
                return;
            }

            _connectionRooms[Context.ConnectionId] = maPhien;
            await Groups.AddToGroupAsync(Context.ConnectionId, $"Auction_{maPhien}");

            if (_liveHosts.TryGetValue(maPhien, out var hostInfo) && hostInfo.HostConnId != Context.ConnectionId)
            {
                await Clients.Caller.SendAsync("SellerLiveStatusChanged", new
                {
                    isLive = true,
                    hostConnectionId = hostInfo.HostConnId,
                    hostName = hostInfo.HostName
                });
            }
        }

        public async Task LeaveAuction(long maPhien)
        {
            await Groups.RemoveFromGroupAsync(Context.ConnectionId, $"Auction_{maPhien}");
        }

        public override async Task OnDisconnectedAsync(Exception? exception)
        {
            if (_connectionRooms.TryRemove(Context.ConnectionId, out long maPhien))
            {
                if (_liveHosts.TryGetValue(maPhien, out var hostInfo))
                {
                    if (hostInfo.HostConnId == Context.ConnectionId)
                    {
                        _liveHosts.TryRemove(maPhien, out _);
                        await Clients.Group($"Auction_{maPhien}").SendAsync("SellerLiveStatusChanged", new
                        {
                            isLive = false,
                            hostConnectionId = Context.ConnectionId,
                            hostName = hostInfo.HostName
                        });
                    }
                    else
                    {
                        await Clients.Client(hostInfo.HostConnId).SendAsync("ReceiveLiveViewerLeft", Context.ConnectionId);
                    }
                }
            }
            await base.OnDisconnectedAsync(exception);
        }

        public async Task StartSellerLive(long maPhien)
        {
            var userId = GetCurrentUserId();
            if (userId == 0) return;

            var auction = await _context.PhienDauGias.AsNoTracking().FirstOrDefaultAsync(p => p.MaPhien == maPhien);
            bool canBroadcast = auction != null &&
                (auction.MaNguoiBan == userId || Context.User?.IsInRole("ADMIN") == true || Context.User?.IsInRole("MODERATOR") == true);

            if (!canBroadcast)
            {
                await Clients.Caller.SendAsync("ReceiveBidError", "Chỉ Cán bộ đề xuất tài sản hoặc Hội đồng mới có quyền phát Live phòng này.");
                return;
            }

            var user = await _context.NguoiDungs.AsNoTracking().FirstOrDefaultAsync(u => u.MaNguoiDung == userId);
            string hostName = user?.HoVaTen ?? "Chủ tài sản";
            _liveHosts[maPhien] = (Context.ConnectionId, hostName);
            _connectionRooms[Context.ConnectionId] = maPhien;

            await Clients.Group($"Auction_{maPhien}").SendAsync("SellerLiveStatusChanged", new
            {
                isLive = true,
                hostConnectionId = Context.ConnectionId,
                hostName = hostName
            });
        }

        public async Task StopSellerLive(long maPhien)
        {
            if (_liveHosts.TryGetValue(maPhien, out var hostInfo) && hostInfo.HostConnId == Context.ConnectionId)
            {
                _liveHosts.TryRemove(maPhien, out _);
                await Clients.Group($"Auction_{maPhien}").SendAsync("SellerLiveStatusChanged", new
                {
                    isLive = false,
                    hostConnectionId = Context.ConnectionId,
                    hostName = hostInfo.HostName
                });
            }
        }

        public async Task RequestLiveOffer(long maPhien, string hostConnectionId)
        {
            if (GetCurrentUserId() == 0 || string.IsNullOrWhiteSpace(hostConnectionId)) return;
            await Clients.Client(hostConnectionId).SendAsync("ReceiveLiveViewerRequest", Context.ConnectionId);
        }

        public async Task SendLiveOffer(string viewerConnectionId, long maPhien, string sdp)
        {
            if (GetCurrentUserId() == 0 || string.IsNullOrWhiteSpace(viewerConnectionId)) return;
            await Clients.Client(viewerConnectionId).SendAsync("ReceiveLiveOffer", new
            {
                hostConnectionId = Context.ConnectionId,
                maPhien = maPhien,
                sdp = sdp
            });
        }

        public async Task SendLiveAnswer(string hostConnectionId, long maPhien, string sdp)
        {
            if (GetCurrentUserId() == 0 || string.IsNullOrWhiteSpace(hostConnectionId)) return;
            await Clients.Client(hostConnectionId).SendAsync("ReceiveLiveAnswer", new
            {
                viewerConnectionId = Context.ConnectionId,
                maPhien = maPhien,
                sdp = sdp
            });
        }

        public async Task SendLiveIceCandidate(string targetConnectionId, long maPhien, string candidateJson)
        {
            if (GetCurrentUserId() == 0 || string.IsNullOrWhiteSpace(targetConnectionId)) return;
            await Clients.Client(targetConnectionId).SendAsync("ReceiveLiveIceCandidate", new
            {
                senderConnectionId = Context.ConnectionId,
                maPhien = maPhien,
                candidateJson = candidateJson
            });
        }

        public async Task PlaceBid(long maPhien, decimal giaDau)
        {
            var userId = GetCurrentUserId();
            if (userId == 0)
            {
                await Clients.Caller.SendAsync("ReceiveBidError", "Vui lòng đăng nhập để tham gia đặt giá!");
                return;
            }

            if (giaDau <= 0 || giaDau > 1_000_000_000_000m)
            {
                await Clients.Caller.SendAsync("ReceiveBidError", "Số tiền đặt giá không hợp lệ!");
                return;
            }

            var currentUser = await _context.NguoiDungs.AsNoTracking().FirstOrDefaultAsync(u => u.MaNguoiDung == userId);
            if (currentUser == null || currentUser.IsBlocked)
            {
                await Clients.Caller.SendAsync("ReceiveBidError", "Tài khoản của bạn đang bị khóa quyền giao dịch trên hệ thống!");
                return;
            }

            decimal newPrice = 0m;
            decimal stepPrice = 0m;
            int totalBids = 0;
            int userTrustScore = 5;
            int extensionCount = 0;
            bool daGiaHan = false;
            string utcEndIso = string.Empty;
            string nowTimeStr = string.Empty;
            string maskedName = MaskFullName(currentUser.HoVaTen);
            string chatBidText = string.Empty;
            string chatTimeStr = string.Empty;

            // GIAO DỊCH NGUYÊN TỬ + KHÓA HÀNG PESSIMISTIC (UPDLOCK, ROWLOCK) NGĂN RACE CONDITION ĐẶT GIÁ ĐỒNG THỜI
            await using var tx = await _context.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
            try
            {
                var auction = await _context.PhienDauGias
                    .FromSqlInterpolated($"SELECT * FROM PhienDauGia WITH (UPDLOCK, ROWLOCK) WHERE MaPhien = {maPhien}")
                    .FirstOrDefaultAsync();

                if (auction == null)
                {
                    await tx.RollbackAsync();
                    await Clients.Caller.SendAsync("ReceiveBidError", "Không tìm thấy phiên đấu giá!");
                    return;
                }

                var now = DateTime.UtcNow;

                if (auction.TrangThaiKiemDuyet != "DA_DUYET_LEN_SAN")
                {
                    await tx.RollbackAsync();
                    await Clients.Caller.SendAsync("ReceiveBidError", "Phiên đấu giá chưa được Hội đồng thẩm định phê duyệt mở sàn!");
                    return;
                }

                if (auction.TrangThai != "DANG_DIEN_RA" || now > auction.ThoiDiemKetThuc)
                {
                    await tx.RollbackAsync();
                    await Clients.Caller.SendAsync("ReceiveBidError", "Phiên đấu giá đã kết thúc hoặc đang tạm khóa nhận giá!");
                    return;
                }

                if (auction.MaNguoiBan == userId)
                {
                    await tx.RollbackAsync();
                    await Clients.Caller.SendAsync("ReceiveBidError", "Cán bộ đề xuất/người bán không được tự đặt giá cho tài sản của mình!");
                    return;
                }

                if (auction.MaNguoiThangCuoc.HasValue && auction.MaNguoiThangCuoc.Value == userId)
                {
                    await tx.RollbackAsync();
                    await Clients.Caller.SendAsync("ReceiveBidError", "Bạn đang là người dẫn đầu mức giá cao nhất hiện tại, không thể tự trả giá vượt chính mình!");
                    return;
                }

                // 1. Kiểm tra Điểm Tín Nhiệm (Gatekeeping)
                var userCredit = await _context.TinNhiemNguoiDungs.FirstOrDefaultAsync(t => t.MaNguoiDung == userId);
                if (userCredit == null)
                {
                    userCredit = new TinNhiemNguoiDung
                    {
                        MaNguoiDung = userId,
                        DiemTinNhiem = 5,
                        HanMucKhaDung = 20000000m,
                        HanMucTamKhoa = 0m,
                        TongHanMuc = 20000000m,
                        DiemUyTin = 50,
                        NgayCapNhat = now
                    };
                    _context.TinNhiemNguoiDungs.Add(userCredit);
                    _context.LichSuTinNhiems.Add(new LichSuTinNhiem
                    {
                        MaNguoiDung = userId,
                        DiemCu = 5,
                        DiemMoi = 5,
                        ChenhLech = 0,
                        LoaiBienDong = "KHOI_TAO",
                        LyDo = "Khởi tạo hồ sơ tín nhiệm mặc định 5/7 sao khi tham gia đấu giá",
                        ThoiGian = now
                    });
                }

                if (userCredit.IsBlacklisted)
                {
                    await tx.RollbackAsync();
                    await Clients.Caller.SendAsync("ReceiveBidError", "Tài khoản của bạn đã bị đưa vào danh sách hạn chế (Blacklist) do vi phạm quy chế!");
                    return;
                }

                if (userCredit.DiemTinNhiem < auction.DiemTinNhiemYeuCau)
                {
                    await tx.RollbackAsync();
                    await Clients.Caller.SendAsync("ReceiveBidError",
                        $"Bạn chưa đủ Điểm Tín Nhiệm! Phiên này yêu cầu tối thiểu {auction.DiemTinNhiemYeuCau}/7 sao (hiện có {userCredit.DiemTinNhiem}/7 sao).");
                    return;
                }

                // 2. Kiểm tra bước giá hợp lệ dựa trên trạng thái vừa khóa
                decimal minRequired = auction.TongLuotDau == 0
                    ? auction.GiaKhoiDiem
                    : auction.GiaHienTai + auction.BuocGiaToiThieu;

                if (giaDau < minRequired)
                {
                    await tx.RollbackAsync();
                    await Clients.Caller.SendAsync("ReceiveBidError",
                        $"Giá không còn hợp lệ (hoặc đã có đối tác khác nhanh tay hơn)! Mức giá tối thiểu tiếp theo phải từ {minRequired:N0} VNĐ.");
                    return;
                }

                // 3. Chuyển trạng thái lượt bid dẫn đầu trước đó thành BI_VUOT_GIA
                var prevBids = await _context.LuotDauGias
                    .Where(l => l.MaPhien == maPhien && l.TrangThai == "DANG_DAN_DAU")
                    .ToListAsync();
                foreach (var b in prevBids)
                {
                    b.TrangThai = "BI_VUOT_GIA";
                }

                // 4. Ghi nhận lượt đấu giá mới
                var newBid = new LuotDauGia
                {
                    MaPhien = maPhien,
                    MaNguoiDau = userId,
                    GiaDau = giaDau,
                    ThoiDiemDau = now,
                    TrangThai = "DANG_DAN_DAU"
                };
                _context.LuotDauGias.Add(newBid);

                // 5. Cập nhật trạng thái Phiên
                auction.GiaHienTai = giaDau;
                auction.TongLuotDau += 1;
                auction.MaNguoiThangCuoc = userId;

                // 6. Cơ chế Anti-Sniping thống nhất: Trong 30 giây cuối -> cộng +45 giây, giới hạn tối đa 10 lần gia hạn
                var remainingSeconds = (auction.ThoiDiemKetThuc - now).TotalSeconds;
                if (remainingSeconds > 0 && remainingSeconds <= 30 && auction.SoLanGiaHan < 10)
                {
                    auction.ThoiDiemKetThuc = auction.ThoiDiemKetThuc.AddSeconds(45);
                    auction.SoLanGiaHan += 1;
                    daGiaHan = true;
                }

                chatBidText = $"đã đặt giá {giaDau:N0} VNĐ (Tín nhiệm: {userCredit.DiemTinNhiem}/7 ⭐)"
                    + (daGiaHan ? $" • [Anti-Sniping +{45}s lần {auction.SoLanGiaHan}/10]" : "");
                var bidChatMsg = new TinNhanPhien
                {
                    MaPhien = maPhien,
                    MaNguoiGui = userId,
                    TenNguoiGui = maskedName,
                    NoiDung = chatBidText,
                    LoaiTinNhan = "DAT_GIA",
                    ThoiGianGui = now
                };
                _context.TinNhanPhiens.Add(bidChatMsg);

                await _context.SaveChangesAsync();
                await tx.CommitAsync();

                newPrice = auction.GiaHienTai;
                stepPrice = auction.BuocGiaToiThieu;
                totalBids = auction.TongLuotDau;
                userTrustScore = userCredit.DiemTinNhiem;
                extensionCount = auction.SoLanGiaHan;
                utcEndIso = DateTime.SpecifyKind(auction.ThoiDiemKetThuc, DateTimeKind.Utc).ToString("o");
                nowTimeStr = now.ToString("HH:mm:ss");
                chatTimeStr = now.ToLocalTime().ToString("HH:mm:ss");
            }
            catch (DbUpdateConcurrencyException)
            {
                await tx.RollbackAsync();
                await Clients.Caller.SendAsync("ReceiveBidError", "Phiên vừa có cập nhật đồng thời từ đối tác khác, vui lòng kiểm tra giá mới và đặt lại!");
                return;
            }
            catch (Exception)
            {
                await tx.RollbackAsync();
                await Clients.Caller.SendAsync("ReceiveBidError", "Có lỗi giao dịch khi ghi nhận lượt đặt giá, vui lòng thử lại!");
                return;
            }

            // 7. Phát sóng WebSocket Real-time sau khi DB Commit thành công 100%
            await Clients.Group($"Auction_{maPhien}").SendAsync("ReceiveNewBid", new
            {
                maPhien = maPhien,
                giaHienTai = newPrice,
                giaHienTaiFormatted = $"{newPrice:N0} VNĐ",
                buocGiaTiepTheo = newPrice + stepPrice,
                tenNguoiDau = maskedName,
                nguoiDauTen = maskedName,
                diemTinNhiem = userTrustScore,
                tongLuotDau = totalBids,
                soLanGiaHan = extensionCount,
                thoiDiemDau = nowTimeStr,
                thoiDiemKetThuc = utcEndIso,
                thoiDiemKetThucIso = utcEndIso,
                daGiaHan = daGiaHan
            });

            await Clients.Group($"Auction_{maPhien}").SendAsync("ReceiveChatMessage", new
            {
                tenNguoiGui = maskedName,
                diemTinNhiem = userTrustScore,
                noiDung = chatBidText,
                loaiTinNhan = "DAT_GIA",
                thoiGian = chatTimeStr
            });
        }

        public async Task SendChatMessage(long maPhien, string message)
        {
            var userId = GetCurrentUserId();
            if (userId == 0)
            {
                await Clients.Caller.SendAsync("ReceiveChatError", "Vui lòng đăng nhập tài khoản để tham gia trò chuyện trong phòng!");
                return;
            }
            if (string.IsNullOrWhiteSpace(message)) return;

            var user = await _context.NguoiDungs.AsNoTracking().FirstOrDefaultAsync(u => u.MaNguoiDung == userId);
            if (user == null || user.IsBlocked)
            {
                await Clients.Caller.SendAsync("ReceiveChatError", "Tài khoản đang bị khóa, không thể gửi tin nhắn.");
                return;
            }

            var trimmedMsg = message.Trim();
            if (trimmedMsg.Length > 500)
                trimmedMsg = trimmedMsg.Substring(0, 500);

            var credit = await _context.TinNhiemNguoiDungs.FirstOrDefaultAsync(t => t.MaNguoiDung == userId);
            int score = credit?.DiemTinNhiem ?? 5;
            string maskedName = MaskFullName(user.HoVaTen);

            var chat = new TinNhanPhien
            {
                MaPhien = maPhien,
                MaNguoiGui = userId,
                TenNguoiGui = maskedName,
                NoiDung = trimmedMsg,
                LoaiTinNhan = "CHAT",
                ThoiGianGui = DateTime.UtcNow
            };

            _context.TinNhanPhiens.Add(chat);
            await _context.SaveChangesAsync();

            var payload = new
            {
                tenNguoiGui = maskedName,
                diemTinNhiem = score,
                noiDung = chat.NoiDung,
                loaiTinNhan = "CHAT",
                thoiGian = chat.ThoiGianGui.ToLocalTime().ToString("HH:mm:ss")
            };

            await Clients.Group($"Auction_{maPhien}").SendAsync("ReceiveChatMessage", payload);
            await Clients.Group($"Auction_{maPhien}").SendAsync("ReceiveComment", payload);
        }

        public Task SendComment(long maPhien, string message) => SendChatMessage(maPhien, message);

        public async Task RequestCreditVoucher(long maPhien, decimal amount, string reason)
        {
            var userId = GetCurrentUserId();
            if (userId == 0 || amount <= 0) return;

            var auction = await _context.PhienDauGias.FindAsync(maPhien);
            if (auction == null || auction.MaNguoiBan == userId) return;

            var voucher = new BaoLanhHanMuc
            {
                MaPhien = maPhien,
                MaNguoiBan = auction.MaNguoiBan,
                MaNguoiDuocBaoLanh = userId,
                SoTienBaoLanhThem = amount,
                GhiChuLyDo = reason,
                TrangThai = "CHO_DUYET",
                ThoiDiemYeuCau = DateTime.UtcNow
            };

            _context.BaoLanhHanMucs.Add(voucher);
            await _context.SaveChangesAsync();

            var requester = await _context.NguoiDungs.FindAsync(userId);
            var credit = await _context.TinNhiemNguoiDungs.FirstOrDefaultAsync(t => t.MaNguoiDung == userId);

            var aiResult = await _aiAdvisor.EvaluateBidderRiskAsync(userId, amount);

            await Clients.Group($"Auction_{maPhien}").SendAsync("ReceiveVoucherRequest", new
            {
                voucherId = voucher.MaBaoLanh,
                buyerId = userId,
                buyerName = requester?.HoVaTen ?? "Người mua",
                diemTinNhiem = credit?.DiemTinNhiem ?? 5,
                soTienXin = amount,
                soTienXinFormatted = $"{amount:N0} VNĐ",
                lyDo = reason,
                aiRiskScore = aiResult.RiskScore,
                aiRiskLevel = aiResult.RiskLevel,
                aiAdvice = aiResult.Recommendation
            });
        }

        public async Task ApproveCreditVoucher(long voucherId, bool isApproved)
        {
            var userId = GetCurrentUserId();
            var voucher = await _context.BaoLanhHanMucs.FindAsync(voucherId);
            if (voucher == null || voucher.MaNguoiBan != userId) return;

            voucher.TrangThai = isApproved ? "DA_DUYET" : "TU_CHOI";
            voucher.ThoiDiemDuyet = DateTime.UtcNow;
            await _context.SaveChangesAsync();

            await Clients.Group($"Auction_{voucher.MaPhien}").SendAsync("ReceiveVoucherDecision", new
            {
                voucherId = voucherId,
                buyerId = voucher.MaNguoiDuocBaoLanh,
                isApproved = isApproved,
                soTienBaoLanh = voucher.SoTienBaoLanhThem,
                message = isApproved 
                    ? $"Người bán đã duyệt cấp thêm {voucher.SoTienBaoLanhThem:N0} VNĐ hạn mức cho bạn!" 
                    : "Người bán đã từ chối yêu cầu bảo lãnh hạn mức."
            });
        }

        private long GetCurrentUserId()
        {
            var claim = Context.User?.FindFirst(ClaimTypes.NameIdentifier);
            if (claim != null && long.TryParse(claim.Value, out long id))
            {
                return id;
            }
            return 0;
        }

        private string MaskFullName(string fullName)
        {
            if (string.IsNullOrWhiteSpace(fullName)) return "Người dùng ẩn";
            var parts = fullName.Trim().Split(' ');
            if (parts.Length <= 1) return fullName;
            string last = parts[^1];
            return $"{parts[0]} *** {last}";
        }
    }
}
