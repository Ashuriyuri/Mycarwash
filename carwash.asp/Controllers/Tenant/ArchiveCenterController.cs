#nullable disable warnings
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using carwash.asp.Services;
using carwash.domain.entities;
using carwash.infrastructure.Data;
using carwash.infrastructure.Services;

namespace carwash.asp.Controllers;

[ApiController]
[Route("api/tenant")]
[Authorize]
public class ArchiveCenterController : TenantControllerBase
{
	public ArchiveCenterController(
		ITenantDbContextFactory tenantFactory,
		MasterCrmDbContext masterContext,
		IAuditService auditService,
		ISubscriptionEntitlementService entitlements,
		UserManager<IdentityUser> userManager)
		: base(tenantFactory, masterContext, auditService, entitlements, userManager)
	{
	}

	public sealed class ArchivedItemDto
	{
		public string CategoryKey { get; set; } = string.Empty;
		public string CategoryLabel { get; set; } = string.Empty;
		public int RecordId { get; set; }
		public string RecordCode { get; set; } = string.Empty;
		public string Title { get; set; } = string.Empty;
		public string Details { get; set; } = string.Empty;
		public DateTime RecordDate { get; set; }
	}

	[HttpGet("archive")]
	public async Task<IActionResult> GetArchivedItems([FromQuery] string? category = null)
	{
		TenantAccessResult access = await ValidateAccessAsync(null, "TenantAdmin", "Admin");
		if (!access.IsAuthorized)
		{
			return access.ErrorResult;
		}

		int companyId = access.CompanyId;
		using TenantCrmDbContext db = await _tenantFactory.CreateDbContextAsync(companyId);
		await EnsureTenantSchemaAsync(db, companyId);

		string filter = (category ?? string.Empty).Trim();
		bool wantAll = string.IsNullOrWhiteSpace(filter) || filter.Equals("All", StringComparison.OrdinalIgnoreCase);

		var items = new List<ArchivedItemDto>();

		if (wantAll || filter.Equals("Services", StringComparison.OrdinalIgnoreCase))
		{
			var rows = await db.Services.AsNoTracking()
				.Where(s => !s.IsActive)
				.OrderByDescending(s => s.CreatedAt)
				.ToListAsync();
			foreach (var s in rows)
			{
				items.Add(new ArchivedItemDto
				{
					CategoryKey = "Services",
					CategoryLabel = "Services",
					RecordId = s.ServiceId,
					RecordCode = s.ServiceCode,
					Title = s.ServiceName,
					Details = $"PHP {s.Price:N2} ({s.DurationMinutes} mins)",
					RecordDate = s.CreatedAt
				});
			}
		}

		if (wantAll || filter.Equals("TeamStaff", StringComparison.OrdinalIgnoreCase))
		{
			var rows = await db.Employees.AsNoTracking()
				.Where(e => !e.IsActive)
				.OrderByDescending(e => e.CreatedAt)
				.ToListAsync();
			foreach (var e in rows)
			{
				items.Add(new ArchivedItemDto
				{
					CategoryKey = "TeamStaff",
					CategoryLabel = "Team & Staff",
					RecordId = e.EmployeeId,
					RecordCode = e.EmployeeCode,
					Title = e.EmployeeName,
					Details = string.IsNullOrWhiteSpace(e.ContactNumber) ? e.Position : $"{e.Position} | {e.ContactNumber}",
					RecordDate = e.CreatedAt
				});
			}
		}

		if (wantAll || filter.Equals("Customers", StringComparison.OrdinalIgnoreCase))
		{
			var rows = await db.Customers.AsNoTracking()
				.Where(c => !c.IsActive)
				.OrderByDescending(c => c.CreatedAt)
				.ToListAsync();
			foreach (var c in rows)
			{
				items.Add(new ArchivedItemDto
				{
					CategoryKey = "Customers",
					CategoryLabel = "Customers",
					RecordId = c.CustomerId,
					RecordCode = c.CustomerCode,
					Title = c.CustomerName,
					Details = string.IsNullOrWhiteSpace(c.EmailAddress) ? c.ContactNumber : $"{c.ContactNumber} | {c.EmailAddress}",
					RecordDate = c.CreatedAt
				});
			}
		}

		if (wantAll || filter.Equals("Promotions", StringComparison.OrdinalIgnoreCase))
		{
			var rows = await db.Promotions.AsNoTracking()
				.Where(p => !p.IsActive)
				.OrderByDescending(p => p.CreatedAt)
				.ToListAsync();
			foreach (var p in rows)
			{
				items.Add(new ArchivedItemDto
				{
					CategoryKey = "Promotions",
					CategoryLabel = "Promotions",
					RecordId = p.PromotionId,
					RecordCode = p.PromoCode,
					Title = p.Title,
					Details = p.DiscountType == "Percentage" ? $"{p.DiscountValue:N0}% OFF" : $"PHP {p.DiscountValue:N2} OFF",
					RecordDate = p.CreatedAt
				});
			}
		}

		if (wantAll || filter.Equals("Leads", StringComparison.OrdinalIgnoreCase))
		{
			var rows = await db.Leads.AsNoTracking()
				.Where(l => l.Status == "Archived")
				.OrderByDescending(l => l.UpdatedAt ?? l.CreatedAt)
				.ToListAsync();
			foreach (var l in rows)
			{
				items.Add(new ArchivedItemDto
				{
					CategoryKey = "Leads",
					CategoryLabel = "Leads",
					RecordId = l.LeadId,
					RecordCode = l.LeadCode,
					Title = l.CustomerName,
					Details = $"{l.LeadSource} | {l.ContactNumber}",
					RecordDate = l.UpdatedAt ?? l.CreatedAt
				});
			}
		}

		if (wantAll || filter.Equals("Activities", StringComparison.OrdinalIgnoreCase))
		{
			var rows = await db.Activities.AsNoTracking()
				.Where(a => a.Status == "Archived")
				.OrderByDescending(a => a.CreatedAt)
				.ToListAsync();
			foreach (var a in rows)
			{
				items.Add(new ArchivedItemDto
				{
					CategoryKey = "Activities",
					CategoryLabel = "Activities",
					RecordId = a.ActivityId,
					RecordCode = $"ACT-{a.ActivityId:D3}",
					Title = a.Subject,
					Details = $"{a.ActivityType} | {a.Description ?? ""}".Trim(' ', '|'),
					RecordDate = a.CreatedAt
				});
			}
		}

		if (wantAll || filter.Equals("FollowUps", StringComparison.OrdinalIgnoreCase))
		{
			var rows = await db.FollowUps.AsNoTracking()
				.Where(f => f.Status == "Archived")
				.OrderByDescending(f => f.CreatedAt)
				.ToListAsync();
			foreach (var f in rows)
			{
				items.Add(new ArchivedItemDto
				{
					CategoryKey = "FollowUps",
					CategoryLabel = "Follow-ups",
					RecordId = f.FollowUpId,
					RecordCode = $"FU-{f.FollowUpId:D3}",
					Title = f.Subject,
					Details = $"Scheduled {f.ScheduledDate:yyyy-MM-dd}",
					RecordDate = f.CreatedAt
				});
			}
		}

		if (wantAll || filter.Equals("Feedback", StringComparison.OrdinalIgnoreCase))
		{
			var rows = await db.CustomerFeedbacks.AsNoTracking()
				.Include(fb => fb.Customer)
				.Where(fb => !fb.IsActive)
				.OrderByDescending(fb => fb.CreatedAt)
				.ToListAsync();
			foreach (var fb in rows)
			{
				items.Add(new ArchivedItemDto
				{
					CategoryKey = "Feedback",
					CategoryLabel = "Customer Feedback",
					RecordId = fb.FeedbackId,
					RecordCode = $"FB-{fb.FeedbackId:D3}",
					Title = $"{fb.Customer?.CustomerName ?? "Customer"} ({fb.Rating}/5)",
					Details = string.IsNullOrWhiteSpace(fb.Comments) ? fb.FeedbackType : fb.Comments,
					RecordDate = fb.FeedbackDate
				});
			}
		}

		if (wantAll || filter.Equals("Bookings", StringComparison.OrdinalIgnoreCase))
		{
			var rows = await db.Bookings.AsNoTracking()
				.Include(b => b.Customer)
				.Include(b => b.Service)
				.Where(b => b.BookingStatus == "Cancelled")
				.OrderByDescending(b => b.BookingDate)
				.Take(100)
				.ToListAsync();
			foreach (var b in rows)
			{
				items.Add(new ArchivedItemDto
				{
					CategoryKey = "Bookings",
					CategoryLabel = "Cancelled Bookings",
					RecordId = b.BookingId,
					RecordCode = b.BookingCode,
					Title = $"{b.Customer?.CustomerName ?? "Customer"} - {b.Service?.ServiceName ?? "Wash"}",
					Details = $"PHP {b.TotalAmount:N2} | {b.BookingDate:yyyy-MM-dd HH:mm}",
					RecordDate = b.BookingDate
				});
			}
		}

		return Ok(items.OrderByDescending(x => x.RecordDate).ToList());
	}

