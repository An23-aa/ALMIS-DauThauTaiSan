using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using SanGiaoDichTrungGian.Models;
using SanGiaoDichTrungGian.Services;
using System.Collections.Concurrent;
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

            var auction = await _context.PhienDauGias
                .Include(p => p.DanhSachLuotDau)
                .Include(p => p.DanhSachBaoLanh)
                .FirstOrDefaultAsync(p => p.MaPhien == maPhien);

            if (auction == null)
            {
                await Clients.Caller.SendAsync("ReceiveBidError", "Không tìm thấy phiên đấu giá!");
                return;
            }

            if (auction.TrangThaiKiemDuyet != "DA_DUYET_LEN_SAN")
            {
                await Clients.Caller.SendAsync("ReceiveBidError", "Phiên đấu giá chưa được Admin phê duyệt giấy tờ kiểm định!");
                return;
            }

            if (auction.TrangThai != "DANG_DIEN_RA" || DateTime.UtcNow > auction.ThoiDiemKetThuc)
            {
                await Clients.Caller.SendAsync("ReceiveBidError", "Phiên đấu giá đã kết thúc hoặc đang tạm khóa!");
                return;
            }

            if (auction.MaNguoiBan == userId)
            {
                await Clients.Caller.SendAsync("ReceiveBidError", "Bạn là người bán, không thể tự đặt giá cho sản phẩm của mình!");
                return;
            }

            // 1. KIỂM TRA ĐIỂM TÍN NHIỆM (GATEKEEPING / ĐẶT GHẾ TRƯỚC)
            var userCredit = await _context.TinNhiemNguoiDungs.FirstOrDefaultAsync(t => t.MaNguoiDung == userId);
            if (userCredit == null)
            {
                userCredit = new TinNhiemNguoiDung
                {
                    MaNguoiDung = userId,
                    DiemTinNhiem = 5, // Mặc định 5 điểm khi mới mở tài khoản
                    HanMucKhaDung = 20000000m,
                    HanMucTamKhoa = 0m,
                    TongHanMuc = 20000000m,
                    DiemUyTin = 50,
                    NgayCapNhat = DateTime.UtcNow
                };
                _context.TinNhiemNguoiDungs.Add(userCredit);
                await _context.SaveChangesAsync();
            }

            if (userCredit.IsBlacklisted)
            {
                await Clients.Caller.SendAsync("ReceiveBidError", "Tài khoản của bạn đã bị đưa vào Blacklist do vi phạm quy chế hoặc bùng kèo!");
                return;
            }

            // Kiểm tra ngưỡng điểm tín nhiệm yêu cầu của phiên
            if (userCredit.DiemTinNhiem < auction.DiemTinNhiemYeuCau)
            {
                await Clients.Caller.SendAsync("ReceiveBidError", 
                    $"Bạn chưa đủ Điểm Tín Nhiệm để tham gia phiên này! Phiên này yêu cầu tối thiểu {auction.DiemTinNhiemYeuCau}/7 điểm (điểm của bạn hiện tại là {userCredit.DiemTinNhiem}/7). Vui lòng tích lũy thêm uy tín từ các phiên phổ thông trước.");
                return;
            }

            // 2. Kiểm tra bước giá hợp lệ
            decimal minRequired = auction.TongLuotDau == 0 
                ? auction.GiaKhoiDiem 
                : auction.GiaHienTai + auction.BuocGiaToiThieu;

            if (giaDau < minRequired)
            {
                await Clients.Caller.SendAsync("ReceiveBidError", $"Giá đặt không hợp lệ! Mức giá tối thiểu tiếp theo phải từ {minRequired:N0} VNĐ.");
                return;
            }

            // 3. Chuyển trạng thái lượt bid của người dẫn đầu trước đó thành BI_VUOT_GIA
            if (auction.MaNguoiThangCuoc.HasValue && auction.MaNguoiThangCuoc.Value != userId)
            {
                var prevBids = await _context.LuotDauGias
                    .Where(l => l.MaPhien == maPhien && l.TrangThai == "DANG_DAN_DAU")
                    .ToListAsync();
                foreach (var b in prevBids)
                {
                    b.TrangThai = "BI_VUOT_GIA";
                }
            }

            // 6. Ghi nhận Lượt đấu giá mới
            var newBid = new LuotDauGia
            {
                MaPhien = maPhien,
                MaNguoiDau = userId,
                GiaDau = giaDau,
                ThoiDiemDau = DateTime.UtcNow,
                TrangThai = "DANG_DAN_DAU"
            };
            _context.LuotDauGias.Add(newBid);

            // 7. Cập nhật Phiên đấu giá
            auction.GiaHienTai = giaDau;
            auction.TongLuotDau += 1;
            auction.MaNguoiThangCuoc = userId;

            // 8. Thuật toán Anti-Sniping (Soft Close)
            bool daGiaHan = false;
            var remainingSeconds = (auction.ThoiDiemKetThuc - DateTime.UtcNow).TotalSeconds;
            if (remainingSeconds < 20 && remainingSeconds > 0)
            {
                auction.ThoiDiemKetThuc = DateTime.UtcNow.AddSeconds(45);
                daGiaHan = true;
            }

            var currentUser = await _context.NguoiDungs.FindAsync(userId);
            string maskedName = MaskFullName(currentUser?.HoVaTen ?? "Người dùng");

            var bidChatMsg = new TinNhanPhien
            {
                MaPhien = maPhien,
                MaNguoiGui = userId,
                TenNguoiGui = maskedName,
                NoiDung = $"đã đặt giá {giaDau:N0} VNĐ (Tín nhiệm: {userCredit.DiemTinNhiem}/7 ⭐)",
                LoaiTinNhan = "DAT_GIA",
                ThoiGianGui = DateTime.UtcNow
            };
            _context.TinNhanPhiens.Add(bidChatMsg);

            await _context.SaveChangesAsync();

            // 9. Phát sóng WebSocket Real-time
            string utcEndIso = DateTime.SpecifyKind(auction.ThoiDiemKetThuc, DateTimeKind.Utc).ToString("o");
            await Clients.Group($"Auction_{maPhien}").SendAsync("ReceiveNewBid", new
            {
                maPhien = maPhien,
                giaHienTai = auction.GiaHienTai,
                giaHienTaiFormatted = $"{auction.GiaHienTai:N0} VNĐ",
                buocGiaTiepTheo = auction.GiaHienTai + auction.BuocGiaToiThieu,
                tenNguoiDau = maskedName,
                nguoiDauTen = maskedName,
                diemTinNhiem = userCredit.DiemTinNhiem,
                tongLuotDau = auction.TongLuotDau,
                thoiDiemDau = DateTime.UtcNow.ToString("HH:mm:ss"),
                thoiDiemKetThuc = utcEndIso,
                thoiDiemKetThucIso = utcEndIso,
                daGiaHan = daGiaHan
            });

            await Clients.Group($"Auction_{maPhien}").SendAsync("ReceiveChatMessage", new
            {
                tenNguoiGui = maskedName,
                diemTinNhiem = userCredit.DiemTinNhiem,
                noiDung = bidChatMsg.NoiDung,
                loaiTinNhan = "DAT_GIA",
                thoiGian = bidChatMsg.ThoiGianGui.ToLocalTime().ToString("HH:mm:ss")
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

            var trimmedMsg = message.Trim();
            if (trimmedMsg.Length > 500)
                trimmedMsg = trimmedMsg.Substring(0, 500);

            var user = await _context.NguoiDungs.FindAsync(userId);
            var credit = await _context.TinNhiemNguoiDungs.FirstOrDefaultAsync(t => t.MaNguoiDung == userId);
            int score = credit?.DiemTinNhiem ?? 5;
            string maskedName = MaskFullName(user?.HoVaTen ?? "Đối tác");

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
