using System.Net;
using System.Net.Mail;

namespace SanGiaoDichTrungGian.Services
{
    public interface IEmailSenderService
    {
        Task<bool> SendPasswordResetEmailAsync(string toEmail, string toName, string otpCode);
        Task<bool> SendVerificationEmailAsync(string toEmail, string toName, string otpCode);
    }

    public class EmailSenderService : IEmailSenderService
    {
        private readonly IConfiguration _config;
        private readonly ILogger<EmailSenderService> _logger;

        public EmailSenderService(IConfiguration config, ILogger<EmailSenderService> logger)
        {
            _config = config;
            _logger = logger;
        }

        public async Task<bool> SendVerificationEmailAsync(string toEmail, string toName, string otpCode)
        {
            string title = "Kích Hoạt Tài Khoản Hệ Thống ALMIS";
            string description = "Cảm ơn bạn đã đăng ký tài khoản tại Hệ thống Quản lý Đấu giá Thanh lý Tài sản Doanh nghiệp ALMIS. Vui lòng nhập mã OTP 6 số dưới đây để xác thực email và kích hoạt tài khoản của bạn:";
            return await SendEmailInternalAsync(toEmail, toName, otpCode, $"[ALMIS] Mã OTP kích hoạt tài khoản của bạn: {otpCode}", title, description);
        }

        public async Task<bool> SendPasswordResetEmailAsync(string toEmail, string toName, string otpCode)
        {
            string title = "Yêu Cầu Đặt Lại Mật Khẩu";
            string description = "Chúng tôi nhận được yêu cầu đặt lại mật khẩu cho tài khoản liên kết với địa chỉ email này trên hệ thống ALMIS. Vui lòng sử dụng mã OTP dưới đây để tạo mật khẩu mới:";
            return await SendEmailInternalAsync(toEmail, toName, otpCode, $"[ALMIS] Mã xác thực đặt lại mật khẩu của bạn: {otpCode}", title, description);
        }

