using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.Mail;

namespace LeanPcos.Api.Services;

public record EmailSendResult(bool Sent, string? ErrorDetail);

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
        var resendKey = (Environment.GetEnvironmentVariable("RESEND_API_KEY") ?? config["Email:ResendApiKey"])?.Trim();
        if (!string.IsNullOrWhiteSpace(resendKey)) return true;

        var smtpHost = config["Smtp:Host"];
        var smtpUser = config["Smtp:User"];
        var smtpPass = config["Smtp:Password"];
        return !string.IsNullOrWhiteSpace(smtpHost) && !string.IsNullOrWhiteSpace(smtpUser) && !string.IsNullOrWhiteSpace(smtpPass);
    }

    public async Task<EmailSendResult> SendVerificationCodeAsync(string toEmail, string displayName, string code)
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

        // 1. Prefer Resend REST API (HTTPS — never blocked by Render)
        var resendKey = (Environment.GetEnvironmentVariable("RESEND_API_KEY") ?? config["Email:ResendApiKey"])?.Trim();
        if (!string.IsNullOrWhiteSpace(resendKey))
        {
            try
            {
                var from = (Environment.GetEnvironmentVariable("EMAIL_FROM") ?? config["Email:From"] ?? "BloomCare <onboarding@resend.dev>").Trim();
                var client = httpClientFactory.CreateClient("email");
                client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", resendKey);
                var res = await client.PostAsJsonAsync("https://api.resend.com/emails", new
                {
                    from,
                    to = new[] { toEmail },
                    subject,
                    html
                });
                if (res.IsSuccessStatusCode) return new EmailSendResult(true, null);

                var errBody = await res.Content.ReadAsStringAsync();
                logger.LogWarning("Resend failed ({Status}): {Body}", res.StatusCode, errBody);
                var snippet = errBody.Length > 180 ? errBody[..180] : errBody;
                if ((int)res.StatusCode == 403 && errBody.Contains("testing emails", StringComparison.OrdinalIgnoreCase))
                    return new EmailSendResult(false, "Resend free sandbox (onboarding@resend.dev) only sends to your own Resend account email until you verify a domain. Use 'Continue with Google' or verify a domain in Resend!");
                return new EmailSendResult(false, $"Resend returned {(int)res.StatusCode}: {snippet}");
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Resend email error");
                return new EmailSendResult(false, $"Resend error: {ex.Message}");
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
                return new EmailSendResult(true, null);
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "SMTP email error");
                return new EmailSendResult(false, $"SMTP error: {ex.Message}");
            }
        }

        return new EmailSendResult(false, "No RESEND_API_KEY or SMTP settings found on server. For instant verified access, tap Continue with Google!");
    }
}
