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
public class PromotionsController : TenantControllerBase
{
	public PromotionsController(
		ITenantDbContextFactory tenantFactory,
		MasterCrmDbContext masterContext,
		IAuditService auditService,
		ISubscriptionEntitlementService entitlements,
		UserManager<IdentityUser> userManager)
		: base(tenantFactory, masterContext, auditService, entitlements, userManager)
	{
	}

	[HttpGet("promotions")]
	public async Task<IActionResult> GetPromotions()
	{
		TenantAccessResult access = await ValidateAccessAsync("PromotionOffers");
		if (!access.IsAuthorized)
		{
			return access.ErrorResult;
		}
		int companyId = access.CompanyId;
		using TenantCrmDbContext db = await _tenantFactory.CreateDbContextAsync(companyId);
		await EnsureTenantSchemaAsync(db, companyId);
		return Ok(await (from p in db.Promotions.AsNoTracking() where p.IsActive
			orderby p.CreatedAt descending
			select p).ToListAsync());
	}

	[HttpPost("promotions")]
	public async Task<IActionResult> CreatePromotion([FromBody] CreatePromotionDto dto)
	{
		TenantAccessResult access = await ValidateAccessAsync("PromotionOffers", "TenantAdmin", "Admin", "Manager");
		if (!access.IsAuthorized)
		{
			return access.ErrorResult;
		}
		int companyId = access.CompanyId;
		using TenantCrmDbContext db = await _tenantFactory.CreateDbContextAsync(companyId);
		await EnsureTenantSchemaAsync(db, companyId);
		string promoCodeUpper = dto.PromoCode.Trim().ToUpperInvariant();
		if (await db.Promotions.AnyAsync((Promotion p) => p.PromoCode == promoCodeUpper))
		{
			return BadRequest(new
			{
				message = "Promo code '" + promoCodeUpper + "' already exists. Please choose a unique code."
			});
		}
		Promotion promo = new Promotion
		{
			PromoCode = promoCodeUpper,
			Title = dto.Title.Trim(),
			Description = dto.Description,
			DiscountType = (string.IsNullOrWhiteSpace(dto.DiscountType) ? "Percentage" : dto.DiscountType),
			DiscountValue = dto.DiscountValue,
			StartDate = dto.StartDate,
			EndDate = dto.EndDate,
			MinInactiveDays = Math.Max(0, dto.MinInactiveDays),
			IsActive = true,
			CreatedAt = DateTime.UtcNow
		};
		db.Promotions.Add(promo);
		await db.SaveChangesAsync();
		return Ok(new
		{
			success = true,
			promotionId = promo.PromotionId,
			message = "Promotion created successfully."
		});
	}

	[HttpPut("promotions/{id}/toggle")]
	public async Task<IActionResult> TogglePromotionStatus(int id)
	{
		TenantAccessResult access = await ValidateAccessAsync("PromotionOffers", "TenantAdmin", "Admin", "Manager");
		if (!access.IsAuthorized)
		{
			return access.ErrorResult;
		}
		int companyId = access.CompanyId;
		using TenantCrmDbContext db = await _tenantFactory.CreateDbContextAsync(companyId);
		await EnsureTenantSchemaAsync(db, companyId);
		Promotion promo = await db.Promotions.FindAsync(id);
		if (promo == null)
		{
			return NotFound(new
			{
				message = "Promotion not found."
			});
		}
		promo.IsActive = !promo.IsActive;
		await db.SaveChangesAsync();
		return Ok(new
		{
			success = true,
			isActive = promo.IsActive,
			message = "Promotion is now " + (promo.IsActive ? "Active" : "Inactive") + "."
		});
	}