        private async Task<bool> SendEmailInternalAsync(string toEmail, string toName, string otpCode, string subject, string title, string description)
        {
            var senderEmail = _config["EmailSettings:SenderEmail"] ?? "";
            var senderName = _config["EmailSettings:SenderName"] ?? "Hệ Thống ALMIS - Đấu Giá Thanh Lý Tài Sản";
            var smtpServer = _config["EmailSettings:SmtpServer"] ?? "smtp.gmail.com";
            var smtpPort = int.TryParse(_config["EmailSettings:SmtpPort"], out var p) ? p : 587;
            var appPassword = _config["EmailSettings:AppPassword"] ?? "";

            string body = $@"
<!DOCTYPE html>
<html lang=""vi"">
<head>
    <meta charset=""UTF-8"">
    <title>{title}</title>
</head>
<body style=""margin: 0; padding: 0; background-color: #0b111e; font-family: 'Segoe UI', Tahoma, Geneva, Verdana, sans-serif; color: #e2e8f0;"">
    <table role=""presentation"" border=""0"" cellpadding=""0"" cellspacing=""0"" width=""100%"" style=""background-color: #0b111e; padding: 40px 10px;"">
        <tr>
            <td align=""center"">
                <table role=""presentation"" border=""0"" cellpadding=""0"" cellspacing=""0"" width=""100%"" style=""max-width: 580px; background-color: #111a2e; border: 1px solid #1e293b; border-radius: 16px; overflow: hidden; box-shadow: 0 10px 30px rgba(0,0,0,0.5);"">
                    <!-- Header -->
                    <tr>
                        <td style=""padding: 30px 40px; background: linear-gradient(135deg, #0b111e 0%, #17233f 100%); border-bottom: 2px solid #eab308; text-align: center;"">
                            <h1 style=""margin: 0; font-size: 24px; font-weight: 800; color: #ffffff; letter-spacing: 1px;"">
                                🏢 ALMIS <span style=""color: #eab308; font-size: 16px; font-weight: 600;"">ENTERPRISE AUCTION</span>
                            </h1>
                            <p style=""margin: 5px 0 0; color: #94a3b8; font-size: 13px;"">Hệ thống Thông tin Quản lý Đấu giá Thanh lý Tài sản Doanh nghiệp</p>
                        </td>
                    </tr>
                    <!-- Content -->
                    <tr>
                        <td style=""padding: 36px 40px;"">
                            <h2 style=""margin: 0 0 16px; font-size: 20px; font-weight: 700; color: #f8fafc;"">{title}</h2>
                            <p style=""margin: 0 0 16px; font-size: 15px; line-height: 1.6; color: #cbd5e1;"">
                                Xin chào <strong>{(string.IsNullOrEmpty(toName) ? toEmail : toName)}</strong>,
                            </p>
                            <p style=""margin: 0 0 24px; font-size: 14px; line-height: 1.6; color: #94a3b8;"">
                                {description}
                            </p>
                            
                            <!-- OTP Box -->
                            <div style=""background: #0b111e; border: 2px dashed #eab308; border-radius: 12px; padding: 24px; text-align: center; margin: 24px 0;"">
                                <div style=""font-size: 12px; font-weight: 600; text-transform: uppercase; letter-spacing: 2px; color: #eab308; margin-bottom: 8px;"">MÃ XÁC THỰC BẢO MẬT (OTP)</div>
                                <div style=""font-size: 36px; font-weight: 800; letter-spacing: 8px; color: #ffffff; font-family: Consolas, monospace;"">{otpCode}</div>
                                <div style=""font-size: 12px; color: #64748b; margin-top: 8px;"">Hiệu lực trong vòng 15 phút</div>
                            </div>

                            <p style=""margin: 24px 0 0; font-size: 13px; line-height: 1.6; color: #94a3b8;"">
                                ⚠️ <strong>Lưu ý an toàn:</strong> Tuyệt đối không chia sẻ mã này cho bất kỳ ai. Quản trị viên hệ thống ALMIS không bao giờ yêu cầu bạn cung cấp mã OTP.
                            </p>
                        </td>
                    </tr>
                    <!-- Footer -->
                    <tr>
                        <td style=""padding: 24px 40px; background-color: #0b111e; border-top: 1px solid #1e293b; text-align: center; font-size: 12px; color: #64748b;"">
                            <p style=""margin: 0 0 4px;"">Email được gửi từ máy chủ: <span style=""color: #94a3b8;"">{senderEmail}</span></p>
                            <p style=""margin: 0;"">&copy; {DateTime.UtcNow.Year} ALMIS Enterprise Platform. Đấu giá thanh lý tài sản minh bạch thời gian thực.</p>
                        </td>
                    </tr>
                </table>
            </td>
        </tr>
    </table>
</body>
</html>";

            if (string.IsNullOrWhiteSpace(appPassword))
            {
                _logger.LogWarning($"[EmailSenderService] AppPassword is not configured. Emulated email to {toEmail} with OTP: {otpCode}");
                return false;
            }

            try
            {
                var cleanPassword = appPassword.Replace(" ", "").Trim();
                using var client = new SmtpClient(smtpServer, smtpPort)
                {
                    UseDefaultCredentials = false,
                    Credentials = new NetworkCredential(senderEmail, cleanPassword),
                    EnableSsl = true,
                    DeliveryMethod = SmtpDeliveryMethod.Network,
                    Timeout = 15000
                };

                using var mail = new MailMessage
                {
                    From = new MailAddress(senderEmail, senderName),
                    Subject = subject,
                    Body = body,
                    IsBodyHtml = true
                };

                mail.To.Add(new MailAddress(toEmail));

                await client.SendMailAsync(mail);
                _logger.LogInformation($"[EmailSenderService] Real email successfully sent via SMTP to {toEmail}");
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"[EmailSenderService] Failed to send email via SMTP to {toEmail}: {ex.Message}");
                return false;
            }
        }
    }
}
