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
public class ActivitiesAndFollowUpsController : TenantControllerBase
{
	public ActivitiesAndFollowUpsController(
		ITenantDbContextFactory tenantFactory,
		MasterCrmDbContext masterContext,
		IAuditService auditService,
		ISubscriptionEntitlementService entitlements,
		UserManager<IdentityUser> userManager)
		: base(tenantFactory, masterContext, auditService, entitlements, userManager)
	{
	}

	[HttpGet("activities")]
	public async Task<IActionResult> GetActivities([FromQuery] int? branchId = null)
	{
		TenantAccessResult access = await ValidateAccessAsync("ActivitiesFollowUps");
		if (!access.IsAuthorized)
		{
			return access.ErrorResult;
		}
		int companyId = access.CompanyId;
		using TenantCrmDbContext db = await _tenantFactory.CreateDbContextAsync(companyId);
		await EnsureTenantSchemaAsync(db, companyId);
		int? scopedBranchId = await ResolveTenantBranchScopeAsync(db, branchId);
		IQueryable<Activity> query = db.Activities.Include((Activity a) => a.Customer).Include((Activity a) => a.AssignedEmployee).Include((Activity a) => a.Branch).AsNoTracking();
		if (scopedBranchId.HasValue) query = query.Where((Activity a) => a.BranchId == scopedBranchId.Value);
		if (IsStaffOnly)
		{
			query = query.Where((Activity a) => a.AssignedEmployeeId != (int?)null);
		}
		return Ok(await (from a in query
			orderby a.CreatedAt descending
			select new
			{
				ActivityId = a.ActivityId,
				ActivityType = a.ActivityType,
				Subject = a.Subject,
				Description = a.Description,
				CustomerId = (a.CustomerId ?? 0),
				CustomerName = ((a.Customer != null) ? a.Customer.CustomerName : ""),
				AssignedEmployeeId = (a.AssignedEmployeeId ?? 0),
				BranchId = a.BranchId,
				BranchName = ((a.Branch != null) ? a.Branch.BranchName : ""),
				AssignedEmployeeName = ((a.AssignedEmployee != null) ? a.AssignedEmployee.EmployeeName : "Unassigned"),
				Status = a.Status,
				DueDate = a.DueDate,
				CreatedAt = a.CreatedAt
			}).ToListAsync());
	}

	[HttpPost("activities")]
	public async Task<IActionResult> CreateActivity([FromBody] CreateActivityDto dto)
	{
		TenantAccessResult access = await ValidateAccessAsync("ActivitiesFollowUps", "TenantAdmin", "Admin", "Manager");
		if (!access.IsAuthorized)
		{
			return access.ErrorResult;
		}
		if (string.IsNullOrWhiteSpace(dto.Subject))
		{
			return BadRequest(new
			{
				message = "Activity subject is required."
			});
		}
		int companyId = access.CompanyId;
		using TenantCrmDbContext db = await _tenantFactory.CreateDbContextAsync(companyId);
		Activity act = new Activity
		{
			ActivityType = (string.IsNullOrWhiteSpace(dto.ActivityType) ? "Call" : dto.ActivityType.Trim()),
			Subject = dto.Subject.Trim(),
			Description = dto.Description?.Trim(),
			CustomerId = ((dto.CustomerId > 0) ? dto.CustomerId : ((int?)null)),
			AssignedEmployeeId = ((dto.AssignedEmployeeId > 0) ? dto.AssignedEmployeeId : ((int?)null)),
			Status = "Pending",
			DueDate = dto.DueDate,
			CreatedAt = DateTime.UtcNow
		};
		db.Activities.Add(act);
		await db.SaveChangesAsync();
		return Ok(new
		{
			success = true,
			activityId = act.ActivityId,
			message = "Activity logged successfully."
		});
	}

	[HttpPut("activities/{id}")]
	public async Task<IActionResult> UpdateActivity(int id, [FromBody] UpdateActivityDto dto)
	{
		TenantAccessResult access = await ValidateAccessAsync("ActivitiesFollowUps");
		if (!access.IsAuthorized)
		{
			return access.ErrorResult;
		}
		if (string.IsNullOrWhiteSpace(dto.Subject))
		{
			return BadRequest(new
			{
				message = "Activity subject is required."
			});
		}
		int companyId = access.CompanyId;
		using TenantCrmDbContext db = await _tenantFactory.CreateDbContextAsync(companyId);
		Activity act = await db.Activities.FindAsync(id);
		if (act == null)
		{
			return NotFound(new
			{
				message = "Activity not found."
			});
		}
		act.ActivityType = (string.IsNullOrWhiteSpace(dto.ActivityType) ? act.ActivityType : dto.ActivityType.Trim());
		act.Subject = dto.Subject.Trim();
		act.Description = dto.Description?.Trim();
		act.Status = (string.IsNullOrWhiteSpace(dto.Status) ? act.Status : dto.Status.Trim());
		act.DueDate = dto.DueDate ?? act.DueDate;
		if (dto.AssignedEmployeeId.HasValue)
		{
			act.AssignedEmployeeId = ((dto.AssignedEmployeeId.Value > 0) ? new int?(dto.AssignedEmployeeId.Value) : ((int?)null));
		}
		await db.SaveChangesAsync();
		return Ok(new
		{
			success = true,
			status = act.Status,
			message = "Activity updated successfully."
		});
	}

