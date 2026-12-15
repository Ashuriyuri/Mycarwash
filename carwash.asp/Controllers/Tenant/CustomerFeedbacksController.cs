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
public class CustomerFeedbacksController : TenantControllerBase
{
	public CustomerFeedbacksController(
		ITenantDbContextFactory tenantFactory,
		MasterCrmDbContext masterContext,
		IAuditService auditService,
		ISubscriptionEntitlementService entitlements,
		UserManager<IdentityUser> userManager)
		: base(tenantFactory, masterContext, auditService, entitlements, userManager)
	{
	}

	[HttpGet("feedbacks")]
	public async Task<IActionResult> GetFeedbacks([FromQuery] int? branchId = null)
	{
		TenantAccessResult access = await ValidateAccessAsync("CustomerFeedback");
		if (!access.IsAuthorized)
		{
			return access.ErrorResult;
		}
		int companyId = access.CompanyId;
		using TenantCrmDbContext db = await _tenantFactory.CreateDbContextAsync(companyId);
		await EnsureTenantSchemaAsync(db, companyId);
		int? scopedBranchId = await ResolveTenantBranchScopeAsync(db, branchId);
		IQueryable<CustomerFeedback> fbQ = db.CustomerFeedbacks
			.Include((CustomerFeedback f) => f.Customer)
			.Include((CustomerFeedback f) => f.Booking)
			.Include((CustomerFeedback f) => f.Branch)
			.AsNoTracking()
			.Where((CustomerFeedback f) => f.IsActive);
		if (scopedBranchId.HasValue)
		{
			fbQ = fbQ.Where((CustomerFeedback f) => f.BranchId == scopedBranchId.Value);
		}
		return Ok(await (from f in fbQ
			orderby f.CreatedAt descending
			select new
			{
				FeedbackId = f.FeedbackId,
				CustomerName = ((f.Customer != null) ? f.Customer.CustomerName : "Anonymous"),
				BookingCode = ((f.Booking != null) ? f.Booking.BookingCode : "N/A"),
				BranchId = f.BranchId,
				BranchName = ((f.Branch != null) ? f.Branch.BranchName : ""),
				FeedbackType = (f.FeedbackType ?? "General / Overall Experience"),
				Rating = f.Rating,
				Comments = f.Comments,
				FeedbackDate = f.FeedbackDate,
				CreatedAt = f.CreatedAt
			}).ToListAsync());
	}

	[HttpPost("feedbacks")]
	public async Task<IActionResult> CreateFeedback([FromBody] CreateFeedbackDto dto)
	{
		TenantAccessResult access = await ValidateAccessAsync("CustomerFeedback");
		if (!access.IsAuthorized)
		{
			return access.ErrorResult;
		}
		int companyId = access.CompanyId;
		using TenantCrmDbContext db = await _tenantFactory.CreateDbContextAsync(companyId);
		await EnsureTenantSchemaAsync(db, companyId);
		int? fbBranchId = await ResolveTenantBranchScopeAsync(db, null);
		if (!fbBranchId.HasValue && dto.BookingId > 0)
		{
			fbBranchId = await db.Bookings.AsNoTracking().Where(b => b.BookingId == dto.BookingId).Select(b => b.BranchId).FirstOrDefaultAsync();
		}
		if (!fbBranchId.HasValue)
		{
			fbBranchId = await db.Branches.AsNoTracking().Where(br => br.IsActive).OrderBy(br => br.BranchId).Select(br => (int?)br.BranchId).FirstOrDefaultAsync();
		}
		if (fbBranchId.HasValue && fbBranchId.Value <= 0) fbBranchId = null;
		CustomerFeedback fb = new CustomerFeedback
		{
			BookingId = ((dto.BookingId > 0) ? dto.BookingId : ((int?)null)),
			BranchId = fbBranchId,
			CustomerId = dto.CustomerId,
			FeedbackType = (string.IsNullOrWhiteSpace(dto.FeedbackType) ? "General / Overall Experience" : dto.FeedbackType.Trim()),
			Rating = Math.Clamp(dto.Rating, 1, 5),
			Comments = dto.Comments,
			FeedbackDate = DateTime.UtcNow,
			CreatedAt = DateTime.UtcNow
		};
		db.CustomerFeedbacks.Add(fb);
		await db.SaveChangesAsync();
		bool autoFollowUpCreated = await TryCreateFeedbackRecoveryFollowUpAsync(db, fb, access);
		return Ok(new
		{
			success = true,
			feedbackId = fb.FeedbackId,
			autoFollowUpCreated = autoFollowUpCreated,
			message = (autoFollowUpCreated ? "Customer feedback saved! A high-priority Complaint Recovery follow-up was automatically created in Activities & Follow-ups." : "Customer feedback recorded.")
		});
	}

