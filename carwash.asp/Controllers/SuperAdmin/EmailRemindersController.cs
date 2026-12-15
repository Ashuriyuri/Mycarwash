using carwash.asp.Controllers.Auth;
using System;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using carwash.asp.DTOs.SuperAdmin;
using carwash.infrastructure.Data;
using carwash.infrastructure.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace carwash.asp.Controllers.SuperAdmin
{
    [ApiController]
    [Route("api/superadmin/emails")]
    [Authorize(Roles = AuthController.SuperAdminRoleName)]
    [Tags("Super Admin - Email Notifications")]
    public class EmailRemindersController : ControllerBase
    {
        private readonly MasterCrmDbContext _context;
        private readonly IEmailService _emailService;
        private readonly IAuditService _auditService;

        public EmailRemindersController(
            MasterCrmDbContext context,
            IEmailService emailService,
            IAuditService auditService)
        {
            _context = context;
            _emailService = emailService;
            _auditService = auditService;
        }

        private string GetUserId() => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "SuperAdmin";
        private string GetUserEmail() => User.FindFirstValue(ClaimTypes.Email) ?? "SuperAdmin";
        private string GetClientIp() => HttpContext.Connection.RemoteIpAddress?.ToString() ?? "Unknown";

        [HttpGet("history")]
        public async Task<IActionResult> GetEmailHistory([FromQuery] int count = 200)
        {
            var companies = await _context.Companies
                .AsNoTracking()
                .ToDictionaryAsync(c => c.CompanyId);

            var logs = await _context.EmailNotificationLogs
                .AsNoTracking()
                .Where(x => x.NotificationType != "CustomerOutreach")
                .OrderByDescending(x => x.SentAt)
                .Take(Math.Clamp(count, 1, 500))
                .ToListAsync();

            var result = logs.Select(l =>
            {
                companies.TryGetValue(l.CompanyId ?? 0, out var comp);
                bool isIncoming = l.TriggeredBy == "TenantAdmin" || l.NotificationType == "TenantInquiry";
                string senderEmail = isIncoming
                    ? (comp?.BusinessEmail ?? "tenant@carwashcrm.com")
                    : (string.IsNullOrWhiteSpace(l.TriggeredBy) || l.TriggeredBy == "AutomatedBatch"
                        ? "billing@carwashcrm.com"
                        : l.TriggeredBy);
                string recipientEmail = isIncoming ? "superadmin@carwash.com" : l.RecipientEmail;

                return new
                {
                    id = l.Id,
                    companyId = l.CompanyId,
                    companyName = comp?.CompanyName ?? "Platform / System",
                    companyCode = comp?.CompanyCode ?? "",
                    direction = isIncoming ? "Incoming" : "Outgoing",
                    senderEmail,
                    recipientEmail,
                    subject = l.Subject,
                    body = l.Body,
                    notificationType = l.NotificationType,
                    status = l.Status,
                    isRead = !isIncoming || l.Status == "Read",
                    sentAt = l.SentAt,
                    triggeredBy = l.TriggeredBy,
                    errorMessage = l.ErrorMessage
                };
            });

            return Ok(result);
        }

        [HttpPut("{id}/read")]
        public async Task<IActionResult> MarkEmailRead(int id, [FromBody] MarkEmailReadDto? dto)
        {
            var log = await _context.EmailNotificationLogs.FindAsync(id);
            if (log == null) return NotFound(new { message = "Email log not found." });

            bool markRead = dto?.IsRead ?? true;
            if (log.TriggeredBy == "TenantAdmin" || log.NotificationType == "TenantInquiry")
            {
                log.Status = markRead ? "Read" : "Delivered";
                await _context.SaveChangesAsync();
            }

            return Ok(new { success = true, status = log.Status, isRead = markRead });
        }

        [HttpPost("send")]
        public async Task<IActionResult> SendSuperAdminEmail([FromBody] SuperAdminSendEmailDto request)
        {
            if (string.IsNullOrWhiteSpace(request.Subject) || string.IsNullOrWhiteSpace(request.Body))
            {
                return BadRequest(new { message = "Subject and email body are required." });
            }

            string subject = request.Subject.Trim();
            string body = request.Body.Trim();

            if (request.BroadcastAllActive)
            {
                string template = string.IsNullOrWhiteSpace(request.EmailTemplate) ? "BroadcastNotice" : request.EmailTemplate;
                var activeCompanies = await _context.Companies
                    .Where(c => c.IsActive && !string.IsNullOrWhiteSpace(c.BusinessEmail))
                    .ToListAsync();

                int sentCount = 0;
                foreach (var c in activeCompanies)
                {
                    var ok = await _emailService.SendEmailAsync(
                        c.CompanyId,
                        c.BusinessEmail!,
                        subject,
                        body,
                        template,
                        GetUserEmail());
                    if (ok) sentCount++;
                }

                await _auditService.LogActionAsync(
                    GetUserId(),
                    GetUserEmail(),
                    "Broadcast Email Dispatched",
                    "Companies/Active",
                    "Success",
                    $"Dispatched broadcast email '{subject}' to {sentCount} active tenant(s)",
                    GetClientIp());

                return Ok(new { success = true, sentCount, message = $"Broadcast dispatched to {sentCount} active tenant(s)." });
            }

            if (!request.CompanyId.HasValue || request.CompanyId.Value <= 0)
            {
                return BadRequest(new { message = "Please select a target tenant or choose Broadcast to All Active Tenants." });
            }

            var company = await _context.Companies.FindAsync(request.CompanyId.Value);
            if (company == null) return NotFound(new { message = "Tenant company not found." });

            string recipient = !string.IsNullOrWhiteSpace(request.RecipientEmail)
                ? request.RecipientEmail.Trim()
                : (company.BusinessEmail ?? "");
            if (string.IsNullOrWhiteSpace(recipient))
            {
                return BadRequest(new { message = "Recipient email is required." });
            }

            string singleTemplate = string.IsNullOrWhiteSpace(request.EmailTemplate) ? "CustomNotice" : request.EmailTemplate;
            var sent = await _emailService.SendEmailAsync(
                company.CompanyId,
                recipient,
                subject,
                body,
                singleTemplate,
                GetUserEmail());

            await _auditService.LogActionAsync(
                GetUserId(),
                GetUserEmail(),
                "Tenant Email Dispatched",
                $"Companies/{company.CompanyId}",
                sent ? "Success" : "Failed",
                $"Dispatched email '{subject}' to {recipient}",
                GetClientIp());

            if (!sent)
            {
                return StatusCode(500, new { message = "Failed to deliver email. Check email notification logs for details." });
            }

            return Ok(new { success = true, message = $"Email dispatched to {recipient}." });
        }

        [HttpPost("send-reminder")]
        public async Task<IActionResult> SendManualReminder([FromBody] SendEmailReminderRequestDto request)
        {
            var company = await _context.Companies.FindAsync(request.CompanyId);
            if (company == null) return NotFound(new { message = "Company not found." });

            if (string.IsNullOrWhiteSpace(company.BusinessEmail))
            {
                return BadRequest(new { message = "Company does not have a registered business email." });
            }

            var sub = await _context.TenantSubscriptions
                .Include(s => s.SubscriptionPlan)
                .Where(s => s.CompanyId == company.CompanyId)
                .OrderByDescending(s => s.CreatedAt)
                .FirstOrDefaultAsync();

            var planName = sub?.SubscriptionPlan?.Name ?? "Carwash CRM Subscription";
            var amount = sub?.Amount ?? 0m;
            var dueDate = sub?.NextBillingDate.ToString("yyyy-MM-dd") ?? "Upon receipt";
            var status = sub?.PaymentStatus ?? "Due";

            var body = $@"Dear {company.CompanyName},

This is a friendly reminder that your Carwash CRM subscription payment is approaching its due date.

Company: {company.CompanyName}
Subscription Plan: {planName}
Amount Due: ${amount:F2}
Due Date: {dueDate}
Payment Status: {status}

{request.CustomMessage}

Please settle your subscription payment to continue enjoying your subscription features.

Thank you,
Carwash CRM Super Admin Team";

            var sent = await _emailService.SendEmailAsync(
                company.CompanyId,
                company.BusinessEmail,
                request.Subject,
                body,
                "ManualReminder",
                GetUserEmail());

            await _auditService.LogActionAsync(
                GetUserId(),
                GetUserEmail(),
                "Email Reminder Sent",
                $"Companies/{company.CompanyId}",
                sent ? "Success" : "Failed",
                $"Sent reminder to {company.BusinessEmail} for {company.CompanyName}",
                GetClientIp());

            if (!sent)
            {
                return StatusCode(500, new { message = "Failed to deliver email. Check system email logs for details." });
            }

            return Ok(new { message = $"Reminder successfully dispatched to {company.BusinessEmail}." });
        }

        [HttpPost("trigger-reminders")]
        public async Task<IActionResult> TriggerBatchReminders()
        {
            var now = DateTime.UtcNow;

            // Find all active subscriptions with pending or overdue payments
            var unpaidSubs = await _context.TenantSubscriptions
                .Include(s => s.Company)
                .Include(s => s.SubscriptionPlan)
                .Where(s => s.Status == "Active" && s.PaymentStatus != "Paid" && s.Company != null && !string.IsNullOrEmpty(s.Company.BusinessEmail))
                .ToListAsync();

            int sentCount = 0;
            foreach (var sub in unpaidSubs)
            {
                var company = sub.Company!;
                var notifType = sub.NextBillingDate < now ? "OverdueReminder" : (sub.NextBillingDate.Date == now.Date ? "DueReminder" : "UpcomingReminder");

                // Avoid sending duplicate reminders on the same calendar day for the same billing event
                var alreadySentToday = await _context.EmailNotificationLogs
                    .AnyAsync(l => l.CompanyId == company.CompanyId && l.NotificationType == notifType && l.SentAt.Date == now.Date);

                if (alreadySentToday) continue;

                var subject = notifType == "OverdueReminder"
                    ? $"URGENT: Carwash CRM Payment Overdue - {company.CompanyName}"
                    : $"Carwash CRM Ã¢â‚¬â€œ Subscription Payment Reminder ({company.CompanyName})";

                var body = $@"Dear {company.CompanyName},

This is an automated notification regarding your Carwash CRM subscription.

Company: {company.CompanyName}
Subscription Plan: {sub.SubscriptionPlan?.Name}
Amount Due: ${sub.Amount:F2}
Due Date: {sub.NextBillingDate:yyyy-MM-dd}
Payment Status: {sub.PaymentStatus}

Please settle your subscription payment promptly.

Thank you,
Carwash CRM Super Admin Team";

                var success = await _emailService.SendEmailAsync(
                    company.CompanyId,
                    company.BusinessEmail!,
                    subject,
                    body,
                    notifType,
                    "AutomatedBatch");

                if (success) sentCount++;
            }

            await _auditService.LogActionAsync(
                GetUserId(),
                GetUserEmail(),
                "Batch Reminders Triggered",
                "EmailNotificationLogs",
                "Success",
                $"Triggered reminder batch. {sentCount} notification(s) sent.",
                GetClientIp());

            return Ok(new { message = $"Batch reminder process completed. Dispatched {sentCount} notification(s)." });
        }
    }
}
