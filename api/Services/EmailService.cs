using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.Mail;

namespace LeanPcos.Api.Services;

public record EmailSendResult(bool Sent, string? ErrorDetail);

/// <summary>
/// Sends 6-digit email verification codes via:
/// 1) Brevo HTTPS API (free 300/day, NO custom domain required — just verify 1 Gmail sender!)
/// 2) Resend HTTPS API (free 3,000/mo, requires verified domain to send to arbitrary emails)
/// 3) Standard SMTP (e.g. Gmail App Password)
/// </summary>
public class EmailService(
    IHttpClientFactory httpClientFactory,
    IConfiguration config,
    ILogger<EmailService> logger)
{
    public bool IsDeliveryConfigured()
    {
        var brevoKey = (Environment.GetEnvironmentVariable("BREVO_API_KEY") ?? config["Email:BrevoApiKey"])?.Trim();
        if (!string.IsNullOrWhiteSpace(brevoKey)) return true;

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

        // 1. Brevo REST API (best free zero-domain option on Render — HTTPS port 443!)
        var brevoKey = (Environment.GetEnvironmentVariable("BREVO_API_KEY") ?? config["Email:BrevoApiKey"])?.Trim();
        var fromEmail = (Environment.GetEnvironmentVariable("EMAIL_FROM") ?? config["Email:From"] ?? "").Trim();
        if (!string.IsNullOrWhiteSpace(brevoKey))
        {
            try
            {
                var senderEmail = ExtractEmailAddress(fromEmail);
                if (string.IsNullOrWhiteSpace(senderEmail))
                    return new EmailSendResult(false, "Set EMAIL_FROM in Render to your verified Brevo sender Gmail (e.g., gururajsnaik115@gmail.com).");

                var client = httpClientFactory.CreateClient("email");
                client.DefaultRequestHeaders.Add("api-key", brevoKey);
                var res = await client.PostAsJsonAsync("https://api.brevo.com/v3/smtp/email", new
                {
                    sender = new { name = "BloomCare", email = senderEmail },
                    to = new[] { new { email = toEmail, name = displayName } },
                    subject,
                    htmlContent = html
                });
                if (res.IsSuccessStatusCode) return new EmailSendResult(true, null);

                var errBody = await res.Content.ReadAsStringAsync();
                logger.LogWarning("Brevo failed ({Status}): {Body}", res.StatusCode, errBody);
                var snippet = errBody.Length > 180 ? errBody[..180] : errBody;
                return new EmailSendResult(false, $"Brevo returned {(int)res.StatusCode}: {snippet}");
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Brevo email error");
                return new EmailSendResult(false, $"Brevo error: {ex.Message}");
            }
        }

        // 2. Resend REST API (HTTPS — requires verified domain for arbitrary recipients)
        var resendKey = (Environment.GetEnvironmentVariable("RESEND_API_KEY") ?? config["Email:ResendApiKey"])?.Trim();
        if (!string.IsNullOrWhiteSpace(resendKey))
        {
            try
            {
                var from = string.IsNullOrWhiteSpace(fromEmail) ? "BloomCare <onboarding@resend.dev>" : fromEmail;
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
                    return new EmailSendResult(false, "Resend free sandbox (onboarding@resend.dev) only sends to your own Resend account email until you verify a domain. Use 'Continue with Google', verify a domain in Resend, or add a free BREVO_API_KEY!");
                return new EmailSendResult(false, $"Resend returned {(int)res.StatusCode}: {snippet}");
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Resend email error");
                return new EmailSendResult(false, $"Resend error: {ex.Message}");
            }
        }

        // 3. Fallback: SMTP (e.g. Gmail App Password)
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

        return new EmailSendResult(false, "No BREVO_API_KEY, RESEND_API_KEY, or SMTP settings found. For instant verified access, tap Continue with Google!");
    }

    private static string ExtractEmailAddress(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return "";
        var lt = raw.IndexOf('<');
        var gt = raw.IndexOf('>');
        if (lt >= 0 && gt > lt) return raw[(lt + 1)..gt].Trim();
        return raw.Trim();
    }
}