	[HttpPut("promotions/{id}")]
	public async Task<IActionResult> UpdatePromotion(int id, [FromBody] CreatePromotionDto dto)
	{
		TenantAccessResult access = await ValidateAccessAsync("PromotionOffers", "TenantAdmin", "Admin", "Manager");
		if (!access.IsAuthorized)
		{
			return access.ErrorResult;
		}
		int companyId = access.CompanyId;
		using TenantCrmDbContext db = await _tenantFactory.CreateDbContextAsync(companyId);
		await EnsureTenantSchemaAsync(db, companyId);
		Promotion promo = await db.Promotions.FindAsync(id);
		if (promo == null)
		{
			return NotFound(new
			{
				message = "Promotion not found."
			});
		}
		promo.Title = dto.Title.Trim();
		promo.Description = dto.Description;
		promo.DiscountType = (string.IsNullOrWhiteSpace(dto.DiscountType) ? "Percentage" : dto.DiscountType);
		promo.DiscountValue = dto.DiscountValue;
		promo.StartDate = dto.StartDate;
		promo.EndDate = dto.EndDate;
		promo.MinInactiveDays = Math.Max(0, dto.MinInactiveDays);
		await db.SaveChangesAsync();
		return Ok(new
		{
			success = true,
			message = "Promotion updated successfully."
		});
	}

	[HttpDelete("promotions/{id}")]
	public async Task<IActionResult> DeletePromotion(int id)
	{
		TenantAccessResult access = await ValidateAccessAsync("PromotionOffers", "TenantAdmin", "Admin", "Manager");
		if (!access.IsAuthorized)
		{
			return access.ErrorResult;
		}
		int companyId = access.CompanyId;
		using TenantCrmDbContext db = await _tenantFactory.CreateDbContextAsync(companyId);
		await EnsureTenantSchemaAsync(db, companyId);
		Promotion promo = await db.Promotions.FindAsync(id);
		if (promo == null)
		{
			return NotFound(new
			{
				message = "Promotion not found."
			});
		}
		promo.IsActive = false;
		await db.SaveChangesAsync();
		return Ok(new
		{
			success = true,
			message = "Promotion archived (marked Inactive) for audit history."
		});
	}

	[HttpGet("promotions/{id}/eligible-customers")]
	public async Task<IActionResult> GetPromotionEligibleCustomers(int id)
	{
		TenantAccessResult access = await ValidateAccessAsync("PromotionOffers", "TenantAdmin", "Admin", "Manager");
		if (!access.IsAuthorized)
		{
			return access.ErrorResult;
		}
		int companyId = access.CompanyId;
		using TenantCrmDbContext db = await _tenantFactory.CreateDbContextAsync(companyId);
		await EnsureTenantSchemaAsync(db, companyId);
		Promotion promo = await db.Promotions.AsNoTracking().FirstOrDefaultAsync((Promotion p) => p.PromotionId == id);
		if (promo == null)
		{
			return NotFound(new
			{
				message = "Promotion not found."
			});
		}
		DateTime now = DateTime.UtcNow;
		DateTime cooldownCutoff = now.AddDays(-15.0);
		List<Customer> customers = await db.Customers.Where((Customer c) => c.IsActive).AsNoTracking().ToListAsync();
		Dictionary<int, DateTime> bookingDict = (await (from b in db.Bookings
			group b by b.CustomerId into g
			select new
			{
				CustomerId = g.Key,
				LastDate = g.Max((Booking b) => b.BookingDate)
			}).ToListAsync()).ToDictionary(x => x.CustomerId, x => x.LastDate);
		List<FollowUp> recentFollowUps = await db.FollowUps.Where((FollowUp f) => f.CustomerId != (int?)null).AsNoTracking().ToListAsync();
		List<object> eligible = new List<object>();
		foreach (Customer cust in customers)
		{
			DateTime lastVisit = (bookingDict.TryGetValue(cust.CustomerId, out var lb) ? lb : cust.CreatedAt);
			int inactiveDays = Math.Max(0, (int)(now - lastVisit).TotalDays);
			if (inactiveDays >= promo.MinInactiveDays)
			{
				List<FollowUp> custFUs = (from f in recentFollowUps
					where f.CustomerId == cust.CustomerId
					orderby f.CreatedAt descending
					select f).ToList();
				FollowUp openFU = custFUs.FirstOrDefault((FollowUp f) => IsOpenFollowUpStatus(f.Status));
				bool inCooldown = custFUs.Any((FollowUp f) => f.CreatedAt >= cooldownCutoff);
				eligible.Add(new
				{
					customerId = cust.CustomerId,
					customerCode = cust.CustomerCode,
					customerName = cust.CustomerName,
					phone = (cust.ContactNumber ?? ""),
					email = (cust.EmailAddress ?? ""),
					lastVisit = lastVisit.ToString("MMM dd, yyyy"),
					inactiveDays = inactiveDays,
					hasOpenFollowUp = (openFU != null),
					openFollowUpStatus = (openFU?.Status ?? (inCooldown ? "Cooldown (<15d)" : "Eligible")),
					inCooldown = inCooldown
				});
			}
		}
		return Ok(new
		{
			promotionId = promo.PromotionId,
			promoCode = promo.PromoCode,
			title = promo.Title,
			minInactiveDays = promo.MinInactiveDays,
			eligibleCount = eligible.Count,
			customers = eligible
		});
	}