	[HttpPost("archive/{categoryKey}/{id}/restore")]
	public async Task<IActionResult> RestoreArchivedItem(string categoryKey, int id)
	{
		TenantAccessResult access = await ValidateAccessAsync(null, "TenantAdmin", "Admin");
		if (!access.IsAuthorized)
		{
			return access.ErrorResult;
		}

		int companyId = access.CompanyId;
		using TenantCrmDbContext db = await _tenantFactory.CreateDbContextAsync(companyId);
		await EnsureTenantSchemaAsync(db, companyId);

		string key = (categoryKey ?? string.Empty).Trim();
		string restoredLabel = string.Empty;

		switch (key.ToLowerInvariant())
		{
			case "services":
				var svc = await db.Services.FindAsync(id);
				if (svc == null) return NotFound(new { message = "Service not found." });
				svc.IsActive = true;
				restoredLabel = $"Service '{svc.ServiceName}'";
				break;

			case "teamstaff":
				var emp = await db.Employees.FindAsync(id);
				if (emp == null) return NotFound(new { message = "Staff member not found." });
				emp.IsActive = true;
				restoredLabel = $"Staff '{emp.EmployeeName}'";
				break;

			case "customers":
				var cust = await db.Customers.FindAsync(id);
				if (cust == null) return NotFound(new { message = "Customer not found." });
				cust.IsActive = true;
				restoredLabel = $"Customer '{cust.CustomerName}'";
				break;

			case "promotions":
				var promo = await db.Promotions.FindAsync(id);
				if (promo == null) return NotFound(new { message = "Promotion not found." });
				promo.IsActive = true;
				restoredLabel = $"Promotion '{promo.PromoCode}'";
				break;

			case "leads":
				var lead = await db.Leads.FindAsync(id);
				if (lead == null) return NotFound(new { message = "Lead not found." });
				lead.Status = "New";
				lead.UpdatedAt = DateTime.UtcNow;
				restoredLabel = $"Lead '{lead.CustomerName}'";
				break;

			case "activities":
				var act = await db.Activities.FindAsync(id);
				if (act == null) return NotFound(new { message = "Activity not found." });
				act.Status = "Pending";
				restoredLabel = $"Activity '{act.Subject}'";
				break;

			case "followups":
				var fu = await db.FollowUps.FindAsync(id);
				if (fu == null) return NotFound(new { message = "Follow-up not found." });
				fu.Status = "Scheduled";
				restoredLabel = $"Follow-up '{fu.Subject}'";
				break;

			case "feedback":
				var fb = await db.CustomerFeedbacks.FindAsync(id);
				if (fb == null) return NotFound(new { message = "Feedback not found." });
				fb.IsActive = true;
				restoredLabel = $"Feedback #{fb.FeedbackId}";
				break;

			case "bookings":
				var booking = await db.Bookings.FindAsync(id);
				if (booking == null) return NotFound(new { message = "Booking not found." });
				booking.BookingStatus = "Pending";
				restoredLabel = $"Booking '{booking.BookingCode}'";
				break;

			default:
				return BadRequest(new { message = $"Unknown archive category '{categoryKey}'." });
		}

		await db.SaveChangesAsync();

		try
		{
			await _auditService.LogActionAsync(
				User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "TenantAdmin",
				User.FindFirstValue(ClaimTypes.Email) ?? "admin@carwashcrm.com",
				"Archive Restored",
				$"{key}/{id}",
				"Success",
				$"Restored {restoredLabel} from Archive Center.",
				HttpContext.Connection.RemoteIpAddress?.ToString() ?? "Unknown");
		}
		catch
		{
		}

		return Ok(new
		{
			success = true,
			message = $"{restoredLabel} has been restored to active records."
		});
	}
}