	private static async Task<bool> TryCreateFeedbackRecoveryFollowUpAsync(TenantCrmDbContext db, CustomerFeedback fb, TenantAccessResult access)
	{
		if (!access.EnabledModules.Contains("ActivitiesFollowUps"))
		{
			return false;
		}
		if (fb.Rating > 2 && !(fb.FeedbackType?.Contains("Complaint", StringComparison.OrdinalIgnoreCase) ?? false))
		{
			return false;
		}
		try
		{
			DateTime recentCutoff = DateTime.UtcNow.AddDays(-1.0);
			if (await db.FollowUps.AnyAsync((FollowUp f) => f.CustomerId == (int?)fb.CustomerId && (f.Status == "Pending" || f.Status == "Scheduled" || f.Status == "Returned - Booking Made" || f.Status == "Returned - Checked In") && f.Subject.StartsWith("Complaint Recovery:") && f.CreatedAt >= recentCutoff))
			{
				return false;
			}
			string cName = (await db.Customers.AsNoTracking().FirstOrDefaultAsync((Customer c) => c.CustomerId == fb.CustomerId))?.CustomerName ?? $"Customer #{fb.CustomerId}";
			string bCode = null;
			if (fb.BookingId.HasValue && fb.BookingId.Value > 0)
			{
				bCode = await (from b in db.Bookings.AsNoTracking()
					where b.BookingId == fb.BookingId.Value
					select b.BookingCode).FirstOrDefaultAsync();
			}
			string bkTag = (string.IsNullOrWhiteSpace(bCode) ? "" : (" [" + bCode + "]"));
			db.FollowUps.Add(new FollowUp
			{
				Subject = $"Complaint Recovery: Call {cName}{bkTag} ({fb.Rating}/5 - {fb.FeedbackType})",
				Notes = $"Auto-triggered from customer feedback ({fb.FeedbackType}, {fb.Rating}/5{(string.IsNullOrWhiteSpace(bCode) ? "" : (", Booking " + bCode))}): {fb.Comments ?? "No details"}. Recommendation: Call customer promptly to apologize & offer service recovery.",
				CustomerId = fb.CustomerId,
				ScheduledDate = DateTime.UtcNow,
				Status = "Pending",
				CreatedAt = DateTime.UtcNow
			});
			await db.SaveChangesAsync();
			return true;
		}
		catch
		{
			return false;
		}
	}

	[HttpPut("feedbacks/{id}")]
	public async Task<IActionResult> UpdateFeedback(int id, [FromBody] CreateFeedbackDto dto)
	{
		TenantAccessResult access = await ValidateAccessAsync("CustomerFeedback", "TenantAdmin", "Admin", "Manager");
		if (!access.IsAuthorized)
		{
			return access.ErrorResult;
		}
		int companyId = access.CompanyId;
		using TenantCrmDbContext db = await _tenantFactory.CreateDbContextAsync(companyId);
		CustomerFeedback fb = await db.CustomerFeedbacks.FindAsync(id);
		if (fb == null)
		{
			return NotFound(new
			{
				message = "Feedback not found."
			});
		}
		if (!string.IsNullOrWhiteSpace(dto.FeedbackType))
		{
			fb.FeedbackType = dto.FeedbackType.Trim();
		}
		fb.Rating = Math.Clamp(dto.Rating, 1, 5);
		fb.Comments = dto.Comments;
		await db.SaveChangesAsync();
		bool autoFollowUpCreated = await TryCreateFeedbackRecoveryFollowUpAsync(db, fb, access);
		return Ok(new
		{
			success = true,
			autoFollowUpCreated = autoFollowUpCreated,
			message = (autoFollowUpCreated ? "Customer feedback updated! A Complaint Recovery follow-up was automatically created in Activities & Follow-ups." : "Customer feedback updated successfully.")
		});
	}

	[HttpDelete("feedbacks/{id}")]
	public async Task<IActionResult> DeleteFeedback(int id)
	{
		TenantAccessResult access = await ValidateAccessAsync("CustomerFeedback", "TenantAdmin", "Admin", "Manager");
		if (!access.IsAuthorized)
		{
			return access.ErrorResult;
		}
		int companyId = access.CompanyId;
		using TenantCrmDbContext db = await _tenantFactory.CreateDbContextAsync(companyId);
		CustomerFeedback fb = await db.CustomerFeedbacks.FindAsync(id);
		if (fb == null)
		{
			return NotFound(new
			{
				message = "Feedback not found."
			});
		}
		fb.IsActive = false;
		await db.SaveChangesAsync();
		return Ok(new
		{
			success = true,
			message = "Customer feedback archived successfully (preserved for audit history)."
		});
	}

}
