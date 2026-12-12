using Microsoft.EntityFrameworkCore;
using SanGiaoDichTrungGian.Models;
using System.Net;

namespace SanGiaoDichTrungGian.Middleware
{
    public class IpSecurityMiddleware
    {
        private readonly RequestDelegate _next;
        private readonly ILogger<IpSecurityMiddleware> _logger;

        // Danh sách các dải IP hoặc mẫu IP giả mạo / Datacenter / Tor / Proxy đen
        private static readonly HashSet<string> BlacklistedIps = new(StringComparer.OrdinalIgnoreCase)
        {
            "185.220.101.5", // Known Tor Exit Node
            "185.220.101.7",
            "45.154.255.88", // Known Datacenter Proxy
            "194.26.29.112", // Suspicious VPN Gateway
            "103.149.162.195", // Blacklisted VPN
        };

        public IpSecurityMiddleware(RequestDelegate next, ILogger<IpSecurityMiddleware> logger)
        {
            _next = next;
            _logger = logger;
        }

        public async Task InvokeAsync(HttpContext context, IServiceProvider serviceProvider)
        {
            var path = context.Request.Path.Value?.ToLower() ?? string.Empty;

            // Bỏ qua static files và chính trang cảnh báo để tránh vòng lặp chuyển hướng
            if (path.StartsWith("/security/blockedip") ||
                path.StartsWith("/security/togglefakeiptest") ||
                path.StartsWith("/lib") ||
                path.StartsWith("/css") ||
                path.StartsWith("/js") ||
                path.EndsWith(".ico") ||
                path.EndsWith(".png") ||
                path.EndsWith(".jpg"))
            {
                await _next(context);
                return;
            }

            // 1. Thu thập thông tin IP và Headers
            string clientIp = GetClientIp(context);
            bool isFakeIpDetected = false;
            string detectionReason = string.Empty;

            // 2. Kiểm tra chế độ Giả lập Test Fake IP / VPN (Dành cho việc chấm điểm / Demo phòng vệ)
            if (context.Request.Query.ContainsKey("test_vpn") || 
                context.Request.Query.ContainsKey("fake_ip") ||
                context.Request.Cookies.ContainsKey("SIMULATE_FAKE_IP_VPN") ||
                context.Request.Headers.ContainsKey("X-Simulate-VPN"))
            {
                isFakeIpDetected = true;
                detectionReason = "Phát hiện Proxy/VPN ẩn danh (Kích hoạt chế độ kiểm thử an ninh mạng Test-VPN)";
            }

            // 3. Kiểm tra các header dấu hiệu Proxy / Tunnel / Fake IP
            if (!isFakeIpDetected)
            {
                if (context.Request.Headers.ContainsKey("Via"))
                {
                    isFakeIpDetected = true;
                    detectionReason = $"Phát hiện giao thức ủy quyền HTTP Proxy qua Header 'Via': {context.Request.Headers["Via"]}";
                }
                else if (context.Request.Headers.ContainsKey("X-ProxyUser-Ip"))
                {
                    isFakeIpDetected = true;
                    detectionReason = "Phát hiện giả mạo thông tin client qua Header 'X-ProxyUser-Ip'";
                }
                else if (BlacklistedIps.Contains(clientIp))
                {
                    isFakeIpDetected = true;
                    detectionReason = $"Địa chỉ IP {clientIp} nằm trong danh sách đen máy chủ Proxy/Tor/VPN độc hại";
                }
                else if (context.Request.Headers.TryGetValue("X-Forwarded-For", out var forwardedFor))
                {
                    var hops = forwardedFor.ToString().Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                    if (hops.Length > 2)
                    {
                        isFakeIpDetected = true;
                        detectionReason = $"Phát hiện chuỗi chuyển tiếp đa tầng khả nghi ({hops.Length} hops proxy chain)";
                    }
                }
            }

            // 4. Xử lý khi phát hiện vi phạm: Chặn truy cập & Ghi log kiểm toán
            if (isFakeIpDetected)
            {
                _logger.LogWarning("AN NINH MẠNG: Đã chặn kết nối từ Fake IP / Proxy / VPN: {IP}. Lý do: {Reason}", clientIp, detectionReason);

                // Ghi log vào cơ sở dữ liệu NhatKyHeThong
                try
                {
                    using var scope = serviceProvider.CreateScope();
                    var db = scope.ServiceProvider.GetRequiredService<EscrowDbContext>();
                    db.NhatKyHeThongs.Add(new NhatKyHeThong
                    {
                        HanhDong = "CHAN_FAKE_IP_VPN",
                        DoiTuongTacDong = "SECURITY_GATEWAY",
                        DiaChiIP = clientIp,
                        DuLieuCu = $"URL: {path} | Lý do: {detectionReason}",
                        ThoiGianGhi = DateTime.UtcNow
                    });
                    await db.SaveChangesAsync();
                }
                catch
                {
                    // Tránh crash nếu DB bận
                }

                // Nếu là AJAX/Fetch request
                if (context.Request.Headers["X-Requested-With"] == "XMLHttpRequest" ||
                    context.Request.Headers.Accept.ToString().Contains("application/json"))
                {
                    context.Response.StatusCode = (int)HttpStatusCode.Forbidden;
                    context.Response.ContentType = "application/json; charset=utf-8";
                    await context.Response.WriteAsJsonAsync(new
                    {
                        success = false,
                        error = "ACCESS_DENIED_FAKE_IP",
                        message = "Truy cập bị từ chối! Phát hiện địa chỉ mạng giả mạo (Fake IP / Proxy / VPN).",
                        detectedIp = clientIp,
                        reason = detectionReason
                    });
                    return;
                }

                // Nếu là trình duyệt thông thường -> Chuyển hướng tới trang thông báo cấm truy cập
                var blockedUrl = $"/Security/BlockedIp?ip={Uri.EscapeDataString(clientIp)}&reason={Uri.EscapeDataString(detectionReason)}";
                context.Response.Redirect(blockedUrl);
                return;
            }

            await _next(context);
        }

        private static string GetClientIp(HttpContext context)
        {
            if (context.Request.Headers.TryGetValue("CF-Connecting-IP", out var cfIp) && !string.IsNullOrWhiteSpace(cfIp))
                return cfIp.ToString();

            if (context.Request.Headers.TryGetValue("X-Real-IP", out var realIp) && !string.IsNullOrWhiteSpace(realIp))
                return realIp.ToString();

            if (context.Request.Headers.TryGetValue("X-Forwarded-For", out var forwardedFor) && !string.IsNullOrWhiteSpace(forwardedFor))
            {
                var ips = forwardedFor.ToString().Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                if (ips.Length > 0) return ips[0];
            }

            return context.Connection.RemoteIpAddress?.ToString() ?? "127.0.0.1";
        }
    }
}
