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
    [Route("api/superadmin/payments")]
    [Authorize(Roles = AuthController.SuperAdminRoleName)]
    [Tags("Super Admin - Payment Monitoring")]
    public class SubscriptionPaymentsController : ControllerBase
    {
        private readonly MasterCrmDbContext _context;
        private readonly IAuditService _auditService;

        public SubscriptionPaymentsController(MasterCrmDbContext context, IAuditService auditService)
        {
            _context = context;
            _auditService = auditService;
        }

        private string GetUserId() => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "SuperAdmin";
        private string GetUserEmail() => User.FindFirstValue(ClaimTypes.Email) ?? "SuperAdmin";
        private string GetClientIp() => HttpContext.Connection.RemoteIpAddress?.ToString() ?? "Unknown";

        [HttpGet]
        public async Task<IActionResult> GetPayments([FromQuery] string? status = null, [FromQuery] int? companyId = null)
        {
            var query = _context.SubscriptionPayments
                .Include(p => p.Company)
                .Include(p => p.TenantSubscription)
                    .ThenInclude(s => s!.SubscriptionPlan)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(status))
            {
                query = query.Where(p => p.PaymentStatus == status);
            }

            if (companyId.HasValue)
            {
                query = query.Where(p => p.CompanyId == companyId.Value);
            }

            var payments = await query.OrderByDescending(p => p.DueDate).ToListAsync();

            var dtos = payments.Select(p => new SubscriptionPaymentResponseDto
            {
                Id = p.Id,
                TenantSubscriptionId = p.TenantSubscriptionId,
                CompanyId = p.CompanyId,
                CompanyName = p.Company?.CompanyName ?? "Unknown",
                CompanyEmail = p.Company?.BusinessEmail ?? "N/A",
                SubscriptionPlan = p.TenantSubscription?.SubscriptionPlan?.Name ?? "N/A",
                Amount = p.Amount,
                BillingPeriod = p.TenantSubscription?.BillingPeriod ?? "Monthly",
                DueDate = p.DueDate,
                PaymentDate = p.PaymentDate,
                PaymentStatus = p.PaymentStatus,
                PaymentReference = p.PaymentReference,
                PaymentMethod = p.PaymentMethod
            });

            return Ok(dtos);
        }

        [HttpPost("record")]
        public async Task<IActionResult> RecordPayment([FromBody] RecordPaymentRequestDto request)
        {
            var payment = await _context.SubscriptionPayments
                .Include(p => p.TenantSubscription)
                .Include(p => p.Company)
                .FirstOrDefaultAsync(p => p.TenantSubscriptionId == request.TenantSubscriptionId && p.PaymentStatus != "Paid");

            if (payment == null)
            {
                return NotFound(new { message = "No pending payment found for this subscription." });
            }

            // Confirmed payment rule: Never automatically mark as Paid without confirmed payment
            payment.PaymentStatus = "Paid";
            payment.PaymentDate = DateTime.UtcNow;
            payment.PaymentMethod = request.PaymentMethod;
            payment.PaymentReference = request.PaymentReference ?? $"REF-{DateTime.UtcNow:yyyyMMddHHmmss}";
            payment.Notes = request.Notes;
            payment.RecordedByUserId = GetUserId();

            // Also update the associated tenant subscription status
            if (payment.TenantSubscription != null)
            {
                payment.TenantSubscription.PaymentStatus = "Paid";
            }

            await _context.SaveChangesAsync();

            await _auditService.LogActionAsync(
                GetUserId(),
                GetUserEmail(),
                "Payment Recorded",
                $"SubscriptionPayments/{payment.Id}",
                "Success",
                $"Recorded payment of ${payment.Amount:F2} for {payment.Company?.CompanyName}. Ref: {payment.PaymentReference}",
                GetClientIp());

            return Ok(new { message = "Payment confirmed and recorded successfully.", paymentId = payment.Id, reference = payment.PaymentReference });
        }
    }
}
