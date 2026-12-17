using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SanGiaoDichTrungGian.Services;
using System.Security.Claims;

namespace SanGiaoDichTrungGian.Controllers
{
    public class AskAiRequest
    {
        public string? Question { get; set; }
        public string? CurrentPath { get; set; }
        public List<AiChatHistoryItem>? History { get; set; }
    }

    [Authorize]
    public class ChatController : Controller
    {
        private readonly IAlmisAiAssistantService _aiAssistant;

        public ChatController(IAlmisAiAssistantService aiAssistant)
        {
            _aiAssistant = aiAssistant;
        }

        // GET: /Chat (Trang Trợ Lý AI ALMIS toàn màn hình)
        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var welcome = await _aiAssistant.AskAsync(string.Empty, GetCurrentUserId(), "/Chat");
            return View(welcome);
        }

        // POST: /Chat/AskAi (API trả lời tư vấn & hướng dẫn sử dụng sàn ALMIS)
        [HttpPost]
        public async Task<IActionResult> AskAi([FromBody] AskAiRequest? request)
        {
            var reply = await _aiAssistant.AskAsync(
                request?.Question ?? string.Empty,
                GetCurrentUserId(),
                request?.CurrentPath,
                request?.History);

            return Json(reply);
        }

        private long? GetCurrentUserId()
        {
            var claim = User?.FindFirst(ClaimTypes.NameIdentifier);
            if (claim != null && long.TryParse(claim.Value, out long id) && id > 0)
            {
                return id;
            }
            return null;
        }
    }
}
