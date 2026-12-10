using Microsoft.AspNetCore.Mvc;

namespace SanGiaoDichTrungGian.Controllers
{
    public class SecurityController : Controller
    {
        // Trang hiển thị thông báo Chặn kết nối Fake IP / Proxy / VPN
        public IActionResult BlockedIp(string? ip, string? reason)
        {
            ViewBag.BlockedIp = ip ?? "Ẩn danh / Không xác định";
            ViewBag.Reason = reason ?? "Phát hiện địa chỉ mạng không hợp lệ hoặc sử dụng dịch vụ trung gian ẩn danh (Proxy/VPN)";
            ViewBag.Timestamp = DateTime.Now.ToString("dd/MM/yyyy HH:mm:ss");
            ViewBag.IsSimulated = Request.Cookies.ContainsKey("SIMULATE_FAKE_IP_VPN");
            return View();
        }

        // Bật / Tắt giả lập VPN/Proxy để người dùng và Hội đồng phản biện kiểm thử tính năng phòng thủ
        [HttpPost]
        public IActionResult ToggleFakeIpTest(bool enable)
        {
            if (enable)
            {
                Response.Cookies.Append("SIMULATE_FAKE_IP_VPN", "1", new CookieOptions
                {
                    Expires = DateTimeOffset.UtcNow.AddMinutes(30),
                    HttpOnly = true
                });
                return RedirectToAction("Index", "Home");
            }
            else
            {
                Response.Cookies.Delete("SIMULATE_FAKE_IP_VPN");
                return RedirectToAction("Index", "Home");
            }
        }
    }
}
