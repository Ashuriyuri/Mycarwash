#nullable disable warnings
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Data;
using System.Data.Common;
using System.Globalization;
using System.Linq;
using System.Linq.Expressions;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Storage;
using carwash.asp.Services;
using carwash.domain.entities;
using carwash.infrastructure.Data;
using carwash.infrastructure.Services;
using carwash.asp.DTOs.Tenant;

namespace carwash.asp.Controllers;

[ApiController]
[Route("api/tenant")]
[Authorize]
public class SuperAdminMailboxController : TenantControllerBase
{
	public SuperAdminMailboxController(
		ITenantDbContextFactory tenantFactory,
		MasterCrmDbContext masterContext,
		IAuditService auditService,
		ISubscriptionEntitlementService entitlements,
		UserManager<IdentityUser> userManager)
		: base(tenantFactory, masterContext, auditService, entitlements, userManager)
	{
	}

	[HttpGet("messages")]
	public async Task<IActionResult> GetMessages()
	{
		TenantAccessResult access = await ValidateAccessAsync(null, "TenantAdmin", "Admin");
		if (!access.IsAuthorized)
		{
			return access.ErrorResult;
		}
		int companyId = access.CompanyId;
		string senderLabel = (await _masterContext.Companies.AsNoTracking().FirstOrDefaultAsync((Company c) => c.CompanyId == companyId))?.BusinessEmail ?? User.FindFirstValue("http://schemas.xmlsoap.org/ws/2005/05/identity/claims/emailaddress") ?? "tenant@carwashcrm.com";
		return Ok(await (from l in (from l in _masterContext.EmailNotificationLogs
				where l.CompanyId == (int?)companyId && l.NotificationType != "CustomerOutreach"
				orderby l.SentAt descending
				select l).Take(50)
			select new
			{
				id = l.Id,
				messageId = l.Id,
				sentAt = l.SentAt.ToString("yyyy-MM-dd HH:mm"),
				direction = ((l.TriggeredBy == "TenantAdmin") ? "Outgoing (To Super Admin)" : "Incoming (From Super Admin)"),
				subject = l.Subject,
				senderEmail = ((l.TriggeredBy == "TenantAdmin") ? senderLabel : "superadmin@carwash.com"),
				recipientEmail = l.RecipientEmail,
				body = l.Body,
				status = l.Status,
				isRead = (l.TriggeredBy == "TenantAdmin" || l.Status == "Read")
			}).ToListAsync());
	}

	[HttpPut("messages/{id}/read")]
	public async Task<IActionResult> MarkMessageAsRead(int id)
	{
		TenantAccessResult access = await ValidateAccessAsync(null, "TenantAdmin", "Admin");
		if (!access.IsAuthorized)
		{
			return access.ErrorResult;
		}
		EmailNotificationLog msg = await _masterContext.EmailNotificationLogs.FirstOrDefaultAsync((EmailNotificationLog l) => l.Id == id && l.CompanyId == (int?)access.CompanyId && l.NotificationType != "CustomerOutreach");
		if (msg != null && msg.TriggeredBy != "TenantAdmin")
		{
			msg.Status = "Read";
			await _masterContext.SaveChangesAsync();
		}
		return Ok(new
		{
			success = true
		});
	}

	[HttpPost("messages")]
	public async Task<IActionResult> SendMessage([FromBody] SendTenantMessageDto dto)
	{
		TenantAccessResult access = await ValidateAccessAsync(null, "TenantAdmin", "Admin");
		if (!access.IsAuthorized)
		{
			return access.ErrorResult;
		}
		int companyId = access.CompanyId;
		string tag = (await _masterContext.Companies.AsNoTracking().FirstOrDefaultAsync((Company c) => c.CompanyId == companyId))?.CompanyName ?? $"Tenant #{companyId}";
		EmailNotificationLog log = new EmailNotificationLog
		{
			CompanyId = companyId,
			RecipientEmail = "superadmin@carwash.com",
			Subject = (dto.Subject.StartsWith("[" + tag + "]", StringComparison.OrdinalIgnoreCase) ? dto.Subject : ("[" + tag + "] " + dto.Subject)),
			Body = dto.Body,
			SentAt = DateTime.UtcNow,
			Status = "Delivered",
			NotificationType = "TenantInquiry",
			TriggeredBy = "TenantAdmin"
		};
		_masterContext.EmailNotificationLogs.Add(log);
		await _masterContext.SaveChangesAsync();
		return Ok(new
		{
			success = true,
			message = "Email successfully sent to Super Admin."
		});
	}

}