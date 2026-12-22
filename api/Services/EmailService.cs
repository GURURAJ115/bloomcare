using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.Mail;

namespace LeanPcos.Api.Services;

/// <summary>
/// Sends 6-digit email verification codes via Resend REST API (free 3,000/mo)
/// OR standard SMTP (e.g. Gmail App Password).
/// </summary>
public class EmailService(
    IHttpClientFactory httpClientFactory,
    IConfiguration config,
    ILogger<EmailService> logger)
{
    public bool IsDeliveryConfigured()
    {
        var resendKey = Environment.GetEnvironmentVariable("RESEND_API_KEY") ?? config["Email:ResendApiKey"];
        if (!string.IsNullOrWhiteSpace(resendKey)) return true;

        var smtpHost = config["Smtp:Host"];
        var smtpUser = config["Smtp:User"];
        var smtpPass = config["Smtp:Password"];
        return !string.IsNullOrWhiteSpace(smtpHost) && !string.IsNullOrWhiteSpace(smtpUser) && !string.IsNullOrWhiteSpace(smtpPass);
    }

    public async Task<bool> SendVerificationCodeAsync(string toEmail, string displayName, string code)
    {
        var subject = $"{code} is your BloomCare verification code";
        var html = $"""
            <div style="font-family:Arial,sans-serif;background:#FFFBF5;padding:24px;border-radius:16px;color:#2F3A34;max-width:460px">
              <h2 style="color:#35604B;margin:0 0 8px">Welcome to BloomCare 🌱</h2>
              <p style="margin:0 0 16px">Hi {WebUtility.HtmlEncode(displayName)}, enter this 6-digit code to verify your email:</p>
              <div style="font-size:32px;font-weight:800;letter-spacing:8px;background:#F1F7F4;color:#35604B;padding:14px 20px;border-radius:12px;text-align:center">{code}</div>
              <p style="font-size:12px;color:#6E7C74;margin-top:16px">This code expires in 15 minutes. If you didn't request this, you can safely ignore it.</p>
            </div>
            """;

        // 1. Prefer Resend REST API (works reliably on Render Free Tier — no blocked SMTP ports!)
        var resendKey = Environment.GetEnvironmentVariable("RESEND_API_KEY") ?? config["Email:ResendApiKey"];
        if (!string.IsNullOrWhiteSpace(resendKey))
        {
            try
            {
                var from = config["Email:From"] ?? "BloomCare <onboarding@resend.dev>";
                var client = httpClientFactory.CreateClient("email");
                client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", resendKey);
                var res = await client.PostAsJsonAsync("https://api.resend.com/emails", new
                {
                    from,
                    to = new[] { toEmail },
                    subject,
                    html
                });
                if (res.IsSuccessStatusCode) return true;
                logger.LogWarning("Resend failed ({Status}): {Body}", res.StatusCode, await res.Content.ReadAsStringAsync());
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Resend email error");
            }
        }

        // 2. Fallback: SMTP (e.g. Gmail App Password)
        var smtpHost = config["Smtp:Host"];
        var smtpUser = config["Smtp:User"];
        var smtpPass = config["Smtp:Password"];
        if (!string.IsNullOrWhiteSpace(smtpHost) && !string.IsNullOrWhiteSpace(smtpUser) && !string.IsNullOrWhiteSpace(smtpPass))
        {
            try
            {
                var port = int.TryParse(config["Smtp:Port"], out var p) ? p : 587;
                using var smtp = new SmtpClient(smtpHost, port)
                {
                    EnableSsl = true,
                    Credentials = new NetworkCredential(smtpUser, smtpPass)
                };
                var mail = new MailMessage(smtpUser, toEmail, subject, html) { IsBodyHtml = true };
                await smtp.SendMailAsync(mail);
                return true;
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "SMTP email error");
            }
        }

        return false;
    }
}
