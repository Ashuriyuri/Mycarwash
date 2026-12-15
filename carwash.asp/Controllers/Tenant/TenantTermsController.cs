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
public class TenantTermsController : TenantControllerBase
{
	public TenantTermsController(
		ITenantDbContextFactory tenantFactory,
		MasterCrmDbContext masterContext,
		IAuditService auditService,
		ISubscriptionEntitlementService entitlements,
		UserManager<IdentityUser> userManager)
		: base(tenantFactory, masterContext, auditService, entitlements, userManager)
	{
	}

	[HttpGet("terms")]
	public async Task<IActionResult> GetTenantTerms()
	{
		TenantAccessResult access = await ValidateAccessAsync(null);
		if (!access.IsAuthorized)
		{
			return access.ErrorResult;
		}
		int companyId = access.CompanyId;
		List<TermsAndConditions> publishedAndArchived = await (from t in _masterContext.TermsAndConditions.AsNoTracking()
			where t.Status == "Published" || t.Status == "Archived"
			orderby t.Status == "Published" descending, t.PublishedDate ?? t.CreatedAt descending
			select t).ToListAsync();
		Dictionary<int, TermsAcceptance> accByTerms = (from a in await (from a in _masterContext.TermsAcceptances.AsNoTracking()
				where a.CompanyId == companyId
				select a).ToListAsync()
			group a by a.TermsId).ToDictionary((IGrouping<int, TermsAcceptance> g) => g.Key, (IGrouping<int, TermsAcceptance> g) => g.OrderByDescending((TermsAcceptance x) => x.AcceptedAt).First());
		var list = publishedAndArchived.Select((TermsAndConditions t) =>
		{
			bool flag = accByTerms.TryGetValue(t.Id, out var value);
			return new
			{
				Id = t.Id,
				Title = t.Title,
				Version = t.Version,
				Status = t.Status,
				Content = t.Content,
				EffectiveDate = t.EffectiveDate.ToString("yyyy-MM-dd"),
				PublishedDate = (t.PublishedDate ?? t.CreatedAt).ToString("yyyy-MM-dd HH:mm"),
				IsAccepted = flag,
				AcceptedAt = (flag ? value.AcceptedAt.ToString("yyyy-MM-dd HH:mm") : null),
				AcceptedBy = (flag ? value.AcceptedByUserId : null)
			};
		}).ToList();
		var activeTerm = list.FirstOrDefault(x => x.Status == "Published");
		return Ok(new
		{
			hasPendingTerms = (activeTerm != null && !activeTerm.IsAccepted),
			activeTerm = activeTerm,
			history = list
		});
	}

	[HttpPost("terms/{id}/accept")]
	public async Task<IActionResult> AcceptTenantTerms(int id)
	{
		TenantAccessResult access = await ValidateAccessAsync(null, "TenantAdmin", "Admin");
		if (!access.IsAuthorized)
		{
			return access.ErrorResult;
		}
		int companyId = access.CompanyId;
		string userId = User.FindFirstValue("http://schemas.xmlsoap.org/ws/2005/05/identity/claims/nameidentifier") ?? "TenantAdmin";
		string userEmail = User.FindFirstValue("http://schemas.xmlsoap.org/ws/2005/05/identity/claims/emailaddress") ?? "admin@carwashcrm.com";
		string ip = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "Unknown";
		TermsAndConditions term = await _masterContext.TermsAndConditions.FindAsync(id);
		if (term == null || term.Status != "Published")
		{
			return NotFound(new
			{
				message = "Published Terms & Conditions version not found."
			});
		}
		if (!(await _masterContext.TermsAcceptances.AnyAsync((TermsAcceptance a) => a.TermsId == id && a.CompanyId == companyId)))
		{
			_masterContext.TermsAcceptances.Add(new TermsAcceptance
			{
				TermsId = id,
				CompanyId = companyId,
				AcceptedByUserId = userEmail,
				AcceptedAt = DateTime.UtcNow,
				AcceptanceStatus = "Accepted",
				IpAddress = ip
			});
			await _masterContext.SaveChangesAsync();
			await _auditService.LogActionAsync(userId, userEmail, "Terms Accepted by Tenant", $"TermsAndConditions/{id}", "Success", $"Company #{companyId} accepted Terms v{term.Version} ({term.Title})", ip);
		}
		return Ok(new
		{
			success = true,
			message = "Terms & Conditions v" + term.Version + " accepted successfully."
		});
	}

}