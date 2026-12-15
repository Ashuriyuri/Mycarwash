using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Mail;
using System.Threading.Tasks;
using carwash.domain.entities;
using carwash.infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace carwash.infrastructure.Services
{
    public interface IEmailService
    {
        Task<bool> SendEmailAsync(int? companyId, string recipientEmail, string subject, string body, string notificationType, string triggeredBy);
        Task<(bool Success, int SentCount, string? ErrorMessage)> SendBulkEmailAsync(int? companyId, IEnumerable<string> recipientEmails, string subject, string body, string notificationType, string triggeredBy);
    }

    public class EmailService : IEmailService
    {
        private readonly MasterCrmDbContext _context;
        private readonly ILogger<EmailService> _logger;

        public EmailService(MasterCrmDbContext context, ILogger<EmailService> logger)
        {
            _context = context;
            _logger = logger;
        }

        public async Task<bool> SendEmailAsync(
            int? companyId,
            string recipientEmail,
            string subject,
            string body,
            string notificationType,
            string triggeredBy)
        {
            var log = new EmailNotificationLog
            {
                CompanyId = companyId,
                RecipientEmail = recipientEmail,
                Subject = subject,
                Body = body,
                NotificationType = notificationType,
                SentAt = DateTime.UtcNow,
                TriggeredBy = triggeredBy
            };

            try
            {
                // Check tenant-specific SMTP override first (e.g. Tenant 2 only), then fall back to global Smtp:*
                string? tenantPrefix = null;
                if (companyId.HasValue)
                {
                    var comp = await _context.Companies.AsNoTracking().FirstOrDefaultAsync(c => c.CompanyId == companyId.Value);
                    if (comp != null && comp.CompanyCode.Equals("TENANT-002", StringComparison.OrdinalIgnoreCase))
                    {
                        tenantPrefix = "Smtp:Tenant2:";
                    }
                }

                async Task<string?> GetSettingAsync(string suffix)
                {
                    if (tenantPrefix != null)
                    {
                        var ts = await _context.PlatformSettings.FirstOrDefaultAsync(x => x.Key == tenantPrefix + suffix);
                        if (ts != null && !string.IsNullOrWhiteSpace(ts.Value)) return ts.Value.Trim();
                    }
                    var gs = await _context.PlatformSettings.FirstOrDefaultAsync(x => x.Key == "Smtp:" + suffix);
                    return gs?.Value?.Trim();
                }

                var host = await GetSettingAsync("Host") ?? "smtp.example.com";
                var port = int.TryParse(await GetSettingAsync("Port"), out var p) ? p : 587;
                var senderEmail = await GetSettingAsync("SenderEmail") ?? "billing@carwashcrm.com";
                var senderName = await GetSettingAsync("SenderName") ?? "Carwash CRM Team";
                var smtpUser = await GetSettingAsync("Username") ?? senderEmail;
                var smtpPass = await GetSettingAsync("Password") ?? string.Empty;

                // Real SMTP delivery (e.g. smtp.gmail.com:587 with Google App Password)
                if (!string.IsNullOrWhiteSpace(host) && !host.Equals("smtp.example.com", StringComparison.OrdinalIgnoreCase))
                {
                    using var client = new SmtpClient(host, port)
                    {
                        EnableSsl = true,
                        DeliveryMethod = SmtpDeliveryMethod.Network,
                        UseDefaultCredentials = false,
                        Timeout = 15000
                    };
                    if (!string.IsNullOrWhiteSpace(smtpUser) && !string.IsNullOrWhiteSpace(smtpPass))
                    {
                        client.Credentials = new NetworkCredential(smtpUser, smtpPass);
                    }
                    using var mail = new MailMessage
                    {
                        From = new MailAddress(senderEmail, senderName),
                        Subject = subject,
                        Body = body,
                        IsBodyHtml = false
                    };
                    mail.To.Add(recipientEmail);
                    await client.SendMailAsync(mail);
                    log.Status = "Sent";
                }
                else
                {
                    // Simulated / test SMTP environment - safely logged
                    _logger.LogInformation("Simulated Email Sent to {Recipient}: {Subject}", recipientEmail, subject);
                    log.Status = "Simulated";
                    log.ErrorMessage = "SMTP is still set to smtp.example.com. Configure real SMTP (e.g. smtp.gmail.com + App Password) in Super Admin > Settings.";
                }

                _context.EmailNotificationLogs.Add(log);
                await _context.SaveChangesAsync();
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to send email to {Recipient}", recipientEmail);
                log.Status = "Failed";
                log.ErrorMessage = ex.Message;
                _context.EmailNotificationLogs.Add(log);
                await _context.SaveChangesAsync();
                return false;
            }
        }

        public async Task<(bool Success, int SentCount, string? ErrorMessage)> SendBulkEmailAsync(
            int? companyId,
            IEnumerable<string> recipientEmails,
            string subject,
            string body,
            string notificationType,
            string triggeredBy)
        {
            var recipients = recipientEmails
                .Where(e => !string.IsNullOrWhiteSpace(e) && e.Contains("@"))
                .Select(e => e.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (recipients.Count == 0)
            {
                return (false, 0, "No valid recipient email addresses.");
            }

            try
            {
                string? tenantPrefix = null;
                if (companyId.HasValue)
                {
                    var comp = await _context.Companies.AsNoTracking().FirstOrDefaultAsync(c => c.CompanyId == companyId.Value);
                    if (comp != null && comp.CompanyCode.Equals("TENANT-002", StringComparison.OrdinalIgnoreCase))
                    {
                        tenantPrefix = "Smtp:Tenant2:";
                    }
                }

                async Task<string?> GetSettingAsync(string suffix)
                {
                    if (tenantPrefix != null)
                    {
                        var ts = await _context.PlatformSettings.FirstOrDefaultAsync(x => x.Key == tenantPrefix + suffix);
                        if (ts != null && !string.IsNullOrWhiteSpace(ts.Value)) return ts.Value.Trim();
                    }
                    var gs = await _context.PlatformSettings.FirstOrDefaultAsync(x => x.Key == "Smtp:" + suffix);
                    return gs?.Value?.Trim();
                }

                var host = await GetSettingAsync("Host") ?? "smtp.example.com";
                var port = int.TryParse(await GetSettingAsync("Port"), out var p) ? p : 587;
                var senderEmail = await GetSettingAsync("SenderEmail") ?? "billing@carwashcrm.com";
                var senderName = await GetSettingAsync("SenderName") ?? "Carwash CRM Team";
                var smtpUser = await GetSettingAsync("Username") ?? senderEmail;
                var smtpPass = await GetSettingAsync("Password") ?? string.Empty;

                string status = "Simulated";
                string? errMsg = "SMTP is still set to smtp.example.com.";

                if (!string.IsNullOrWhiteSpace(host) && !host.Equals("smtp.example.com", StringComparison.OrdinalIgnoreCase))
                {
                    using var client = new SmtpClient(host, port)
                    {
                        EnableSsl = true,
                        DeliveryMethod = SmtpDeliveryMethod.Network,
                        UseDefaultCredentials = false,
                        Timeout = 20000
                    };
                    if (!string.IsNullOrWhiteSpace(smtpUser) && !string.IsNullOrWhiteSpace(smtpPass))
                    {
                        client.Credentials = new NetworkCredential(smtpUser, smtpPass);
                    }

                    // Send in a single fast BCC batch (max 50 per SMTP envelope) so 1-100 emails complete in ~2 seconds
                    const int batchSize = 50;
                    for (int i = 0; i < recipients.Count; i += batchSize)
                    {
                        var batch = recipients.Skip(i).Take(batchSize).ToList();
                        using var mail = new MailMessage
                        {
                            From = new MailAddress(senderEmail, senderName),
                            Subject = subject,
                            Body = body,
                            IsBodyHtml = false
                        };
                        mail.To.Add(senderEmail);
                        foreach (var r in batch)
                        {
                            mail.Bcc.Add(r);
                        }
                        await client.SendMailAsync(mail);
                    }

                    status = "Sent";
                    errMsg = null;
                }

                var now = DateTime.UtcNow;
                foreach (var r in recipients)
                {
                    _context.EmailNotificationLogs.Add(new EmailNotificationLog
                    {
                        CompanyId = companyId,
                        RecipientEmail = r,
                        Subject = subject,
                        Body = body,
                        NotificationType = notificationType,
                        Status = status,
                        ErrorMessage = errMsg,
                        SentAt = now,
                        TriggeredBy = triggeredBy
                    });
                }
                await _context.SaveChangesAsync();
                return (true, recipients.Count, status == "Simulated" ? errMsg : null);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Bulk email send failed for {Count} recipients", recipients.Count);
                return (false, 0, ex.Message);
            }
        }
    }
}