	[HttpDelete("activities/{id}")]
	public async Task<IActionResult> DeleteActivity(int id)
	{
		TenantAccessResult access = await ValidateAccessAsync("ActivitiesFollowUps", "TenantAdmin", "Admin", "Manager");
		if (!access.IsAuthorized)
		{
			return access.ErrorResult;
		}
		int companyId = access.CompanyId;
		using TenantCrmDbContext db = await _tenantFactory.CreateDbContextAsync(companyId);
		Activity act = await db.Activities.FindAsync(id);
		if (act == null)
		{
			return NotFound(new
			{
				message = "Activity not found."
			});
		}
		act.Status = "Archived";
		await db.SaveChangesAsync();
		return Ok(new
		{
			success = true,
			message = "Activity archived successfully (preserved for audit history)."
		});
	}

	[HttpPost("followups/generate")]
	public async Task<IActionResult> GenerateFollowUps()
	{
		TenantAccessResult access = await ValidateAccessAsync("ActivitiesFollowUps", "TenantAdmin", "Admin", "Manager");
		if (!access.IsAuthorized)
		{
			return access.ErrorResult;
		}
		int companyId = access.CompanyId;
		await _followUpGenLock.WaitAsync();
		try
		{
			using TenantCrmDbContext db = await _tenantFactory.CreateDbContextAsync(companyId);
			await EnsureTenantSchemaAsync(db, companyId);
			DateTime now = DateTime.UtcNow;
			DateTime thresholdDate = now.AddDays(-15.0);
			DateTime cooldownCutoff = now.AddDays(-15.0);
			List<Customer> activeCustomers = await db.Customers.Where((Customer c) => c.IsActive).ToListAsync();
			Dictionary<int, DateTime> bookingDict = (await (from b in db.Bookings
				where b.BookingStatus != "Cancelled"
				group b by b.CustomerId into g
				select new
				{
					CustomerId = g.Key,
					LastDate = g.Max((Booking b) => b.BookingDate)
				}).ToListAsync()).ToDictionary(x => x.CustomerId, x => x.LastDate);
			List<Promotion> activePromos = await (from p in db.Promotions
				where p.IsActive && p.StartDate <= now && p.EndDate >= now
				orderby p.MinInactiveDays descending, p.CreatedAt descending
				select p).ToListAsync();
			List<FollowUp> existingFUs = await db.FollowUps.Where((FollowUp f) => f.CustomerId != (int?)null).AsNoTracking().ToListAsync();
			int createdCount = 0;
			foreach (Customer cust in activeCustomers)
			{
				DateTime lastVisit = (bookingDict.TryGetValue(cust.CustomerId, out var lastBooking) ? lastBooking : cust.CreatedAt);
				if (!(lastVisit >= thresholdDate) && !existingFUs.Any((FollowUp f) => f.CustomerId == cust.CustomerId && (IsOpenFollowUpStatus(f.Status) || f.CreatedAt >= cooldownCutoff)))
				{
					int daysSince = Math.Max(15, (int)(now - lastVisit).TotalDays);
					bool isAtRisk = daysSince >= 30;
					Promotion bestPromo = activePromos.FirstOrDefault((Promotion p) => p.MinInactiveDays <= daysSince);
					string promoRecommendation = ((bestPromo != null) ? $"Offer active promo '{bestPromo.Title}' ({bestPromo.PromoCode})" : "Offer routine maintenance wash & wax");
					string subject;
					if (isAtRisk)
					{
						subject = ((bestPromo != null) ? $"Win-Back Eligible for {bestPromo.PromoCode} ({daysSince} days inactive)" : $"Inactive / At-Risk Win-Back: {cust.CustomerName} ({daysSince} days)");
					}
					else
					{
						subject = ((bestPromo != null) ? $"Routine Wash Reminder • {bestPromo.PromoCode} ({daysSince} days)" : $"Routine Wash Reminder: {cust.CustomerName} ({daysSince} days)");
					}
					db.FollowUps.Add(new FollowUp
					{
						Subject = subject,
						Notes = $"Customer last visited {daysSince} days ago ({lastVisit:MMM dd, yyyy}). Recommendation: {promoRecommendation}",
						CustomerId = cust.CustomerId,
						ScheduledDate = now,
						Status = "Pending",
						CreatedAt = now
					});
					createdCount++;
				}
			}
			if (createdCount > 0)
			{
				await db.SaveChangesAsync();
			}
			return Ok(new
			{
				success = true,
				createdCount = createdCount,
				message = $"Generated {createdCount} new retention follow-up(s)."
			});
		}
		finally
		{
			_followUpGenLock.Release();
		}
	}

