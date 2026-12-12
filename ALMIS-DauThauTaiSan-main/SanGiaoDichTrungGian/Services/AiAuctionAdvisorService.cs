using Microsoft.EntityFrameworkCore;
using SanGiaoDichTrungGian.Models;

namespace SanGiaoDichTrungGian.Services
{
    public class BidderRiskAnalysisResult
    {
        public int RiskScore { get; set; }
        public string RiskLevel { get; set; } = "AN_TOAN";
        public string RiskLevelBadgeClass => RiskLevel switch
        {
            "AN_TOAN" => "badge bg-success",
            "CAN_CHU_Y" => "badge bg-warning text-dark",
            _ => "badge bg-danger"
        };
        public string Recommendation { get; set; } = string.Empty;
        public List<string> KeyFactors { get; set; } = new();
        public decimal MaxSafeVoucherSuggested { get; set; }
    }

    public class PricingAdviceResult
    {
        public decimal SuggestedStep { get; set; }
        public string StrategyAdvice { get; set; } = string.Empty;
        public int OptimalDurationHours { get; set; }
    }

    public interface IAiAuctionAdvisorService
    {
        Task<BidderRiskAnalysisResult> EvaluateBidderRiskAsync(long maNguoiDung, decimal? requestedAmount = null);
        PricingAdviceResult SuggestAuctionPricing(string danhMuc, decimal giaKhoiDiem);
    }

    public class AiAuctionAdvisorService : IAiAuctionAdvisorService
    {
        private readonly EscrowDbContext _context;

        public AiAuctionAdvisorService(EscrowDbContext context)
        {
            _context = context;
        }

        public async Task<BidderRiskAnalysisResult> EvaluateBidderRiskAsync(long maNguoiDung, decimal? requestedAmount = null)
        {
            var user = await _context.NguoiDungs
                .Include(u => u.TinNhiem)
                .FirstOrDefaultAsync(u => u.MaNguoiDung == maNguoiDung);

            var result = new BidderRiskAnalysisResult();

            if (user == null)
            {
                result.RiskScore = 90;
                result.RiskLevel = "RUI_RO_CAO";
                result.Recommendation = "KhÃ´ng tÃ¬m tháº¥y thÃ´ng tin tÃ i khoáº£n ngÆ°á»i dÃ¹ng!";
                return result;
            }

            var tinNhiem = user.TinNhiem ?? new TinNhiemNguoiDung();
            int riskScore = 15;

            if (tinNhiem.IsBlacklisted || user.IsBlocked)
            {
                result.RiskScore = 100;
                result.RiskLevel = "RUI_RO_CAO";
                result.Recommendation = "NGUY HIá»‚M: TÃ i khoáº£n nÃ y Ä‘ang náº±m trong danh sÃ¡ch Ä‘en hoáº·c bá»‹ khÃ³a. TUYá»†T Äá»I KHÃ”NG Cáº¤P Báº¢O LÃƒNH!";
                result.KeyFactors.Add("TÃ i khoáº£n Ä‘Ã£ bá»‹ cáº¥m hoáº·c vÃ o danh sÃ¡ch Ä‘en vÃ¬ vi pháº¡m");
                return result;
            }

            if (tinNhiem.SoLanBungKeo > 0)
            {
                int penalty = tinNhiem.SoLanBungKeo * 35;
                riskScore += penalty;
                result.KeyFactors.Add($"Tá»«ng bÃ¹ng kÃ¨o {tinNhiem.SoLanBungKeo} láº§n trÆ°á»›c Ä‘Ã¢y (+{penalty} Ä‘iá»ƒm rá»§i ro)");
            }

            if (tinNhiem.SoDonThanhCong >= 5)
            {
                riskScore -= 25;
                result.KeyFactors.Add($"ÄÃ£ hoÃ n thÃ nh xuáº¥t sáº¯c {tinNhiem.SoDonThanhCong} giao dá»‹ch thÃ nh cÃ´ng (-25 Ä‘iá»ƒm rá»§i ro)");
            }
            else if (tinNhiem.SoDonThanhCong >= 1)
            {
                riskScore -= 10;
                result.KeyFactors.Add($"ÄÃ£ cÃ³ {tinNhiem.SoDonThanhCong} giao dá»‹ch giao nháº­n thÃ nh cÃ´ng (-10 Ä‘iá»ƒm rá»§i ro)");
            }
            else
            {
                riskScore += 15;
                result.KeyFactors.Add("ChÆ°a tá»«ng hoÃ n táº¥t Ä‘Æ¡n hÃ ng nÃ o trÃªn sÃ n (+15 Ä‘iá»ƒm rá»§i ro)");
            }

            if (!string.IsNullOrEmpty(user.SoCCCD) && user.SoCCCD.Length == 12)
            {
                riskScore -= 10;
                result.KeyFactors.Add("Äá»‹nh danh CCCD 12 sá»‘ chuáº©n Bá»™ CÃ´ng An (-10 Ä‘iá»ƒm rá»§i ro)");
            }

            var accountAgeDays = (DateTime.UtcNow - user.NgayTao).TotalDays;
            if (accountAgeDays < 1)
            {
                riskScore += 20;
                result.KeyFactors.Add("TÃ i khoáº£n vá»«a táº¡o trong vÃ²ng 24 giá» qua (+20 Ä‘iá»ƒm rá»§i ro)");
            }
            else if (accountAgeDays > 30)
            {
                riskScore -= 5;
                result.KeyFactors.Add("TÃ i khoáº£n hoáº¡t Ä‘á»™ng lÃ¢u nÄƒm trÃªn 30 ngÃ y (-5 Ä‘iá»ƒm rá»§i ro)");
            }

            result.RiskScore = Math.Clamp(riskScore, 5, 99);

            if (result.RiskScore <= 30)
            {
                result.RiskLevel = "AN_TOAN";
                result.MaxSafeVoucherSuggested = 50000000m;
                result.Recommendation = $"AI ÄÃ¡nh giÃ¡: Äá»™ tÃ­n nhiá»‡m cao (Rá»§i ro tháº¥p {result.RiskScore}%). Báº¡n cÃ³ thá»ƒ an tÃ¢m duyá»‡t cáº¥p báº£o lÃ£nh háº¡n má»©c cho ngÆ°á»i mua nÃ y.";
            }
            else if (result.RiskScore <= 60)
            {
                result.RiskLevel = "CAN_CHU_Y";
                result.MaxSafeVoucherSuggested = 15000000m;
                result.Recommendation = $"AI ÄÃ¡nh giÃ¡: Má»©c Ä‘á»™ uy tÃ­n trung bÃ¬nh (Rá»§i ro {result.RiskScore}%). Khuyáº¿n nghá»‹ chá»‰ nÃªn cáº¥p háº¡n má»©c vá»«a pháº£i (dÆ°á»›i 15-20 triá»‡u) vÃ  trao Ä‘á»•i ká»¹ trong khung chat.";
            }
            else
            {
                result.RiskLevel = "RUI_RO_CAO";
                result.MaxSafeVoucherSuggested = 0m;
                result.Recommendation = $"Cáº¢NH BÃO AI: Rá»§i ro cao ({result.RiskScore}% - Nguy cÆ¡ troll bid hoáº·c bÃ¹ng kÃ¨o). KHÃ”NG NÃŠN cáº¥p báº£o lÃ£nh háº¡n má»©c lá»›n trá»« khi ngÆ°á»i mua Ä‘Ã£ liÃªn há»‡ xÃ¡c thá»±c danh tÃ­nh ngoÃ i Ä‘á»i.";
            }

            return result;
        }