	[HttpPost("promotions/{id}/generate-followups")]
	public async Task<IActionResult> GeneratePromoFollowUps(int id, [FromBody] GeneratePromoFollowUpDto? dto)
	{
		TenantAccessResult access = await ValidateAccessAsync("PromotionOffers", "TenantAdmin", "Admin", "Manager");
		if (!access.IsAuthorized)
		{
			return access.ErrorResult;
		}
		int companyId = access.CompanyId;
		using TenantCrmDbContext db = await _tenantFactory.CreateDbContextAsync(companyId);
		await EnsureTenantSchemaAsync(db, companyId);
		Promotion promo = await db.Promotions.AsNoTracking().FirstOrDefaultAsync((Promotion p) => p.PromotionId == id);
		if (promo == null)
		{
			return NotFound(new
			{
				message = "Promotion not found."
			});
		}
		DateTime now = DateTime.UtcNow;
		DateTime cooldownCutoff = now.AddDays(-15.0);
		IQueryable<Customer> custQuery = db.Customers.Where((Customer c) => c.IsActive);
		if ((dto?.CustomerId.HasValue ?? false) && dto.CustomerId.Value > 0)
		{
			custQuery = custQuery.Where((Customer c) => c.CustomerId == dto.CustomerId.Value);
		}
		List<Customer> customers = await custQuery.ToListAsync();
		Dictionary<int, DateTime> bookingDict = (await (from b in db.Bookings
			group b by b.CustomerId into g
			select new
			{
				CustomerId = g.Key,
				LastDate = g.Max((Booking b) => b.BookingDate)
			}).ToListAsync()).ToDictionary(x => x.CustomerId, x => x.LastDate);
		List<FollowUp> existingFUs = await db.FollowUps.Where((FollowUp f) => f.CustomerId != (int?)null).AsNoTracking().ToListAsync();
		int createdCount = 0;
		int skippedCount = 0;
		string offerText = $"Offer promo '{promo.Title}' ({promo.PromoCode})";
		foreach (Customer cust in customers)
		{
			DateTime lastVisit = (bookingDict.TryGetValue(cust.CustomerId, out var lb) ? lb : cust.CreatedAt);
			int inactiveDays = Math.Max(0, (int)(now - lastVisit).TotalDays);
			if (inactiveDays < promo.MinInactiveDays)
			{
				skippedCount++;
				continue;
			}
			if (existingFUs.Any((FollowUp f) => f.CustomerId == cust.CustomerId && (IsOpenFollowUpStatus(f.Status) || f.CreatedAt >= cooldownCutoff)))
			{
				skippedCount++;
				continue;
			}
			db.FollowUps.Add(new FollowUp
			{
				Subject = $"Promo Outreach: {promo.PromoCode} ({inactiveDays}d inactive)",
				Notes = $"Customer last visited {inactiveDays} days ago ({lastVisit:MMM dd, yyyy}). Recommendation: {offerText}",
				CustomerId = cust.CustomerId,
				ScheduledDate = now,
				Status = "Pending",
				CreatedAt = now
			});
			createdCount++;
		}
		if (createdCount > 0)
		{
			await db.SaveChangesAsync();
		}
		return Ok(new
		{
			success = true,
			createdCount = createdCount,
			skippedCount = skippedCount,
			message = ((createdCount > 0) ? ($"Created {createdCount} follow-up(s) for promo '{promo.PromoCode}'." + ((skippedCount > 0) ? $" ({skippedCount} skipped due to active follow-up or 15-day cooldown.)" : "")) : $"No new follow-ups created ({skippedCount} customer(s) already have an open follow-up or are within the 15-day cooldown).")
		});
	}

}