	[HttpGet("followups")]
	public async Task<IActionResult> GetFollowUps([FromQuery] string? status = null, [FromQuery] int? branchId = null)
	{
		TenantAccessResult access = await ValidateAccessAsync("ActivitiesFollowUps");
		if (!access.IsAuthorized)
		{
			return access.ErrorResult;
		}
		int companyId = access.CompanyId;
		using TenantCrmDbContext db = await _tenantFactory.CreateDbContextAsync(companyId);
		await EnsureTenantSchemaAsync(db, companyId);
		DateTime now = DateTime.UtcNow;
		Dictionary<int, DateTime> bookingDict = (await (from b in db.Bookings
			group b by b.CustomerId into g
			select new
			{
				CustomerId = g.Key,
				LastDate = g.Max((Booking b) => b.BookingDate)
			}).ToListAsync()).ToDictionary(x => x.CustomerId, x => x.LastDate);
		int? scopedBranchId = await ResolveTenantBranchScopeAsync(db, branchId);
		IQueryable<FollowUp> query = db.FollowUps.Include((FollowUp f) => f.Customer).Include((FollowUp f) => f.AssignedEmployee).Include((FollowUp f) => f.Branch).AsNoTracking().Where((FollowUp f) => f.Status != "Archived");
		if (scopedBranchId.HasValue) query = query.Where((FollowUp f) => f.BranchId == scopedBranchId.Value);
		if (IsStaffOnly)
		{
			query = query.Where((FollowUp f) => f.AssignedEmployeeId != (int?)null);
		}
		if (!string.IsNullOrWhiteSpace(status) && !status.Equals("All", StringComparison.OrdinalIgnoreCase))
		{
			query = query.Where((FollowUp f) => f.Status == status);
		}
		var list = (await query.OrderByDescending((FollowUp f) => f.CreatedAt).ToListAsync()).Select((FollowUp f) =>
		{
			DateTime dateTime = ((f.CustomerId.HasValue && bookingDict.TryGetValue(f.CustomerId.Value, out var value)) ? value : (f.Customer?.CreatedAt ?? f.CreatedAt));
			int inactiveDays = Math.Max(0, (int)(now - dateTime).TotalDays);
			return new
			{
				FollowUpId = f.FollowUpId,
				id = f.FollowUpId,
				Subject = f.Subject,
				reason = f.Subject,
				Notes = f.Notes,
				recommendedOffer = ((f.Notes != null && f.Notes.Contains("Recommendation:")) ? f.Notes.Substring(f.Notes.IndexOf("Recommendation:") + 15).Trim() : (f.Notes ?? "Routine maintenance wash")),
				CustomerId = f.CustomerId.GetValueOrDefault(),
				CustomerName = ((f.Customer != null) ? f.Customer.CustomerName : "Valued Customer"),
				FullName = ((f.Customer != null) ? f.Customer.CustomerName : "Valued Customer"),
				BranchId = f.BranchId,
				BranchName = ((f.Branch != null) ? f.Branch.BranchName : ""),
				CustomerPhone = ((f.Customer != null) ? f.Customer.ContactNumber : ""),
				Phone = ((f.Customer != null) ? f.Customer.ContactNumber : ""),
				PhoneNumber = ((f.Customer != null) ? f.Customer.ContactNumber : ""),
				LastVisit = dateTime.ToString("MMM dd, yyyy"),
				InactiveDays = inactiveDays,
				AssignedEmployeeName = ((f.AssignedEmployee != null) ? f.AssignedEmployee.EmployeeName : "Unassigned"),
				ScheduledDate = f.ScheduledDate,
				Status = f.Status,
				CreatedAt = f.CreatedAt
			};
		}).ToList();
		return Ok(list);
	}