        public PricingAdviceResult SuggestAuctionPricing(string danhMuc, decimal giaKhoiDiem)
        {
            var result = new PricingAdviceResult();

            if (giaKhoiDiem < 1000000m)
            {
                result.SuggestedStep = 20000m;
                result.OptimalDurationHours = 24;
                result.StrategyAdvice = "Máº·t hÃ ng giÃ¡ trá»‹ phá»• thÃ´ng: NÃªn Ä‘áº·t bÆ°á»›c giÃ¡ 20.000Ä‘ - 50.000Ä‘ Ä‘á»ƒ kÃ­ch thÃ­ch nhiá»u ngÆ°á»i cÃ¹ng tham gia tráº£ giÃ¡ sÃ´i Ä‘á»™ng.";
            }
            else if (giaKhoiDiem < 10000000m)
            {
                result.SuggestedStep = 100000m;
                result.OptimalDurationHours = 48;
                result.StrategyAdvice = "Máº·t hÃ ng trung cáº¥p: BÆ°á»›c giÃ¡ 100.000Ä‘ - 200.000Ä‘ lÃ  tá»‘i Æ°u, giÃºp sÃ n lá»c nhá»¯ng ngÆ°á»i mua cÃ³ thiá»‡n chÃ­ tháº­t sá»±.";
            }
            else if (giaKhoiDiem < 50000000m)
            {
                result.SuggestedStep = 500000m;
                result.OptimalDurationHours = 72;
                result.StrategyAdvice = "TÃ i sáº£n cÃ´ng nghá»‡ cao hoáº·c xe mÃ¡y: BÆ°á»›c giÃ¡ 500.000Ä‘ - 1.000.000Ä‘ giÃºp chá»‘t phiÃªn nhanh gá»n, trÃ¡nh spam nhiá»u lÆ°á»£t nhá» láº».";
            }
            else
            {
                result.SuggestedStep = 2000000m;
                result.OptimalDurationHours = 120;
                result.StrategyAdvice = "TÃ i sáº£n giÃ¡ trá»‹ lá»›n (trÃªn 50 triá»‡u): Khuyáº¿n nghá»‹ Ä‘á»ƒ thá»i gian tá»« 3 - 5 ngÃ y Ä‘á»ƒ ngÆ°á»i mua tiá»m nÄƒng ká»‹p xin cáº¥p báº£o lÃ£nh háº¡n má»©c vÃ  sáº¯p xáº¿p vá»‘n.";
            }

            return result;
        }
    }
}