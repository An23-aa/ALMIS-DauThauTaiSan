using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using SanGiaoDichTrungGian.Models;
using System.Collections.Concurrent;
using System.Security.Claims;

namespace SanGiaoDichTrungGian.Hubs
{
    public class GeneralChatHub : Hub
    {
        private readonly EscrowDbContext _context;
        private static readonly ConcurrentDictionary<string, byte> _onlineConnections = new();

        public GeneralChatHub(EscrowDbContext context)
        {
            _context = context;
        }

        public override async Task OnConnectedAsync()
        {
            _onlineConnections.TryAdd(Context.ConnectionId, 0);
            await Clients.All.SendAsync("UpdateOnlineCount", _onlineConnections.Count);
            await base.OnConnectedAsync();
        }

        public override async Task OnDisconnectedAsync(Exception? exception)
        {
            _onlineConnections.TryRemove(Context.ConnectionId, out _);
            await Clients.All.SendAsync("UpdateOnlineCount", _onlineConnections.Count);
            await base.OnDisconnectedAsync(exception);
        }

        public async Task SendGlobalMessage(string message)
        {
            var userId = GetCurrentUserId();
            if (userId == 0)
            {
                await Clients.Caller.SendAsync("ReceiveGlobalChatError", "Vui lòng đăng nhập tài khoản để gửi tin nhắn vào Chat Chung!");
                return;
            }

            if (string.IsNullOrWhiteSpace(message)) return;

            var trimmed = message.Trim();
            if (trimmed.Length > 500)
                trimmed = trimmed.Substring(0, 500);

            var user = await _context.NguoiDungs.FindAsync(userId);
            if (user == null || user.IsBlocked)
            {
                await Clients.Caller.SendAsync("ReceiveGlobalChatError", "Tài khoản không hợp lệ hoặc đang bị tạm khóa.");
                return;
            }

            var credit = await _context.TinNhiemNguoiDungs.FirstOrDefaultAsync(t => t.MaNguoiDung == userId);
            int score = credit?.DiemTinNhiem ?? 5;
            string displayName = string.IsNullOrWhiteSpace(user.HoVaTen) ? "Thành viên" : user.HoVaTen.Trim();
            string role = string.IsNullOrWhiteSpace(user.VaiTro) ? "USER" : user.VaiTro.ToUpper();

            var chatMsg = new TinNhanChung
            {
                MaNguoiGui = userId,
                TenNguoiGui = displayName,
                VaiTro = role,
                DiemTinNhiem = score,
                NoiDung = trimmed,
                ThoiGianGui = DateTime.UtcNow
            };

            _context.TinNhanChungs.Add(chatMsg);
            await _context.SaveChangesAsync();

            await Clients.All.SendAsync("ReceiveGlobalMessage", new
            {
                maTinNhan = chatMsg.MaTinNhan,
                maNguoiGui = chatMsg.MaNguoiGui,
                tenNguoiGui = chatMsg.TenNguoiGui,
                vaiTro = chatMsg.VaiTro,
                diemTinNhiem = chatMsg.DiemTinNhiem,
                noiDung = chatMsg.NoiDung,
                thoiGian = chatMsg.ThoiGianGui.ToLocalTime().ToString("HH:mm:ss")
            });
        }

        private long GetCurrentUserId()
        {
            var claim = Context.User?.FindFirst(ClaimTypes.NameIdentifier);
            if (claim != null && long.TryParse(claim.Value, out long id))
                return id;
            return 0;
        }
    }
}