	[HttpPut("followups/{id}/status")]
	public async Task<IActionResult> UpdateFollowUpStatus(int id, [FromBody] UpdateFollowUpDto dto)
	{
		TenantAccessResult access = await ValidateAccessAsync("ActivitiesFollowUps");
		if (!access.IsAuthorized)
		{
			return access.ErrorResult;
		}
		int companyId = access.CompanyId;
		using TenantCrmDbContext db = await _tenantFactory.CreateDbContextAsync(companyId);
		FollowUp fu = await db.FollowUps.FindAsync(id);
		if (fu == null)
		{
			return NotFound(new
			{
				message = "Follow-up record not found."
			});
		}
		fu.Status = dto.Status;
		if (!string.IsNullOrWhiteSpace(dto.Notes))
		{
			fu.Notes = (string.IsNullOrWhiteSpace(fu.Notes) ? dto.Notes : (fu.Notes + " | " + dto.Notes));
		}
		await db.SaveChangesAsync();
		return Ok(new
		{
			success = true,
			status = fu.Status,
			message = "Follow-up status updated successfully."
		});
	}

	[HttpPost("followups")]
	public async Task<IActionResult> CreateFollowUp([FromBody] CreateFollowUpDto dto)
	{
		TenantAccessResult access = await ValidateAccessAsync("ActivitiesFollowUps", "TenantAdmin", "Admin", "Manager");
		if (!access.IsAuthorized)
		{
			return access.ErrorResult;
		}
		if (string.IsNullOrWhiteSpace(dto.Subject))
		{
			return BadRequest(new
			{
				message = "Follow-up subject is required."
			});
		}
		int companyId = access.CompanyId;
		using TenantCrmDbContext db = await _tenantFactory.CreateDbContextAsync(companyId);
		await EnsureTenantSchemaAsync(db, companyId);
		FollowUp fu = new FollowUp
		{
			CustomerId = ((dto.CustomerId > 0) ? new int?(dto.CustomerId) : ((int?)null)),
			AssignedEmployeeId = ((dto.AssignedEmployeeId > 0) ? dto.AssignedEmployeeId : ((int?)null)),
			Subject = dto.Subject.Trim(),
			Notes = dto.Notes?.Trim(),
			ScheduledDate = (dto.ScheduledDate ?? DateTime.UtcNow),
			Status = (string.IsNullOrWhiteSpace(dto.Status) ? "Pending" : dto.Status.Trim()),
			CreatedAt = DateTime.UtcNow
		};
		db.FollowUps.Add(fu);
		await db.SaveChangesAsync();
		return Ok(new
		{
			success = true,
			followUpId = fu.FollowUpId,
			message = "Follow-up created successfully."
		});
	}

	[HttpPut("followups/{id}")]
	public async Task<IActionResult> UpdateFollowUp(int id, [FromBody] CreateFollowUpDto dto)
	{
		TenantAccessResult access = await ValidateAccessAsync("ActivitiesFollowUps");
		if (!access.IsAuthorized)
		{
			return access.ErrorResult;
		}
		if (string.IsNullOrWhiteSpace(dto.Subject))
		{
			return BadRequest(new
			{
				message = "Follow-up subject is required."
			});
		}
		int companyId = access.CompanyId;
		using TenantCrmDbContext db = await _tenantFactory.CreateDbContextAsync(companyId);
		FollowUp fu = await db.FollowUps.FindAsync(id);
		if (fu == null)
		{
			return NotFound(new
			{
				message = "Follow-up record not found."
			});
		}
		fu.Subject = dto.Subject.Trim();
		fu.Notes = dto.Notes?.Trim();
		if (dto.ScheduledDate.HasValue)
		{
			fu.ScheduledDate = dto.ScheduledDate.Value;
		}
		if (!string.IsNullOrWhiteSpace(dto.Status))
		{
			fu.Status = dto.Status.Trim();
		}
		if (dto.AssignedEmployeeId.HasValue)
		{
			fu.AssignedEmployeeId = ((dto.AssignedEmployeeId.Value > 0) ? new int?(dto.AssignedEmployeeId.Value) : ((int?)null));
		}
		await db.SaveChangesAsync();
		return Ok(new
		{
			success = true,
			status = fu.Status,
			message = "Follow-up updated successfully."
		});
	}

	[HttpDelete("followups/{id}")]
	public async Task<IActionResult> DeleteFollowUp(int id)
	{
		TenantAccessResult access = await ValidateAccessAsync("ActivitiesFollowUps", "TenantAdmin", "Admin", "Manager");
		if (!access.IsAuthorized)
		{
			return access.ErrorResult;
		}
		int companyId = access.CompanyId;
		using TenantCrmDbContext db = await _tenantFactory.CreateDbContextAsync(companyId);
		FollowUp fu = await db.FollowUps.FindAsync(id);
		if (fu == null)
		{
			return NotFound(new
			{
				message = "Follow-up record not found."
			});
		}
		fu.Status = "Archived";
		await db.SaveChangesAsync();
		return Ok(new
		{
			success = true,
			message = "Follow-up archived successfully (preserved for audit history)."
		});
	}

}