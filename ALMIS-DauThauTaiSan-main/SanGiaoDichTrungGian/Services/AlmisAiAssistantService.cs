using Microsoft.EntityFrameworkCore;
using SanGiaoDichTrungGian.Models;
using System.Globalization;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace SanGiaoDichTrungGian.Services
{
    public class AiChatHistoryItem
    {
        public string Role { get; set; } = "user";
        public string Text { get; set; } = string.Empty;
    }

    public class AiActionLink
    {
        public string Label { get; set; } = string.Empty;
        public string Url { get; set; } = string.Empty;
    }

    public class AiAssistantReply
    {
        public string Answer { get; set; } = string.Empty;
        public string Source { get; set; } = "ALMIS-AI";
        public List<AiActionLink> Actions { get; set; } = new();
        public List<string> Suggestions { get; set; } = new();
    }

    public interface IAlmisAiAssistantService
    {
        Task<AiAssistantReply> AskAsync(string question, long? userId, string? currentPath, List<AiChatHistoryItem>? history = null);
    }

    /// <summary>
    /// Trợ lý AI chuyên biệt của sàn ALMIS:
    /// Chỉ tư vấn, giải đáp và tra cứu dữ liệu thời gian thực trong phạm vi trang web ALMIS.
    /// Khi câu hỏi vượt quá tầm hiểu biết hoặc ngoài phạm vi web sẽ từ chối lịch sự và đề nghị mô tả rõ hơn / đổi câu hỏi.
    /// </summary>
    public class AlmisAiAssistantService : IAlmisAiAssistantService
    {
        private readonly EscrowDbContext _context;
        private readonly HttpClient _httpClient;
        private readonly IConfiguration _configuration;

        private sealed class UserContextSnapshot
        {
            public long UserId { get; set; }
            public string HoVaTen { get; set; } = string.Empty;
            public string VaiTro { get; set; } = "USER";
            public int DiemTinNhiem { get; set; } = 5;
            public bool IsBlocked { get; set; }
            public int ProposalCount { get; set; }
            public int BidCount { get; set; }
            public int WonDeliveryCount { get; set; }
        }

        private sealed class AuctionSnapshot
        {
            public long MaPhien { get; set; }
            public string TieuDe { get; set; } = string.Empty;
            public string DanhMuc { get; set; } = string.Empty;
            public decimal GiaKhoiDiem { get; set; }
            public decimal GiaHienTai { get; set; }
            public decimal BuocGiaToiThieu { get; set; }
            public int DiemTinNhiemYeuCau { get; set; }
            public int TongLuotDau { get; set; }
            public long MaNguoiBan { get; set; }
            public string TrangThai { get; set; } = string.Empty;
            public string TrangThaiKiemDuyet { get; set; } = string.Empty;
            public DateTime ThoiDiemKetThuc { get; set; }
        }

        private sealed class LiveContextSnapshot
        {
            public UserContextSnapshot? User { get; set; }
            public List<AuctionSnapshot> ActiveAuctions { get; set; } = new();
            public AuctionSnapshot? CurrentRoom { get; set; }
            public AuctionSnapshot? MentionedRoom { get; set; }
            public int TotalApprovedAuctions { get; set; }
            public int PendingApprovalCount { get; set; }
        }

        public AlmisAiAssistantService(
            EscrowDbContext context,
            HttpClient httpClient,
            IConfiguration configuration)
        {
            _context = context;
            _httpClient = httpClient;
            _configuration = configuration;
        }

        public async Task<AiAssistantReply> AskAsync(
            string question,
            long? userId,
            string? currentPath,
            List<AiChatHistoryItem>? history = null)
        {
            var trimmedQuestion = (question ?? string.Empty).Trim();
            if (trimmedQuestion.Length > 600)
                trimmedQuestion = trimmedQuestion.Substring(0, 600);

            var liveCtx = await LoadLiveContextAsync(userId, currentPath, trimmedQuestion);

            if (string.IsNullOrWhiteSpace(trimmedQuestion))
            {
                return BuildWelcomeReply(liveCtx);
            }

            var norm = NormalizeVietnamese(trimmedQuestion);

            // Chặn cứng trước nếu câu hỏi rõ ràng nằm ngoài phạm vi trang web ALMIS
            if (IsClearlyOutOfWebScope(norm))
            {
                return BuildOutOfScopeOrUnclearReply(trimmedQuestion, liveCtx, isOutOfScope: true);
            }

            // Nếu có cấu hình Gemini API Key hợp lệ thì gọi Gemini với ràng buộc nghiêm ngặt phạm vi web ALMIS
            var geminiReply = await TryAskGeminiAsync(trimmedQuestion, liveCtx, history);
            if (geminiReply != null)
            {
                return geminiReply;
            }

            // Bộ máy AI nội bộ nắm toàn bộ nghiệp vụ + dữ liệu thời gian thực của sàn ALMIS
            return BuildLocalAiReply(trimmedQuestion, norm, liveCtx, history);
        }

        private async Task<LiveContextSnapshot> LoadLiveContextAsync(long? userId, string? currentPath, string question)
        {
            var now = DateTime.UtcNow;
            var snapshot = new LiveContextSnapshot();

            if (userId.HasValue && userId.Value > 0)
            {
                var user = await _context.NguoiDungs
                    .AsNoTracking()
                    .FirstOrDefaultAsync(u => u.MaNguoiDung == userId.Value);

                if (user != null)
                {
                    var credit = await _context.TinNhiemNguoiDungs
                        .AsNoTracking()
                        .FirstOrDefaultAsync(t => t.MaNguoiDung == user.MaNguoiDung);

                    snapshot.User = new UserContextSnapshot
                    {
                        UserId = user.MaNguoiDung,
                        HoVaTen = user.HoVaTen,
                        VaiTro = (user.VaiTro ?? "USER").ToUpperInvariant(),
                        DiemTinNhiem = credit?.DiemTinNhiem ?? 5,
                        IsBlocked = user.IsBlocked || (credit?.IsBlacklisted ?? false),
                        ProposalCount = await _context.PhienDauGias.CountAsync(p => p.MaNguoiBan == user.MaNguoiDung),
                        BidCount = await _context.LuotDauGias.CountAsync(b => b.MaNguoiDau == user.MaNguoiDung),
                        WonDeliveryCount = await _context.PhienDauGias.CountAsync(p =>
                            p.MaNguoiThangCuoc == user.MaNguoiDung && p.TrangThai == "CHO_GIAO_NHAN")
                    };
                }
            }

            snapshot.TotalApprovedAuctions = await _context.PhienDauGias
                .CountAsync(p => p.TrangThaiKiemDuyet == "DA_DUYET_LEN_SAN");

            snapshot.PendingApprovalCount = await _context.PhienDauGias
                .CountAsync(p => p.TrangThaiKiemDuyet == "CHO_ADMIN_DUYET");

            snapshot.ActiveAuctions = await _context.PhienDauGias
                .Include(p => p.TaiSan)
                .AsNoTracking()
                .Where(p => p.TrangThaiKiemDuyet == "DA_DUYET_LEN_SAN"
                            && p.TrangThai == "DANG_DIEN_RA"
                            && p.ThoiDiemKetThuc > now)
                .OrderBy(p => p.ThoiDiemKetThuc)
                .Take(15)
                .Select(p => new AuctionSnapshot
                {
                    MaPhien = p.MaPhien,
                    TieuDe = p.TaiSan != null ? p.TaiSan.TenTaiSan : $"Tài sản #{p.MaTaiSan}",
                    DanhMuc = p.TaiSan != null ? p.TaiSan.DanhMuc : "KHAC",
                    GiaKhoiDiem = p.GiaKhoiDiem,
                    GiaHienTai = p.GiaHienTai,
                    BuocGiaToiThieu = p.BuocGiaToiThieu,
                    DiemTinNhiemYeuCau = p.DiemTinNhiemYeuCau,
                    TongLuotDau = p.TongLuotDau,
                    MaNguoiBan = p.MaNguoiBan,
                    TrangThai = p.TrangThai,
                    TrangThaiKiemDuyet = p.TrangThaiKiemDuyet,
                    ThoiDiemKetThuc = p.ThoiDiemKetThuc
                })
                .ToListAsync();

            if (!string.IsNullOrWhiteSpace(currentPath))
            {
                var roomMatch = Regex.Match(currentPath, @"/Auction/Room/(\d+)", RegexOptions.IgnoreCase);
                if (roomMatch.Success && long.TryParse(roomMatch.Groups[1].Value, out long roomId))
                {
                    snapshot.CurrentRoom = await QueryAuctionSnapshotAsync(roomId);
                }
            }

            // Nếu câu hỏi nhắc cụ thể tới "phòng #2", "phiên 2", "mã #5"...
            var mentionedMatch = Regex.Match(NormalizeVietnamese(question), @"(?:phong|phien|ma|ts)\s*#?\s*(\d+)|#(\d+)");
            if (mentionedMatch.Success)
            {
                var rawId = !string.IsNullOrEmpty(mentionedMatch.Groups[1].Value)
                    ? mentionedMatch.Groups[1].Value
                    : mentionedMatch.Groups[2].Value;
                if (long.TryParse(rawId, out long mentionedId))
                {
                    snapshot.MentionedRoom = await QueryAuctionSnapshotAsync(mentionedId);
                }
            }

            return snapshot;
        }

        private Task<AuctionSnapshot?> QueryAuctionSnapshotAsync(long roomId)
        {
            return _context.PhienDauGias
                .Include(p => p.TaiSan)
                .AsNoTracking()
                .Where(p => p.MaPhien == roomId)
                .Select(p => new AuctionSnapshot
                {
                    MaPhien = p.MaPhien,
                    TieuDe = p.TaiSan != null ? p.TaiSan.TenTaiSan : $"Tài sản #{p.MaTaiSan}",
                    DanhMuc = p.TaiSan != null ? p.TaiSan.DanhMuc : "KHAC",
                    GiaKhoiDiem = p.GiaKhoiDiem,
                    GiaHienTai = p.GiaHienTai,
                    BuocGiaToiThieu = p.BuocGiaToiThieu,
                    DiemTinNhiemYeuCau = p.DiemTinNhiemYeuCau,
                    TongLuotDau = p.TongLuotDau,
                    MaNguoiBan = p.MaNguoiBan,
                    TrangThai = p.TrangThai,
                    TrangThaiKiemDuyet = p.TrangThaiKiemDuyet,
                    ThoiDiemKetThuc = p.ThoiDiemKetThuc
                })
                .FirstOrDefaultAsync();
        }

        private async Task<AiAssistantReply?> TryAskGeminiAsync(
            string question,
            LiveContextSnapshot ctx,
            List<AiChatHistoryItem>? history)
        {
            var apiKey = _configuration["AiSettings:GeminiApiKey"]?.Trim();
            if (string.IsNullOrWhiteSpace(apiKey))
                return null;

            var configuredModel = _configuration["AiSettings:Model"]?.Trim();
            var modelCandidates = new List<string>();
            if (!string.IsNullOrWhiteSpace(configuredModel))
                modelCandidates.Add(configuredModel);
            foreach (var fallback in new[] { "gemini-flash-lite-latest", "gemini-3-flash-preview", "gemini-flash-latest" })
            {
                if (!modelCandidates.Contains(fallback, StringComparer.OrdinalIgnoreCase))
                    modelCandidates.Add(fallback);
            }

            try
            {
                var systemPrompt = BuildGeminiSystemPrompt(ctx);
                var contents = new List<object>();

                if (history != null)
                {
                    foreach (var turn in history.TakeLast(6))
                    {
                        if (string.IsNullOrWhiteSpace(turn.Text)) continue;
                        contents.Add(new
                        {
                            role = turn.Role == "assistant" ? "model" : "user",
                            parts = new[] { new { text = turn.Text.Trim() } }
                        });
                    }
                }

                contents.Add(new
                {
                    role = "user",
                    parts = new[] { new { text = question } }
                });

                var payload = new
                {
                    systemInstruction = new
                    {
                        parts = new[] { new { text = systemPrompt } }
                    },
                    contents,
                    generationConfig = new
                    {
                        temperature = 0.25,
                        maxOutputTokens = 700
                    }
                };

                using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(18));
                foreach (var model in modelCandidates)
                {
                    var endpoint = $"https://generativelanguage.googleapis.com/v1beta/models/{Uri.EscapeDataString(model)}:generateContent?key={Uri.EscapeDataString(apiKey)}";
                    var response = await _httpClient.PostAsJsonAsync(endpoint, payload, cts.Token);
                    if (!response.IsSuccessStatusCode)
                        continue;

                    using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cts.Token));
                    if (!doc.RootElement.TryGetProperty("candidates", out var candidates) || candidates.GetArrayLength() == 0)
                        continue;

                    if (!candidates[0].TryGetProperty("content", out var content) ||
                        !content.TryGetProperty("parts", out var parts) ||
                        parts.ValueKind != JsonValueKind.Array)
                        continue;

                    string? text = null;
                    foreach (var part in parts.EnumerateArray())
                    {
                        if (part.TryGetProperty("text", out var textElem))
                        {
                            var candidateText = textElem.GetString();
                            if (!string.IsNullOrWhiteSpace(candidateText))
                            {
                                text = candidateText;
                                break;
                            }
                        }
                    }

                    if (string.IsNullOrWhiteSpace(text))
                        continue;

                    return new AiAssistantReply
                    {
                        Answer = text.Trim(),
                        Source = "Gemini + ALMIS",
                        Actions = BuildDefaultActions(ctx),
                        Suggestions = GetDefaultSuggestions(ctx)
                    };
                }

                return null;
            }
            catch
            {
                return null;
            }
        }

        private static string BuildGeminiSystemPrompt(LiveContextSnapshot ctx)
        {
            var sb = new StringBuilder();
            sb.AppendLine("Bạn là Trợ Lý AI chuyên biệt của hệ thống web ALMIS (Hệ thống thông tin quản lý đấu giá thanh lý tài sản và đánh giá tín nhiệm đối tác trong doanh nghiệp).");
            sb.AppendLine();
            sb.AppendLine("NGUYÊN TẮC BẮT BUỘC (KHÔNG ĐƯỢC VI PHẠM):");
            sb.AppendLine("1. GIAO TIẾP TỰ NHIÊN & HỎI GÌ ĐÁP ĐÓ: Trò chuyện thân thiện, tự nhiên bằng tiếng Việt như trợ lý con người thật (biết chào hỏi, hỏi thăm xã giao, cảm ơn, tạm biệt, nối tiếp mạch hội thoại trước). Khi hỏi nghiệp vụ hay dữ liệu trên web, trả lời đúng trọng tâm câu hỏi dựa trên hệ thống ALMIS.");
            sb.AppendLine("2. KHÔNG VƯỢT PHẠM VI KIẾN THỨC WEB ALMIS: Cho phép giao tiếp xã giao thông thường, NHƯNG tuyệt đối KHÔNG trả lời các câu hỏi chuyên môn hay kiến thức ngoài phạm vi trang web (ví dụ: dự báo thời tiết, công thức nấu ăn, thể thao/bóng đá, giải trí, chính trị, y tế, giải bài tập toán/văn/lập trình ngoài ALMIS, chứng khoán, crypto, bói toán).");
            sb.AppendLine("3. KHI NGOÀI PHẠM VI HOẶC QUÁ MƠ HỒ / VƯỢT TẦM HIỂU BIẾT: Không được bịa đặt hay trả lời lan man. Phải trả lời lịch sự theo đúng tinh thần sau: \"Câu hỏi này nằm ngoài phạm vi hỗ trợ của trang web ALMIS hoặc vượt quá tầm hiểu biết của tôi. Bạn hãy mô tả rõ hơn hoặc đổi sang câu hỏi khác liên quan đến hệ thống ALMIS nhé!\"");
            sb.AppendLine();
            sb.AppendLine("KIẾN THỨC NGHIỆP VỤ CHÍNH XÁC CỦA WEB ALMIS:");
            sb.AppendLine("- Tài khoản & Đăng nhập (/Account/Login, /Account/Register, /Account/ForgotPassword, /Account/Profile, /Account/RequestProfileUpdate): Đăng ký có gửi OTP qua Email; tài khoản mới có 5/7 sao Điểm Tín Nhiệm; sửa CCCD/ngân hàng qua Yêu Cầu Cập Nhật Hồ Sơ Định Danh chờ Admin duyệt.");
            sb.AppendLine("- Sảnh Đấu Giá (/Auction): Lọc theo Đang Diễn Ra, Hẹn Giờ (Sắp Diễn Ra), Đã Kết Thúc, danh mục (Xe công vụ, Thiết bị CNTT, Máy móc/Khác) và ô tìm kiếm. Khách chưa đăng nhập chỉ xem được Sảnh Đấu Giá; bấm Vào Phòng Đấu Giá (/Auction/Room/{id}) bắt buộc phải Đăng nhập.");
            sb.AppendLine("- Lập Đề Xuất Thanh Lý (/Auction/Create): Tải ảnh, video, hồ sơ pháp lý (cà vẹt xe, hóa đơn VAT, phiếu kiểm định), chọn ngưỡng tín nhiệm 5-7 sao, giá khởi điểm, bước giá, thời lượng -> gửi Hội đồng thẩm định duyệt.");
            sb.AppendLine("- Hội Đồng Thẩm Định (/Auction/AdminApprovals): Duyệt/từ chối hồ sơ lên sàn, đối soát hợp đồng, biên bản bàn giao & chứng từ khiếu nại (+1 sao hoặc phạt cố định -2 sao bên vi phạm), quản lý phân quyền (USER, MODERATOR, ADMIN).");
            sb.AppendLine("- Phòng Đấu Giá SignalR (/Auction/Room/{id}): Đấu giá thời gian thực qua WebSockets, ẩn danh người đặt dạng An *** Hoàng, Anti-Sniping tự gia hạn +45 giây khi đặt ở 30 giây cuối (tối đa 10 lần), cấm chủ tài sản tự đặt giá phiên của mình, cấm người dẫn đầu tự trả vượt giá mình, hỗ trợ Chat trực tiếp (cần đăng nhập) và Live Camera WebRTC.");
            sb.AppendLine("- Kết thúc, Hợp đồng & Bàn giao (/Auction/Contract/{id}, /Auction/Delivery/{id}, /Auction/MyAuctions): Hết giờ mở khóa thông tin người thắng kèm bảng xếp hạng; xem/in Hợp đồng điện tử, tải bản scan Hợp đồng đã ký, biên bản bàn giao hoặc gửi khiếu nại 2 chiều kèm bằng chứng lên Hội đồng (+1 sao khi hoàn tất hoặc phạt -2 sao bên vi phạm); kích hoạt Đối tác kế cận (Hạng 2) hoặc Đấu giá lại tài sản.");

            if (ctx.User != null)
                sb.AppendLine($"Người dùng hiện tại: {ctx.User.HoVaTen} | Vai trò: {ctx.User.VaiTro} | Điểm tín nhiệm: {ctx.User.DiemTinNhiem}/7 sao | Đề xuất: {ctx.User.ProposalCount} | Đã đặt giá: {ctx.User.BidCount} | Chờ bàn giao: {ctx.User.WonDeliveryCount}.");
            else
                sb.AppendLine("Người dùng hiện tại: Khách (chưa đăng nhập).");

            if (ctx.CurrentRoom != null)
                sb.AppendLine($"Đang xem Phòng #{ctx.CurrentRoom.MaPhien}: \"{ctx.CurrentRoom.TieuDe}\" | Giá hiện tại: {ctx.CurrentRoom.GiaHienTai:N0} VNĐ | Bước giá: {ctx.CurrentRoom.BuocGiaToiThieu:N0} VNĐ | Yêu cầu: {ctx.CurrentRoom.DiemTinNhiemYeuCau}/7 sao | Trạng thái: {ctx.CurrentRoom.TrangThai}.");

            if (ctx.MentionedRoom != null && ctx.MentionedRoom.MaPhien != ctx.CurrentRoom?.MaPhien)
                sb.AppendLine($"Phòng được nhắc tới (#{ctx.MentionedRoom.MaPhien}): \"{ctx.MentionedRoom.TieuDe}\" | Giá hiện tại: {ctx.MentionedRoom.GiaHienTai:N0} VNĐ | Bước giá: {ctx.MentionedRoom.BuocGiaToiThieu:N0} VNĐ | Yêu cầu: {ctx.MentionedRoom.DiemTinNhiemYeuCau}/7 sao | Trạng thái: {ctx.MentionedRoom.TrangThai}.");

            if (ctx.ActiveAuctions.Count > 0)
            {
                sb.AppendLine("Các phiên đang diễn ra:");
                foreach (var a in ctx.ActiveAuctions.Take(8))
                    sb.AppendLine($"- Phòng #{a.MaPhien}: {a.TieuDe} | Giá hiện tại: {a.GiaHienTai:N0} VNĐ | Yêu cầu: {a.DiemTinNhiemYeuCau}/7 sao | Còn: {FormatRemainingTime(a.ThoiDiemKetThuc)}");
            }
            else
            {
                sb.AppendLine("Hiện không có phiên nào đang mở trực tuyến.");
            }

            return sb.ToString();
        }

        private AiAssistantReply BuildLocalAiReply(string question, string norm, LiveContextSnapshot ctx, List<AiChatHistoryItem>? history)
        {
            // 1. Giao tiếp thông thường tự nhiên (chào hỏi, hỏi thăm, cảm ơn, tạm biệt, bối rối...)
            var smallTalk = TryHandleNaturalSmallTalk(norm, ctx);
            if (smallTalk != null)
            {
                return smallTalk;
            }

            // 1b. Giới thiệu năng lực khi người dùng hỏi "bạn làm được gì / bắt đầu từ đâu"
            if (IsGreetingOrGeneralHelp(norm))
            {
                return BuildWelcomeReply(ctx);
            }

            // 2. Hỏi đích danh một phòng (#2, phiên 2...) hoặc hỏi phòng đang mở
            if (ctx.MentionedRoom != null && ContainsAny(norm, "phong", "phien", "tai san", "gia", "ai", "may gio", "con", "xem", "chi tiet", "thong tin"))
            {
                return BuildRoomAdvice(ctx.MentionedRoom, ctx);
            }

            if (ctx.CurrentRoom != null && ContainsAny(norm,
                "phong nay", "phien nay", "tai san nay", "san pham nay", "o day",
                "du diem", "tra bao nhieu", "gia tiep", "nen dat", "co dau duoc khong"))
            {
                return BuildRoomAdvice(ctx.CurrentRoom, ctx);
            }

            // 3. Hỏi chi tiết theo từng tính năng cụ thể ("hỏi gì nói đó")
            if (ContainsAny(norm, "live", "camera", "cam", "webcam", "mic", "phat truc tiep", "livestream", "thay mat"))
            {
                return BuildLiveStreamGuide(ctx);
            }

            if (ContainsAny(norm, "chat", "tro chuyen", "nhan tin", "binh luan"))
            {
                return BuildChatFeatureGuide(ctx);
            }

            if (ContainsAny(norm, "anti sniping", "antisniping", "sniping", "45 giay", "45s", "30 giay", "30s", "gia han"))
            {
                return BuildAntiSnipingReply(ctx);
            }

            if (ContainsAny(norm, "an danh", "dau ten", "che ten", "thong dong", "dim gia", "tu dau gia", "tu nang gia"))
            {
                return BuildAnonymityReply(ctx);
            }

            if (ContainsAny(norm, "buoc gia", "gia toi thieu", "dat bao nhieu", "tra toi thieu", "muc gia hop le"))
            {
                return BuildBidStepReply(ctx);
            }

            if (ContainsAny(norm, "diem cua toi", "tai khoan cua toi", "ho so cua toi", "quyen cua toi", "toi la ai", "diem tin nhiem cua toi", "toi duoc may sao"))
            {
                return BuildMyStatusReply(ctx);
            }

            if (ContainsAny(norm, "cap nhat ho so", "sua thong tin", "doi thong tin", "doi cccd", "doi ngan hang", "doi sdt", "dinh danh"))
            {
                return BuildProfileUpdateGuide(ctx);
            }

            if (ContainsAny(norm, "hen gio", "sap dien ra", "da ket thuc", "loc ", "bo loc", "tim kiem", "sanh dau", "danh muc"))
            {
                return BuildLobbyFilterGuide(ctx);
            }

            // 4. Tìm phiên đang mở khớp từ khóa rõ ràng
            var matchingAuctions = FindMatchingAuctions(norm, ctx.ActiveAuctions);
            if (matchingAuctions.Count > 0 || ContainsAny(norm,
                "dang co phien", "phien nao", "tai san nao", "san pham nao", "dang dien ra",
                "sap het gio", "dau gia gi", "tim tai san", "goi y phien", "co xe nao", "co laptop nao", "co may nao", "co tai san"))
            {
                return BuildActiveAuctionsReply(ctx, matchingAuctions);
            }

            // 5. Điểm tín nhiệm 1-7 sao, bùng kèo, đôn hạng 2
            if (ContainsAny(norm, "tin nhiem", "uy tin", "7 sao", "1-7", "bung keo", "huy keo", "bo thau", "tru diem", "bi khoa", "nang diem", "cong sao", "runner", "hang 2", "don hang 2", "don nguoi"))
            {
                var repReply = BuildReputationGuide(ctx);
                if (ContainsAny(norm, "hang 2", "don hang 2", "don nguoi", "runner"))
                {
                    repReply.Answer += "\n\n• **Cơ chế đôn Hạng 2 (Runner-up)**: Nếu người thắng Hạng 1 bùng kèo/từ chối nhận tài sản, Chủ tài sản hoặc Hội đồng kích hoạt chuyển quyền thắng sang đối tác trả giá cao kế tiếp trong bảng xếp hạng, đồng thời giáng tín nhiệm người vi phạm về **`1/7 ⭐`**.";
                }
                return repReply;
            }

            // 6. Lập đề xuất thanh lý, giấy tờ pháp lý, hội đồng thẩm định
            if (ContainsAny(norm, "lap de xuat", "dang ban", "thanh ly", "tao phien", "ho so cua toi", "myauctions", "giay to", "ca vet", "vat", "hoa don", "kiem dinh", "hoi dong", "tham dinh", "phe duyet", "duyet ho so"))
            {
                return BuildCreateProposalGuide(ctx);
            }

            // 7. Sau khi hết giờ, thanh toán, hợp đồng, bàn giao
            if (ContainsAny(norm, "het gio", "thang cuoc", "nguoi thang", "thanh toan", "chuyen khoan", "hop dong", "phi san", "vi tien", "cod", "ban giao", "nghiem thu", "bien ban", "mo khoa lien he"))
            {
                return BuildPostAuctionAndHandoverGuide(ctx);
            }

            // 8. Cách đấu giá SignalR chung
            if (ContainsAny(norm, "dau gia", "dat gia", "tra gia", "go bua", "signalr", "cach dung", "huong dan", "su dung web", "xem tai san"))
            {
                return BuildBiddingGuide(ctx);
            }

            // 9. Tài khoản, đăng ký, đăng nhập, OTP, quên mật khẩu, phân quyền
            if (ContainsAny(norm, "dang ky", "dang nhap", "otp", "email", "mat khau", "quen mat khau", "quen pass", "phan quyen", "moderator", "admin", "cccd", "tai khoan"))
            {
                return BuildAccountGuide(ctx);
            }

            // 10. Giới thiệu ALMIS & công nghệ
            if (ContainsAny(norm, "almis", "cong nghe", "sql", "mvc", "websocket", "he thong nay", "web nay", "bao mat", "404"))
            {
                return BuildAboutAlmisReply(ctx);
            }

            // 10b. Câu nối tiếp hội thoại tự nhiên dựa vào lịch sử trò chuyện ("chi tiết hơn", "rồi sao nữa", "cụ thể hơn đi"...)
            var followUp = TryHandleContextualFollowUp(norm, ctx, history);
            if (followUp != null)
            {
                return followUp;
            }

            // 11. Ngoài phạm vi hoặc quá mơ hồ / vượt tầm hiểu biết -> Từ chối lịch sự theo đúng yêu cầu
            return BuildOutOfScopeOrUnclearReply(question, ctx, isOutOfScope: false);
        }

        private AiAssistantReply? TryHandleNaturalSmallTalk(string norm, LiveContextSnapshot ctx)
        {
            // Nếu người dùng kết hợp hỏi luôn nghiệp vụ web trong cùng câu ("cảm ơn, cho hỏi bước giá...") thì để tầng nghiệp vụ trả lời
            if (ContainsAny(norm,
                "dau gia", "dau thau", "dat gia", "tra gia", "buoc gia", "phien", "phong",
                "tin nhiem", "uy tin", "de xuat", "thanh ly", "tham dinh", "hoi dong",
                "ban giao", "nghiem thu", "hop dong", "live", "camera", "signalr", "sniping",
                "dang nhap", "dang ky", "otp", "mat khau", "cccd", "phan quyen", "diem cua toi"))
            {
                return null;
            }

            string userCall = ctx.User != null ? $" **{ctx.User.HoVaTen}**" : "";

            // 1. Tạm biệt / Chúc ngủ ngon
            if (ContainsAny(norm, "tam biet", "bye", "goodbye", "hen gap lai", "ngu ngon", "nghi nhe", "thoi nhe"))
            {
                return new AiAssistantReply
                {
                    Answer = $"Chào tạm biệt{userCall}! Khi nào cần tra cứu phiên đấu giá hay hỏi về quy trình trên **ALMIS**, cứ mở khung chat nhắn mình bất cứ lúc nào nhé.",
                    Actions = BuildDefaultActions(ctx),
                    Suggestions = GetDefaultSuggestions(ctx)
                };
            }

            // 2. Cảm ơn / Khen / Xác nhận đã hiểu
            if (ContainsAny(norm, "cam on", "thank", "tuyet voi", "hay qua", "gioi qua", "chuan qua", "tot lam", "de thuong")
                || norm is "ok" or "oke" or "okie" or "okela" or "hieu roi" or "ro roi" or "duoc roi" or "xong roi" or "vang" or "da" or "um" or "uhm" or "u")
            {
                return new AiAssistantReply
                {
                    Answer = $"Không có gì đâu{userCall}! Mình rất vui khi hỗ trợ được bạn. Nếu cần xem phiên nào đang mở hoặc thắc mắc bước nào trên **ALMIS**, cứ hỏi tiếp nhé!",
                    Actions = BuildDefaultActions(ctx),
                    Suggestions = GetDefaultSuggestions(ctx)
                };
            }

            // 3. Hỏi thăm sức khỏe, tên tuổi, trò chuyện với AI
            if (ContainsAny(norm, "khoe khong", "khoe chu", "hom nay sao", "hom nay the nao", "hom nay ban sao",
                "ban ten gi", "ten la gi", "dang lam gi", "co met khong", "vui khong", "buon khong",
                "ban la ai", "may la ai", "la bot a", "la nguoi hay", "ai tao ra"))
            {
                var sb = new StringBuilder();
                sb.AppendLine($"Chào{userCall}! Mình là **Trợ Lý AI của sàn ALMIS** — lúc nào cũng khỏe và túc trực 24/7 ở góc màn hình để trò chuyện và hỗ trợ bạn đây.");
                sb.AppendLine($"Hiện tại trên sàn đang có **{ctx.ActiveAuctions.Count} phiên đấu giá trực tuyến** đang chạy. Bạn muốn trò chuyện tiếp hay cần mình xem giúp phần nào trên web nè?");
                return new AiAssistantReply
                {
                    Answer = sb.ToString().Trim(),
                    Actions = BuildDefaultActions(ctx),
                    Suggestions = GetDefaultSuggestions(ctx)
                };
            }

            // 4. Chào hỏi giao tiếp thông thường
            if (ContainsAny(norm, "xin chao", "chao ban", "chao buoi", "hello", "hey", "co ai khong", "co ai o day", "tro ly oi", "ban oi", "may oi")
                || (norm.Length <= 18 && ContainsAny(norm, "alo", "hi", "chao")))
            {
                return new AiAssistantReply
                {
                    Answer = $"Chào{userCall}! Rất vui được nói chuyện với bạn. Mình ở đây để giải đáp mọi thứ trong hệ thống **ALMIS** (hướng dẫn dùng web, đấu giá SignalR, Live Camera, điểm tín nhiệm, tra cứu phiên...). Hôm nay bạn cần mình giúp gì nào?",
                    Actions = BuildDefaultActions(ctx),
                    Suggestions = GetDefaultSuggestions(ctx)
                };
            }

            // 5. Người mới chưa rành / bối rối cần giúp
            if (ContainsAny(norm, "chua biet dung", "moi dung", "moi vao", "kho qua", "roi qua", "khong hieu", "giup minh", "ho tro minh", "can giup"))
            {
                var sb = new StringBuilder();
                sb.AppendLine($"Đừng lo{userCall}, web **ALMIS** dùng đơn giản lắm, bạn chỉ cần nhớ **3 bước chính**:");
                sb.AppendLine("1. **Xem & Đấu giá**: Vào **Sảnh Đấu Giá** (`/Auction`), đăng nhập tài khoản (có sẵn `5/7 ⭐`), vào phòng và bấm **Gõ Búa Đặt Giá**.");
                sb.AppendLine("2. **Muốn thanh lý tài sản**: Vào **Lập Đề Xuất** (`/Auction/Create`) tải ảnh, video và giấy tờ nguồn gốc lên để Hội đồng duyệt.");
                sb.AppendLine("3. **Sau khi thắng phiên**: Liên hệ trực tiếp theo thông tin mở khóa, ký hợp đồng kinh tế và nộp biên bản bàn giao để tăng sao uy tín.");
                return new AiAssistantReply
                {
                    Answer = sb.ToString().Trim(),
                    Actions = BuildDefaultActions(ctx),
                    Suggestions = GetDefaultSuggestions(ctx)
                };
            }

            return null;
        }

        private AiAssistantReply? TryHandleContextualFollowUp(string norm, LiveContextSnapshot ctx, List<AiChatHistoryItem>? history)
        {
            if (!ContainsAny(norm, "chi tiet hon", "noi ro hon", "cu the hon", "roi sao nua", "tiep theo", "sau do", "cho xem link", "link o dau", "the con"))
                return null;

            var lastBotText = history?
                .LastOrDefault(h => h.Role == "assistant" && !string.IsNullOrWhiteSpace(h.Text))
                ?.Text ?? string.Empty;
            var prevNorm = NormalizeVietnamese(lastBotText);

            if (string.IsNullOrWhiteSpace(prevNorm))
                return null;

            if (ContainsAny(prevNorm, "phong #", "go bua", "live camera", "anti-sniping", "sniping"))
                return BuildPostAuctionAndHandoverGuide(ctx);

            if (ContainsAny(prevNorm, "lap de xuat", "tham dinh"))
                return BuildBiddingGuide(ctx);

            if (ContainsAny(prevNorm, "diem tin nhiem", "runner-up", "bung keo"))
                return BuildPostAuctionAndHandoverGuide(ctx);

            if (ContainsAny(prevNorm, "tai khoan", "dang nhap", "otp"))
                return BuildAccountGuide(ctx);

            return null;
        }

        private AiAssistantReply BuildOutOfScopeOrUnclearReply(string originalQuestion, LiveContextSnapshot ctx, bool isOutOfScope)
        {
            var sb = new StringBuilder();
            if (isOutOfScope)
            {
                sb.AppendLine("Mình vẫn trò chuyện giao tiếp bình thường với bạn được, nhưng câu hỏi này **nằm ngoài phạm vi kiến thức của trang web ALMIS** mất rồi.");
                sb.AppendLine();
                sb.AppendLine("👉 **Bạn hãy mô tả rõ hơn nhu cầu liên quan đến web hoặc đổi sang câu hỏi khác trong phạm vi hệ thống ALMIS nhé!**");
            }
            else
            {
                sb.AppendLine($"Câu *\"{originalQuestion}\"* hiện **vượt quá tầm hiểu biết hoặc mình chưa rõ ý bạn muốn hỏi phần nào trên ALMIS**.");
                sb.AppendLine();
                sb.AppendLine("👉 **Bạn hãy mô tả rõ hơn một chút** (ví dụ: *đấu giá SignalR, Live Camera, điểm tín nhiệm, lập đề xuất, phiên đang mở...*) **hoặc đổi câu hỏi khác nhé!**");
            }

            return new AiAssistantReply
            {
                Answer = sb.ToString().Trim(),
                Source = "ALMIS-AI • Phạm vi Web",
                Actions = BuildDefaultActions(ctx),
                Suggestions = GetDefaultSuggestions(ctx)
            };
        }

        private AiAssistantReply BuildWelcomeReply(LiveContextSnapshot ctx)
        {
            var sb = new StringBuilder();
            if (ctx.User != null)
            {
                sb.AppendLine($"Xin chào **{ctx.User.HoVaTen}**! Tôi là **Trợ Lý AI ALMIS**.");
                sb.AppendLine($"• Trạng thái hiện tại: Vai trò **{ctx.User.VaiTro}** | Điểm tín nhiệm **{ctx.User.DiemTinNhiem}/7 ⭐**.");
            }
            else
            {
                sb.AppendLine("Xin chào! Tôi là **Trợ Lý AI ALMIS** — trợ lý chuyên biệt hướng dẫn sử dụng hệ thống đấu giá thanh lý tài sản doanh nghiệp.");
            }

            sb.AppendLine();
            sb.AppendLine($"Hiện trên sàn đang có **{ctx.ActiveAuctions.Count} phiên đấu giá diễn ra trực tuyến**. Bạn hỏi gì về web tôi đáp đúng phần đó:");
            sb.AppendLine("1. **Tra cứu dữ liệu thật**: *\"Đang có phiên nào mở?\"*, *\"Điểm của tôi bao nhiêu?\"*, *\"Phòng #2 giá sao?\"*.");
            sb.AppendLine("2. **Tính năng phòng đấu giá**: Đặt giá SignalR, Live Camera WebRTC, Anti-Sniping `+45s`, ẩn danh đối tác.");
            sb.AppendLine("3. **Nghiệp vụ & tài khoản**: Đăng ký OTP, lập đề xuất + chứng từ, duyệt hồ sơ, bàn giao & đôn Hạng 2.");

            return new AiAssistantReply
            {
                Answer = sb.ToString().Trim(),
                Actions = BuildDefaultActions(ctx),
                Suggestions = GetDefaultSuggestions(ctx)
            };
        }

        private AiAssistantReply BuildRoomAdvice(AuctionSnapshot room, LiveContextSnapshot ctx)
        {
            var sb = new StringBuilder();
            decimal minNextBid = room.GiaHienTai + room.BuocGiaToiThieu;
            bool isEnded = room.TrangThai != "DANG_DIEN_RA" || room.ThoiDiemKetThuc <= DateTime.UtcNow;

            sb.AppendLine($"**Thông tin Phòng #{room.MaPhien} — {room.TieuDe}:**");
            sb.AppendLine($"• Giá hiện tại: **{room.GiaHienTai:N0} VNĐ** ({room.TongLuotDau} lượt đặt) | Bước giá tối thiểu: **{room.BuocGiaToiThieu:N0} VNĐ**.");
            sb.AppendLine($"• Mức đặt hợp lệ tiếp theo: từ **{minNextBid:N0} VNĐ** trở lên.");
            sb.AppendLine($"• Yêu cầu tín nhiệm: **{room.DiemTinNhiemYeuCau}/7 ⭐** | Thời gian: **{(isEnded ? "Đã hết giờ" : FormatRemainingTime(room.ThoiDiemKetThuc))}**.");

            if (isEnded)
            {
                sb.AppendLine();
                sb.AppendLine("📌 Phiên này **đã kết thúc**. Chủ tài sản và Hội đồng xem được thông tin liên hệ người thắng + bảng xếp hạng để ký hợp đồng hoặc đôn Hạng 2.");
            }
            else if (ctx.User == null)
            {
                sb.AppendLine();
                sb.AppendLine("👉 Bạn chưa đăng nhập — bấm **Đăng Nhập** để vào Phòng Đấu Giá và đặt giá.");
            }
            else if (room.MaNguoiBan == ctx.User.UserId)
            {
                sb.AppendLine();
                sb.AppendLine("👉 Bạn là **Chủ tài sản phiên này**, hệ thống khóa quyền tự đặt giá nhưng bạn có thể bấm **Bật Live Camera** để phát video trực tiếp tài sản cho người mua xem.");
            }
            else if (ctx.User.DiemTinNhiem < room.DiemTinNhiemYeuCau)
            {
                sb.AppendLine();
                sb.AppendLine($"⚠️ Điểm tín nhiệm của bạn là **{ctx.User.DiemTinNhiem}/7 ⭐**, thấp hơn ngưỡng **{room.DiemTinNhiemYeuCau}/7 ⭐** nên chưa đủ điều kiện đặt giá phòng này.");
            }
            else
            {
                sb.AppendLine();
                sb.AppendLine($"✅ Bạn đủ điều kiện (**{ctx.User.DiemTinNhiem}/7 ⭐**). Nhập từ `{minNextBid:N0} VNĐ` và nhấn **Gõ Búa Đặt Giá**.");
            }

            var actions = new List<AiActionLink>();
            if (ctx.User == null)
                actions.Add(new AiActionLink { Label = "Đăng nhập ngay", Url = "/Account/Login" });
            else
                actions.Add(new AiActionLink { Label = $"Mở Phòng #{room.MaPhien}", Url = $"/Auction/Room/{room.MaPhien}" });
            actions.Add(new AiActionLink { Label = "Về Sảnh Đấu Giá", Url = "/Auction" });

            return new AiAssistantReply
            {
                Answer = sb.ToString().Trim(),
                Actions = actions,
                Suggestions = new List<string>
                {
                    "Live Camera trong phòng dùng sao?",
                    "Anti-Sniping +45s hoạt động sao?",
                    "Hết giờ rồi thanh toán thế nào?"
                }
            };
        }

        private AiAssistantReply BuildLiveStreamGuide(LiveContextSnapshot ctx)
        {
            var sb = new StringBuilder();
            sb.AppendLine("**Tính năng Vừa Live Thấy Mặt Vừa Đấu Giá (WebRTC Camera + Mic):**");
            sb.AppendLine("• **Dành cho Chủ tài sản / Người đề xuất**: Khi vào **Phòng Đấu Giá** (`/Auction/Room/{id}`), bấm nút **Bật Live Camera** để phát hình ảnh & giọng nói trực tiếp (giới thiệu tình trạng tài sản, nổ máy kiểm tra...) tới toàn bộ đối tác đang xem phòng.");
            sb.AppendLine("• **Dành cho Đối tác mua**: Chỉ cần đăng nhập vào phòng là tự động thấy khung hình Live trực tiếp ngay bên trên khu vực đặt giá, có thể vừa quan sát vừa bấm **Gõ Búa Đặt Giá** theo thời gian thực.");

            return new AiAssistantReply
            {
                Answer = sb.ToString().Trim(),
                Actions = ctx.CurrentRoom != null
                    ? new List<AiActionLink> { new() { Label = $"Ở lại Phòng #{ctx.CurrentRoom.MaPhien}", Url = $"/Auction/Room/{ctx.CurrentRoom.MaPhien}" } }
                    : BuildDefaultActions(ctx),
                Suggestions = new List<string>
                {
                    "Đang có phiên nào diễn ra?",
                    "Chat trong phòng dùng sao?",
                    "Anti-Sniping +45s là gì?"
                }
            };
        }

        private AiAssistantReply BuildChatFeatureGuide(LiveContextSnapshot ctx)
        {
            var sb = new StringBuilder();
            sb.AppendLine("**Tính năng Trò chuyện trên web ALMIS gồm 2 phần:**");
            sb.AppendLine("1. **Trò chuyện trực tiếp trong Phòng Đấu Giá**: Chỉ người dùng **đã đăng nhập** mới vào được phòng để xem mặt hàng, xem lịch sử trò chuyện và nhắn tin real-time qua SignalR.");
            sb.AppendLine("2. **Trợ Lý AI ALMIS (nút góc dưới bên phải hoặc trang `/Chat`)**: Hỗ trợ tư vấn & hướng dẫn dùng web 24/7 trong phạm vi hệ thống ALMIS.");

            return new AiAssistantReply
            {
                Answer = sb.ToString().Trim(),
                Actions = ctx.User == null
                    ? new List<AiActionLink> { new() { Label = "Đăng nhập để vào phòng", Url = "/Account/Login" }, new() { Label = "Sảnh Đấu Giá", Url = "/Auction" } }
                    : BuildDefaultActions(ctx),
                Suggestions = new List<string>
                {
                    "Live Camera phòng đấu giá dùng sao?",
                    "Đang có phiên nào mở?",
                    "Cách đặt giá SignalR"
                }
            };
        }

        private AiAssistantReply BuildAntiSnipingReply(LiveContextSnapshot ctx)
        {
            var sb = new StringBuilder();
            sb.AppendLine("**Cơ chế Anti-Sniping (Chống cướp giây cuối):**");
            sb.AppendLine("• Khi phiên còn **từ 30 giây trở xuống** (`<= 30s`) mà có đối tác đặt giá hợp lệ, hệ thống tự động gia hạn thêm **+45 giây** và cập nhật đồng hồ đồng bộ tới mọi máy qua **SignalR**.");
            sb.AppendLine("• Cơ chế này giúp các đối tác khác kịp nhìn thấy mức giá mới và phản ứng công bằng, tránh tình trạng canh đúng 1–2 giây cuối mới bấm.");

            return new AiAssistantReply
            {
                Answer = sb.ToString().Trim(),
                Actions = BuildDefaultActions(ctx),
                Suggestions = new List<string>
                {
                    "Bước giá tối thiểu tính thế nào?",
                    "Cơ chế ẩn danh trong phiên là gì?",
                    "Hết giờ rồi thanh toán sao?"
                }
            };
        }

        private AiAssistantReply BuildAnonymityReply(LiveContextSnapshot ctx)
        {
            var sb = new StringBuilder();
            sb.AppendLine("**Cơ chế Ẩn danh & Chống thông đồng / tự nâng giá:**");
            sb.AppendLine("• **Trong lúc đấu giá**: Tên đối tác đặt giá được che một phần (ví dụ `An *** Hoàng`) để các bên tập trung vào giá trị tài sản, hạn chế thông đồng hoặc dìm giá.");
            sb.AppendLine("• **Cấm tự nâng giá**: Tài khoản lập hồ sơ bán tài sản (`Chủ tài sản`) bị khóa nút đặt giá trên chính phiên của mình.");
            sb.AppendLine("• **Khi hết giờ**: Hệ thống mở khóa SĐT/Email người thắng và bảng xếp hạng từ cao xuống thấp cho Chủ tài sản và Hội đồng làm thủ tục ký hợp đồng.");

            return new AiAssistantReply
            {
                Answer = sb.ToString().Trim(),
                Actions = BuildDefaultActions(ctx),
                Suggestions = new List<string>
                {
                    "Anti-Sniping +45s là gì?",
                    "Nếu người thắng bùng kèo thì sao?",
                    "Đang có phiên nào diễn ra?"
                }
            };
        }

        private AiAssistantReply BuildBidStepReply(LiveContextSnapshot ctx)
        {
            var sb = new StringBuilder();
            sb.AppendLine("**Quy tắc tính mức giá đặt hợp lệ (Bước giá tối thiểu):**");
            sb.AppendLine("• Công thức: **`Giá đặt mới >= Giá hiện tại + Bước giá tối thiểu`** của phòng.");

            var room = ctx.MentionedRoom ?? ctx.CurrentRoom;
            if (room != null)
            {
                decimal minNext = room.GiaHienTai + room.BuocGiaToiThieu;
                sb.AppendLine($"• Áp dụng ngay tại **Phòng #{room.MaPhien}**: Giá hiện tại `{room.GiaHienTai:N0} VNĐ` + bước giá `{room.BuocGiaToiThieu:N0} VNĐ` -> cần đặt từ **`{minNext:N0} VNĐ`** trở lên.");
            }
            else
            {
                sb.AppendLine("• Trong phòng đấu giá có sẵn các nút cộng nhanh (`+100K`, `+500K`, `+1 Triệu`, `+5 Triệu`) để bạn chọn mà không cần gõ lại toàn bộ số.");
            }

            return new AiAssistantReply
            {
                Answer = sb.ToString().Trim(),
                Actions = BuildDefaultActions(ctx),
                Suggestions = new List<string>
                {
                    "Anti-Sniping +45s hoạt động sao?",
                    "Đang có phiên nào mở?",
                    "Điểm tín nhiệm 1-7★ là gì?"
                }
            };
        }

        private AiAssistantReply BuildProfileUpdateGuide(LiveContextSnapshot ctx)
        {
            var sb = new StringBuilder();
            sb.AppendLine("**Cách cập nhật thông tin định danh (CCCD, SĐT, Tài khoản ngân hàng):**");
            sb.AppendLine("1. Bấm vào **Hồ Sơ Cá Nhân** (`/Account/Profile`).");
            sb.AppendLine("2. Chọn nút **Yêu Cầu Cập Nhật Hồ Sơ Định Danh** (`/Account/RequestProfileUpdate`).");
            sb.AppendLine("3. Nhập thông tin mới + lý do (kèm ảnh CCCD nếu đổi số CCCD) rồi gửi **Admin đối soát phê duyệt** để đảm bảo minh bạch kiểm toán.");

            return new AiAssistantReply
            {
                Answer = sb.ToString().Trim(),
                Actions = ctx.User == null
                    ? new List<AiActionLink> { new() { Label = "Đăng nhập", Url = "/Account/Login" } }
                    : new List<AiActionLink>
                    {
                        new() { Label = "Hồ Sơ Cá Nhân", Url = "/Account/Profile" },
                        new() { Label = "Yêu Cầu Cập Nhật", Url = "/Account/RequestProfileUpdate" }
                    },
                Suggestions = GetDefaultSuggestions(ctx)
            };
        }

        private AiAssistantReply BuildLobbyFilterGuide(LiveContextSnapshot ctx)
        {
            var sb = new StringBuilder();
            sb.AppendLine("**Cách tìm kiếm & lọc phiên đấu giá trên ALMIS:**");
            sb.AppendLine("• **Menu thanh bên trái**: Bấm nhanh vào **Sảnh Đấu Giá** (tất cả), **Đang Diễn Ra** (mở gõ búa ngay) hoặc **Hẹn Giờ** (phiên sắp mở).");
            sb.AppendLine("• **Trên Sảnh Đấu Giá (`/Auction`)**: Có ô tìm kiếm theo tên tài sản và bộ lọc theo nhóm **Xe công vụ / Vận tải**, **Thiết bị CNTT & Văn phòng**, **Máy móc & Tài sản khác**.");

            return new AiAssistantReply
            {
                Answer = sb.ToString().Trim(),
                Actions = new List<AiActionLink>
                {
                    new() { Label = "Tất cả phiên", Url = "/Auction" },
                    new() { Label = "Đang Diễn Ra", Url = "/Auction?hinhThuc=DANG_DIEN_RA" },
                    new() { Label = "Hẹn Giờ", Url = "/Auction?hinhThuc=SAP_DIEN_RA" }
                },
                Suggestions = GetDefaultSuggestions(ctx)
            };
        }

        private AiAssistantReply BuildActiveAuctionsReply(LiveContextSnapshot ctx, List<AuctionSnapshot> matched)
        {
            var list = matched.Count > 0 ? matched : ctx.ActiveAuctions.Take(5).ToList();
            var actions = new List<AiActionLink>();

            if (list.Count == 0)
            {
                return new AiAssistantReply
                {
                    Answer = "Hiện tại chưa có phiên đấu giá nào đang diễn ra trực tuyến trên sàn. Bạn có thể kiểm tra mục **Hẹn Giờ** ở Sảnh Đấu Giá hoặc tự **Lập Đề Xuất Thanh Lý** tài sản mới!",
                    Actions = new List<AiActionLink>
                    {
                        new() { Label = "Mở Sảnh Đấu Giá", Url = "/Auction" },
                        new() { Label = "Lập Đề Xuất Mới", Url = "/Auction/Create" }
                    },
                    Suggestions = GetDefaultSuggestions(ctx)
                };
            }

            var sb = new StringBuilder();
            sb.AppendLine(matched.Count > 0
                ? $"Tôi tìm thấy **{list.Count} phiên đang diễn ra** phù hợp trên sàn:"
                : $"Hiện có **{ctx.ActiveAuctions.Count} phiên đang mở đấu giá trực tuyến** (xếp theo phiên sắp hết giờ trước):");

            foreach (var a in list.Take(5))
            {
                sb.AppendLine($"• **Phòng #{a.MaPhien} — {a.TieuDe}**");
                sb.AppendLine($"  Giá hiện tại: **{a.GiaHienTai:N0} VNĐ** | Yêu cầu: **{a.DiemTinNhiemYeuCau}/7 ⭐** | Còn: **{FormatRemainingTime(a.ThoiDiemKetThuc)}**");
                actions.Add(new AiActionLink
                {
                    Label = $"Vào Phòng #{a.MaPhien}",
                    Url = $"/Auction/Room/{a.MaPhien}"
                });
            }

            if (ctx.User == null)
            {
                sb.AppendLine();
                sb.AppendLine("🔒 Lưu ý: Bạn cần **Đăng nhập** mới bấm vào xem chi tiết Phòng Đấu Giá và đặt giá được.");
            }
            else
            {
                sb.AppendLine();
                sb.AppendLine($"💡 Điểm tín nhiệm của bạn là **{ctx.User.DiemTinNhiem}/7 ⭐** — tham gia được mọi phiên yêu cầu `<= {ctx.User.DiemTinNhiem}/7 ⭐`.");
            }

            return new AiAssistantReply
            {
                Answer = sb.ToString().Trim(),
                Actions = actions,
                Suggestions = new List<string>
                {
                    "Hướng dẫn cách đặt giá SignalR",
                    "Điểm tín nhiệm 1-7★ là gì?",
                    "Hết giờ rồi làm gì tiếp?"
                }
            };
        }

        private AiAssistantReply BuildMyStatusReply(LiveContextSnapshot ctx)
        {
            if (ctx.User == null)
            {
                return new AiAssistantReply
                {
                    Answer = "Bạn đang truy cập với tư cách **Khách**. Đăng nhập hoặc đăng ký tài khoản mới sẽ được cấp mặc định **5/7 ⭐ Điểm Tín Nhiệm** để tham gia đấu giá và lập đề xuất thanh lý.",
                    Actions = new List<AiActionLink>
                    {
                        new() { Label = "Đăng nhập", Url = "/Account/Login" },
                        new() { Label = "Đăng ký tài khoản", Url = "/Account/Register" }
                    },
                    Suggestions = GetDefaultSuggestions(ctx)
                };
            }

            var sb = new StringBuilder();
            sb.AppendLine("**Thông tin tài khoản của bạn trên ALMIS:**");
            sb.AppendLine($"• Họ tên: **{ctx.User.HoVaTen}** | Vai trò: **{ctx.User.VaiTro}**");
            sb.AppendLine($"• Điểm Tín Nhiệm: **{ctx.User.DiemTinNhiem}/7 ⭐** {(ctx.User.IsBlocked ? "(Đang bị khóa)" : "(Đang hoạt động tốt)")}");
            sb.AppendLine($"• Hồ sơ đề xuất đã lập: **{ctx.User.ProposalCount}** | Tổng lượt đã đặt giá: **{ctx.User.BidCount}**");
            if (ctx.User.WonDeliveryCount > 0)
            {
                sb.AppendLine($"• Bạn đang có **{ctx.User.WonDeliveryCount} phiên thắng cuộc** ở trạng thái chờ bàn giao / nghiệm thu.");
            }

            var actions = new List<AiActionLink>
            {
                new() { Label = "Trang cá nhân", Url = "/Account/Profile" },
                new() { Label = "Hồ sơ tài sản của tôi", Url = "/Auction/MyAuctions" }
            };
            if (ctx.User.VaiTro is "ADMIN" or "MODERATOR")
            {
                actions.Add(new AiActionLink { Label = "Hội Đồng Thẩm Định", Url = "/Auction/AdminApprovals" });
            }

            return new AiAssistantReply
            {
                Answer = sb.ToString().Trim(),
                Actions = actions,
                Suggestions = GetDefaultSuggestions(ctx)
            };
        }

        private AiAssistantReply BuildBiddingGuide(LiveContextSnapshot ctx)
        {
            var sb = new StringBuilder();
            sb.AppendLine("**Hướng dẫn tham gia đấu giá trực tuyến (SignalR) trên ALMIS:**");
            sb.AppendLine("1. **Đăng nhập** tài khoản, vào **Sảnh Đấu Giá** (`/Auction`) hoặc mục **Đang Diễn Ra**, chọn tài sản và bấm **Vào Phòng Đấu Giá**.");
            sb.AppendLine("2. Kiểm tra badge xanh **SignalR Đã Kết Nối**, xem khung **Live Camera** (nếu chủ tài sản đang phát) và mức **Điểm Tín Nhiệm yêu cầu**.");
            sb.AppendLine("3. Nhập số tiền `>= Giá hiện tại + Bước giá tối thiểu` (hoặc dùng nút `+100K`, `+500K`, `+1 Triệu`, `+5 Triệu`) -> bấm **Gõ Búa Đặt Giá**.");
            sb.AppendLine();
            sb.AppendLine("**Cơ chế bảo vệ:** Ẩn danh tên (`An *** Hoàng`), Anti-Sniping `+45 giây` ở 30 giây cuối, và cấm chủ tài sản tự đặt giá phiên mình tạo.");

            return new AiAssistantReply
            {
                Answer = sb.ToString().Trim(),
                Actions = new List<AiActionLink>
                {
                    new() { Label = "Xem Sảnh Đấu Giá", Url = "/Auction" },
                    new() { Label = "Phiên Đang Diễn Ra", Url = "/Auction?hinhThuc=DANG_DIEN_RA" }
                },
                Suggestions = new List<string>
                {
                    "Đang có phiên nào mở?",
                    "Hết giờ rồi thanh toán sao?",
                    "Live Camera phòng đấu giá dùng sao?"
                }
            };
        }

        private AiAssistantReply BuildCreateProposalGuide(LiveContextSnapshot ctx)
        {
            var sb = new StringBuilder();
            sb.AppendLine("**Quy trình Lập Đề Xuất & Thẩm Định Tài Sản Thanh Lý:**");
            sb.AppendLine("1. Mở mục **Lập Đề Xuất** (`/Auction/Create`).");
            sb.AppendLine("2. Nhập tên tài sản, chọn danh mục (`Xe công vụ / Phương tiện`, `CNTT & Văn phòng`, `Máy móc & Tài sản khác`), giá khởi điểm, bước giá và thời lượng phiên.");
            sb.AppendLine("3. Chọn ngưỡng **Điểm Tín Nhiệm yêu cầu (`5★`, `6★` hoặc `7★`)** để sàng lọc đối tác đủ năng lực.");
            sb.AppendLine("4. Tải lên **hình ảnh thực tế, video kiểm tra** và **hồ sơ pháp lý** (cà vẹt xe, hóa đơn VAT, phiếu kiểm định — bắt buộc với tài sản giá trị lớn).");
            sb.AppendLine("5. Bấm gửi: hồ sơ chuyển sang **Hội Đồng Thẩm Định** (`/Auction/AdminApprovals`). Khi được duyệt mới chính thức mở đấu giá trên Sảnh.");

            var actions = new List<AiActionLink>
            {
                new() { Label = "Lập Đề Xuất Ngay", Url = "/Auction/Create" },
                new() { Label = "Hồ Sơ Của Tôi", Url = "/Auction/MyAuctions" }
            };
            if (ctx.User?.VaiTro is "ADMIN" or "MODERATOR")
            {
                actions.Add(new AiActionLink { Label = $"Duyệt Hồ Sơ ({ctx.PendingApprovalCount} chờ)", Url = "/Auction/AdminApprovals" });
            }

            return new AiAssistantReply
            {
                Answer = sb.ToString().Trim(),
                Actions = actions,
                Suggestions = new List<string>
                {
                    "Đấu giá SignalR hoạt động thế nào?",
                    "Hết giờ rồi bàn giao làm sao?",
                    "Điểm tín nhiệm 1-7★ là gì?"
                }
            };
        }

        private AiAssistantReply BuildReputationGuide(LiveContextSnapshot ctx)
        {
            var sb = new StringBuilder();
            sb.AppendLine("**Cơ chế Điểm Tín Nhiệm đối tác (thang `1 – 7 ⭐`):**");
            sb.AppendLine("• **Mặc định ban đầu**: Mỗi tài khoản mới được cấp **`5/7 ⭐`** — đủ tham gia đa số phiên thông thường.");
            sb.AppendLine("• **Cộng điểm (`+1 ⭐`, tối đa `7/7 ⭐`)**: Khi thắng đấu giá, ký hợp đồng chuyển khoản đúng hẹn và được Hội đồng duyệt **Biên bản bàn giao nghiệm thu**.");
            sb.AppendLine("• **Phạt trừ cố định (`-2 ⭐` / lần vi phạm)**: Nếu vi phạm cam kết sau đấu giá (bên thắng bỏ nhận hàng hoặc bên bán giao sai hồ sơ) -> Hội đồng kiểm tra minh chứng, trừ **`-2 ⭐`** (xuống `<= 2 ⭐` hoặc vi phạm 2 lần sẽ tự khóa vào Blacklist).");

            if (ctx.User != null)
            {
                sb.AppendLine();
                sb.AppendLine($"📌 Điểm hiện tại của bạn: **{ctx.User.DiemTinNhiem}/7 ⭐**.");
            }

            return new AiAssistantReply
            {
                Answer = sb.ToString().Trim(),
                Actions = new List<AiActionLink>
                {
                    new() { Label = "Xem Hồ Sơ Cá Nhân", Url = "/Account/Profile" },
                    new() { Label = "Xem Sảnh Đấu Giá", Url = "/Auction" }
                },
                Suggestions = new List<string>
                {
                    "Nếu người thắng bùng kèo thì xử lý sao?",
                    "Đang có phiên nào phù hợp?",
                    "Hướng dẫn bàn giao nghiệm thu"
                }
            };
        }

        private AiAssistantReply BuildPostAuctionAndHandoverGuide(LiveContextSnapshot ctx)
        {
            var sb = new StringBuilder();
            sb.AppendLine("**Quy trình sau khi phiên đấu giá kết thúc (Không phí sàn • Không ví ảo • Không COD):**");
            sb.AppendLine("1. **Mở khóa danh tính & Bảng xếp hạng**: Hết giờ, hệ thống mở khóa SĐT/Email người thắng kèm **Bảng xếp hạng đối tác từ cao xuống thấp** cho Chủ tài sản & Hội đồng.");
            sb.AppendLine("2. **Ký hợp đồng & Thanh toán ngoài hệ thống**: Xem/in **Hợp đồng điện tử** (`/Auction/Contract/{id}`), chuyển khoản ngân hàng B2B và tải bản scan Hợp đồng đã ký tại trang Bàn Giao.");
            sb.AppendLine("3. **Nộp Biên bản Bàn Giao & Khiếu nại (`/Auction/Delivery/{id}`)**: Tải lên biên bản bàn giao có chữ ký hoặc chứng từ khiếu nại 2 chiều để Hội đồng duyệt **`+1 ⭐`** hoặc phạt **`-2 ⭐`** bên vi phạm.");
            sb.AppendLine("4. **Cơ chế Hạng 2 (Runner-up)**: Nếu người thắng Hạng 1 bùng kèo, Chủ tài sản hoặc Hội đồng bấm nút **Chuyển quyền thắng sang Hạng 2**, đồng thời trừ **`-2 ⭐`** người vi phạm.");

            return new AiAssistantReply
            {
                Answer = sb.ToString().Trim(),
                Actions = new List<AiActionLink>
                {
                    new() { Label = "Hồ Sơ Tài Sản Của Tôi", Url = "/Auction/MyAuctions" },
                    new() { Label = "Sảnh Đấu Giá", Url = "/Auction" }
                },
                Suggestions = new List<string>
                {
                    "Điểm tín nhiệm 1-7★ là gì?",
                    "Lập đề xuất thanh lý cần giấy tờ gì?",
                    "Đang có phiên nào diễn ra?"
                }
            };
        }

        private AiAssistantReply BuildAccountGuide(LiveContextSnapshot ctx)
        {
            var sb = new StringBuilder();
            sb.AppendLine("**Quản lý Tài khoản, Xác thực Email OTP & Phân Quyền trên ALMIS:**");
            sb.AppendLine("• **Đăng ký & OTP (`/Account/Register`)**: Nhập thông tin, hệ thống gửi mã OTP qua Email để kích hoạt tài khoản và cấp mặc định **5/7 ⭐**.");
            sb.AppendLine("• **Quên mật khẩu (`/Account/ForgotPassword`)**: Bấm link *Quên mật khẩu?* ngay dưới ô mật khẩu ở màn hình Đăng nhập để nhận liên kết khôi phục qua email.");
            sb.AppendLine("• **Cập nhật thông tin (`/Account/RequestProfileUpdate`)**: Gửi yêu cầu sửa CCCD/ngân hàng để Admin phê duyệt.");
            sb.AppendLine("• **Phân quyền (RBAC)**: Gồm **USER** (Cán bộ lập đề xuất / Đối tác tham gia đấu giá), **MODERATOR** (Hội đồng thẩm định duyệt tài sản & nghiệm thu) và **ADMIN** (Quản trị & phân quyền tại mục **Hội Đồng**).");

            var actions = new List<AiActionLink>();
            if (ctx.User == null)
            {
                actions.Add(new AiActionLink { Label = "Đăng nhập", Url = "/Account/Login" });
                actions.Add(new AiActionLink { Label = "Đăng ký tài khoản", Url = "/Account/Register" });
                actions.Add(new AiActionLink { Label = "Quên mật khẩu", Url = "/Account/ForgotPassword" });
            }
            else
            {
                actions.Add(new AiActionLink { Label = "Trang Cá Nhân", Url = "/Account/Profile" });
                if (ctx.User.VaiTro is "ADMIN" or "MODERATOR")
                    actions.Add(new AiActionLink { Label = "Quản Lý Phân Quyền", Url = "/Auction/AdminApprovals?tab=roles" });
            }

            return new AiAssistantReply
            {
                Answer = sb.ToString().Trim(),
                Actions = actions,
                Suggestions = GetDefaultSuggestions(ctx)
            };
        }

        private AiAssistantReply BuildAboutAlmisReply(LiveContextSnapshot ctx)
        {
            var sb = new StringBuilder();
            sb.AppendLine("**Giới thiệu Hệ thống ALMIS:**");
            sb.AppendLine("ALMIS (*Asset Liquidation & Management Information System*) là hệ thống thông tin quản lý đấu giá thanh lý tài sản và đánh giá tín nhiệm đối tác trong doanh nghiệp.");
            sb.AppendLine("• **Công nghệ**: ASP.NET Core 8.0 MVC, SignalR (WebSockets thời gian thực), WebRTC Live Camera và Entity Framework Core + SQL Server.");
            sb.AppendLine("• **Luồng khép kín**: Lập hồ sơ pháp lý -> Hội đồng thẩm định 2 cấp -> Đấu giá SignalR ẩn danh + Anti-Sniping `+45s` + Live Camera -> Bàn giao nghiệm thu & Điểm Tín Nhiệm `1–7 ⭐`.");

            return new AiAssistantReply
            {
                Answer = sb.ToString().Trim(),
                Actions = BuildDefaultActions(ctx),
                Suggestions = GetDefaultSuggestions(ctx)
            };
        }

        private static List<AiActionLink> BuildDefaultActions(LiveContextSnapshot ctx)
        {
            var actions = new List<AiActionLink>
            {
                new() { Label = "Sảnh Đấu Giá", Url = "/Auction" },
                new() { Label = "Lập Đề Xuất", Url = "/Auction/Create" }
            };
            if (ctx.User == null)
                actions.Add(new AiActionLink { Label = "Đăng nhập / Đăng ký", Url = "/Account/Login" });
            else
                actions.Add(new AiActionLink { Label = "Hồ Sơ Của Tôi", Url = "/Auction/MyAuctions" });
            return actions;
        }

        private static List<string> GetDefaultSuggestions(LiveContextSnapshot ctx)
        {
            var list = new List<string>();
            if (ctx.CurrentRoom != null)
                list.Add("Tư vấn phòng đấu giá này");
            list.Add("Đang có phiên nào đấu giá?");
            list.Add("Live Camera & Anti-Sniping dùng sao?");
            list.Add("Điểm tín nhiệm 1-7★ là gì?");
            list.Add("Hết giờ rồi thanh toán & bàn giao sao?");
            return list;
        }

        private static List<AuctionSnapshot> FindMatchingAuctions(string normalizedQuery, List<AuctionSnapshot> active)
        {
            if (active.Count == 0) return new List<AuctionSnapshot>();

            bool hasSearchCue = ContainsAny(normalizedQuery,
                "tim", "xem", "co", "phien", "phong", "tai san", "san pham", "dau gia", "mua", "ban", "gia");

            var keywords = normalizedQuery
                .Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Select(w => w.Trim(',', '.', '?', '!', ';', ':', '"', '\''))
                .Where(w => w.Length >= 3 && !StopWords.Contains(w))
                .ToList();

            // Từ 2 ký tự đặc thù tên tài sản vẫn chấp nhận nếu đi kèm ngữ cảnh tìm phiên
            if (hasSearchCue)
            {
                var shortAssetTokens = normalizedQuery
                    .Split(' ', StringSplitOptions.RemoveEmptyEntries)
                    .Select(w => w.Trim(',', '.', '?', '!', ';', ':'))
                    .Where(w => w is "xe" or "pc" or "m3" or "m2" or "h150")
                    .ToList();
                keywords.AddRange(shortAssetTokens);
            }

            if (keywords.Count == 0) return new List<AuctionSnapshot>();

            var matched = new List<(AuctionSnapshot Item, int Score)>();
            foreach (var auction in active)
            {
                var target = NormalizeVietnamese($"{auction.TieuDe} {auction.DanhMuc}");
                int hits = 0;
                foreach (var k in keywords.Distinct())
                {
                    if (Regex.IsMatch(target, $@"\b{Regex.Escape(k)}\b"))
                        hits++;
                }

                if (hits > 0 && (hasSearchCue || hits >= 1 && keywords.Any(k => k.Length >= 4 && !AmbiguousGeneralWords.Contains(k))))
                    matched.Add((auction, hits));
            }

            return matched
                .OrderByDescending(m => m.Score)
                .ThenBy(m => m.Item.ThoiDiemKetThuc)
                .Select(m => m.Item)
                .ToList();
        }

        private static bool IsClearlyOutOfWebScope(string norm)
        {
            // Nếu có nhắc rõ từ khóa của hệ thống ALMIS thì không chặn vội
            if (ContainsAny(norm,
                "almis", "dau gia", "dau thau", "phien", "phong", "tin nhiem", "uy tin",
                "de xuat", "thanh ly", "tham dinh", "hoi dong", "signalr", "sniping",
                "ban giao", "nghiem thu", "hang 2", "runner", "cccd", "otp", "dang nhap", "dang ky", "live camera"))
            {
                return false;
            }

            return ContainsAny(norm,
                "thoi tiet", "troi mua", "troi nang", "nhiet do", "du bao",
                "an gi", "nau an", "mon an", "com trua", "quan ngon", "tra sua", "ca phe",
                "bong da", "world cup", "ngoai hang anh", "ty so", "xo so", "lo de",
                "tu vi", "phong thuy", "boi toan", "nguoi yeu", "tinh yeu", "ket hon",
                "chung khoan", "bitcoin", "crypto", "tien ao", "forex", "vang sjc",
                "bai tap", "giai phuong trinh", "tich phan", "dao ham", "lam tho", "viet van", "ke chuyen", "dich tieng",
                "benh tat", "uong thuoc", "dau bung", "dau dau", "kham benh",
                "python", "javascript", "java ", "c++", "react", "html", "css");
        }

        private static bool IsGreetingOrGeneralHelp(string norm)
        {
            if (norm.Length <= 15 && ContainsAny(norm, "alo", "hi", "hello", "hey", "xin chao", "chao", "test", "ok"))
                return true;
            return ContainsAny(norm, "ban la ai", "may la ai", "ban biet gi", "lam duoc gi", "giup toi", "ho tro toi", "menu", "bat dau tu dau");
        }

        private static string FormatRemainingTime(DateTime endUtc)
        {
            var diff = DateTime.SpecifyKind(endUtc, DateTimeKind.Utc) - DateTime.UtcNow;
            if (diff <= TimeSpan.Zero) return "Đã hết giờ";
            if (diff.TotalDays >= 1)
                return $"{(int)diff.TotalDays} ngày {diff.Hours} giờ";
            if (diff.TotalHours >= 1)
                return $"{(int)diff.TotalHours} giờ {diff.Minutes} phút";
            return $"{Math.Max(1, diff.Minutes)} phút";
        }

        private static bool ContainsAny(string normalized, params string[] terms)
        {
            foreach (var term in terms)
            {
                if (normalized.Contains(term, StringComparison.Ordinal))
                    return true;
            }
            return false;
        }

        private static string NormalizeVietnamese(string input)
        {
            if (string.IsNullOrWhiteSpace(input)) return string.Empty;
            var replaced = input.Replace('đ', 'd').Replace('Đ', 'D');
            var formD = replaced.Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder(formD.Length);
            foreach (char ch in formD)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark)
                    sb.Append(ch);
            }
            return Regex.Replace(sb.ToString().Normalize(NormalizationForm.FormC).ToLowerInvariant(), @"\s+", " ").Trim();
        }

        private static readonly HashSet<string> StopWords = new(StringComparer.Ordinal)
        {
            "co", "khong", "nao", "gi", "sao", "nhu", "the", "la", "cua", "cho", "hoi",
            "toi", "minh", "ban", "web", "san", "almis", "ve", "duoc", "vay", "ah", "nhi",
            "hom", "nay", "mai", "bay", "gio", "trong", "ngoai", "nguoi", "chua", "roi",
            "biet", "hieu", "noi", "xem", "tim", "cai", "nay", "kia", "lam", "con", "may", "tinh"
        };

        private static readonly HashSet<string> AmbiguousGeneralWords = new(StringComparer.Ordinal)
        {
            "cong", "nhan", "hang", "ban", "moi", "nha", "van", "phong", "thiet", "trang", "thai"
        };
    }
}
