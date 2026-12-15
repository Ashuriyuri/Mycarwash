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
public class CustomersAndLoyaltyController : TenantControllerBase
{
	public CustomersAndLoyaltyController(
		ITenantDbContextFactory tenantFactory,
		MasterCrmDbContext masterContext,
		IAuditService auditService,
		ISubscriptionEntitlementService entitlements,
		UserManager<IdentityUser> userManager)
		: base(tenantFactory, masterContext, auditService, entitlements, userManager)
	{
	}

	[HttpGet("customers")]
	public async Task<IActionResult> GetCustomers([FromQuery] string? search, [FromQuery] int? branchId = null)
	{
		TenantAccessResult access = await ValidateAccessAsync("CustomerRecords");
		if (!access.IsAuthorized)
		{
			return access.ErrorResult;
		}
		int companyId = access.CompanyId;
		using TenantCrmDbContext db = await _tenantFactory.CreateDbContextAsync(companyId);
		await EnsureTenantSchemaAsync(db, companyId);
		int? scopedBranchId = await ResolveTenantBranchScopeAsync(db, branchId);
		IQueryable<Customer> query = db.Customers.Include((Customer c) => c.Branch).AsNoTracking().Where((Customer c) => c.IsActive);
		if (scopedBranchId.HasValue) query = query.Where((Customer c) => c.BranchId == scopedBranchId.Value);
		if (!string.IsNullOrWhiteSpace(search))
		{
			query = query.Where((Customer c) => c.CustomerName.Contains(search) || c.CustomerCode.Contains(search) || (c.ContactNumber != null && c.ContactNumber.Contains(search)) || (c.Address != null && c.Address.Contains(search)));
		}
		List<Customer> rawCustomers = await query.OrderByDescending((Customer c) => c.CreatedAt).ToListAsync();
		var byCust = (from b in await (from b in db.Bookings.Include((Booking b) => b.Payments).AsNoTracking()
				where b.BookingStatus == "Completed" && b.Payments.Any((Payment p) => p.PaymentStatus == "Paid")
				select new { b.CustomerId, b.TotalAmount, b.BookingDate }).ToListAsync()
			group b by b.CustomerId).ToDictionary(g => g.Key, g => g.ToList());
		HashSet<int> hashSet = ((!access.EnabledModules.Contains("ActivitiesFollowUps")) ? new HashSet<int>() : (await (from f in db.FollowUps.AsNoTracking()
			where f.CustomerId != (int?)null && (f.Status == "Pending" || f.Status == "Scheduled" || f.Status == "Returned - Booking Made" || f.Status == "Returned - Checked In")
			select f.CustomerId.Value).Distinct().ToListAsync()).ToHashSet());
		HashSet<int> activeFollowUpCusts = hashSet;
		DateTime now = DateTime.UtcNow;
		var list = rawCustomers.Select((Customer c) =>
		{
			byCust.TryGetValue(c.CustomerId, out var value);
			int num = value?.Count ?? 0;
			decimal verifiedSpend = value?.Sum(x => x.TotalAmount) ?? 0m;
			DateTime? dateTime = ((value != null && value.Count > 0) ? new DateTime?(value.Max(x => x.BookingDate)) : ((DateTime?)null));
			int num2 = (dateTime.HasValue ? Math.Max(0, (int)(now - dateTime.Value).TotalDays) : Math.Max(0, (int)(now - c.CreatedAt).TotalDays));
			string text = ComputeCustomerLifecycleStage(num, verifiedSpend, num2, activeFollowUpCusts.Contains(c.CustomerId));
			return new
			{
				CustomerId = c.CustomerId,
				CustomerCode = c.CustomerCode,
				CustomerName = c.CustomerName,
				FullName = c.CustomerName,
				ContactNumber = c.ContactNumber,
				PhoneNumber = c.ContactNumber,
				EmailAddress = c.EmailAddress,
				Email = c.EmailAddress,
				Address = c.Address,
				BranchId = c.BranchId,
				BranchName = (c.Branch != null ? c.Branch.BranchName : ""),
				VisitCount = num,
				VerifiedSpend = verifiedSpend,
				DaysSinceLastVisit = num2,
				LifecycleStage = text,
				LoyaltyTier = text,
				IsActive = c.IsActive,
				CreatedAt = c.CreatedAt
			};
		}).ToList();
		return Ok(list);
	}

	[HttpGet("customers/check-duplicate")]
	public async Task<IActionResult> CheckCustomerDuplicate([FromQuery] string? phone, [FromQuery] string? email)
	{
		TenantAccessResult access = await ValidateAccessAsync("CustomerRecords");
		if (!access.IsAuthorized)
		{
			return access.ErrorResult;
		}
		int companyId = access.CompanyId;
		using TenantCrmDbContext db = await _tenantFactory.CreateDbContextAsync(companyId);
		phone = phone?.Trim();
		email = email?.Trim();
		var matches = await (from c in db.Customers.AsNoTracking()
			where c.IsActive && ((!string.IsNullOrEmpty(phone) && c.ContactNumber == phone) || (!string.IsNullOrEmpty(email) && c.EmailAddress == email))
			select new { c.CustomerId, c.CustomerCode, c.CustomerName, c.ContactNumber, c.EmailAddress }).ToListAsync();
		return Ok(new
		{
			hasDuplicate = (matches.Count > 0),
			matches = matches
		});
	}

	[HttpGet("customers/{id}/open-followups")]
	public async Task<IActionResult> GetCustomerOpenFollowUps(int id)
	{
		TenantAccessResult access = await ValidateAccessAsync("Bookings");
		if (!access.IsAuthorized)
		{
			return access.ErrorResult;
		}
		int companyId = access.CompanyId;
		using TenantCrmDbContext db = await _tenantFactory.CreateDbContextAsync(companyId);
		await EnsureTenantSchemaAsync(db, companyId);
		Customer cust = await db.Customers.AsNoTracking().FirstOrDefaultAsync((Customer c) => c.CustomerId == id);
		if (cust == null)
		{
			return NotFound();
		}
		DateTime lastVisit = (await ((IQueryable<Booking>)(from b in db.Bookings
			where b.CustomerId == id && b.BookingStatus != "Cancelled"
			orderby b.BookingDate descending
			select b)).Select((Expression<Func<Booking, DateTime?>>)((Booking b) => b.BookingDate)).FirstOrDefaultAsync()) ?? cust.CreatedAt;
		int inactiveDays = Math.Max(0, (int)(DateTime.UtcNow - lastVisit).TotalDays);
		bool hasFollowUps = access.EnabledModules.Contains("ActivitiesFollowUps");
		bool hasReferrals = access.EnabledModules.Contains("CustomerReferrals");
		bool hasLoyalty = access.EnabledModules.Contains("BIAnalytics") || access.EnabledModules.Contains("PromotionOffers");
		List<object> list = ((!hasFollowUps) ? new List<object>() : (await (from f in db.FollowUps
			where f.CustomerId == (int?)id && (f.Status == "Pending" || f.Status == "Scheduled" || f.Status == "Returned - Booking Made" || f.Status == "Returned - Checked In")
			orderby f.CreatedAt descending
			select new { f.FollowUpId, f.Subject, f.Notes, f.Status, f.CreatedAt }).ToListAsync()).Cast<object>().ToList());
		List<object> openFollowUps = list;
		List<object> qualifiedReferrals = new List<object>();
		int num = (hasLoyalty ? (await ComputeCustomerLoyaltyBalanceAsync(db, id)) : 0);
		int loyaltyPointsBalance = num;
		return Ok(new
		{
			customerId = id,
			customerName = cust.CustomerName,
			lastVisit = lastVisit.ToString("MMM dd, yyyy"),
			inactiveDays = inactiveDays,
			openFollowUps = openFollowUps,
			qualifiedReferrals = qualifiedReferrals,
			loyaltyPointsBalance = loyaltyPointsBalance,
			loyaltyRedeemUnitPoints = 20,
			loyaltyRedeemUnitPhp = 50m,
			referralDiscountPhp = 50m
		});
	}

	[HttpGet("customers/{id}/details")]
	public async Task<IActionResult> GetCustomerDetails(int id)
	{
		TenantAccessResult access = await ValidateAccessAsync("CustomerRecords");
		if (!access.IsAuthorized)
		{
			return access.ErrorResult;
		}
		int companyId = access.CompanyId;
		using TenantCrmDbContext db = await _tenantFactory.CreateDbContextAsync(companyId);
		Customer customer = await db.Customers.FindAsync(id);
		if (customer == null)
		{
			return NotFound(new
			{
				message = "Customer not found."
			});
		}
		var bookings = await (from b in db.Bookings.Include((Booking b) => b.Service).Include((Booking b) => b.Payments)
			where b.CustomerId == id
			orderby b.BookingDate descending
			select new
			{
				BookingId = b.BookingId,
				BookingCode = b.BookingCode,
				ServiceName = ((b.Service != null) ? b.Service.ServiceName : "Wash Service"),
				TotalAmount = b.TotalAmount,
				BookingStatus = b.BookingStatus,
				PaymentStatus = (b.Payments.Select((Payment p) => (p.PaymentStatus == "Paid") ? "Paid" : "Unpaid").FirstOrDefault() ?? "Unpaid"),
				BookingDate = b.BookingDate
			}).ToListAsync();
		List<object> list = ((!access.EnabledModules.Contains("ManageLeads")) ? new List<object>() : (await ((IQueryable<object>)(from l in db.Leads
			where l.ConvertedCustomerId == (int?)id || (customer.ContactNumber != null && l.ContactNumber == customer.ContactNumber)
			orderby l.CreatedAt descending
			select new { l.LeadId, l.LeadCode, l.CustomerName, l.LeadSource, l.Status, l.CreatedAt })).ToListAsync(default(CancellationToken))));
		List<object> leads = list;
		List<object> list2 = ((!access.EnabledModules.Contains("ActivitiesFollowUps")) ? new List<object>() : (await ((IQueryable<object>)(from a in db.Activities
			where a.CustomerId == (int?)id
			orderby a.CreatedAt descending
			select new { a.ActivityId, a.ActivityType, a.Subject, a.Status, a.DueDate, a.CreatedAt })).ToListAsync(default(CancellationToken))));
		List<object> activities = list2;
		var feedbacks = await (from f in db.CustomerFeedbacks
			where f.CustomerId == id && f.IsActive
			orderby f.CreatedAt descending
			select new { f.FeedbackId, f.FeedbackType, f.Rating, f.Comments, f.CreatedAt }).ToListAsync();
		List<object> list3 = new List<object>();
		List<object> referrals = list3;
		var qualifyingList = bookings.Where(b => b.BookingStatus == "Completed" && b.PaymentStatus == "Paid").ToList();
		int visitCount = qualifyingList.Count;
		decimal verifiedSpend = qualifyingList.Sum(b => b.TotalAmount);
		DateTime? lastQualVisit = ((qualifyingList.Count > 0) ? new DateTime?(qualifyingList.Max(b => b.BookingDate)) : ((DateTime?)null));
		int daysSinceQual = (lastQualVisit.HasValue ? Math.Max(0, (int)(DateTime.UtcNow - lastQualVisit.Value).TotalDays) : Math.Max(0, (int)(DateTime.UtcNow - customer.CreatedAt).TotalDays));
		bool flag = access.EnabledModules.Contains("ActivitiesFollowUps");
		bool flag2 = flag;
		if (flag2)
		{
			flag2 = await db.FollowUps.AnyAsync((FollowUp f) => f.CustomerId == (int?)id && (f.Status == "Pending" || f.Status == "Scheduled" || f.Status == "Returned - Booking Made" || f.Status == "Returned - Checked In"));
		}
		bool hasOpenFu = flag2;
		string lifecycleStage = ComputeCustomerLifecycleStage(visitCount, verifiedSpend, daysSinceQual, hasOpenFu);
		return Ok(new
		{
			customer = customer,
			visitCount = visitCount,
			verifiedSpend = verifiedSpend,
			lifecycleStage = lifecycleStage,
			loyaltyTier = lifecycleStage,
			bookings = bookings,
			leads = leads,
			activities = activities,
			feedbacks = feedbacks,
			referrals = referrals
		});
	}

	[HttpPost("customers")]
	public async Task<IActionResult> CreateCustomer([FromBody] CustomerDto dto)
	{
		TenantAccessResult access = await ValidateAccessAsync("CustomerRecords");
		if (!access.IsAuthorized)
		{
			return access.ErrorResult;
		}
		int companyId = access.CompanyId;
		using TenantCrmDbContext db = await _tenantFactory.CreateDbContextAsync(companyId);
		string cleanPhone = dto.ContactNumber?.Trim() ?? string.Empty;
		if (!string.IsNullOrWhiteSpace(cleanPhone))
		{
			Customer existingByPhone = await db.Customers.AsNoTracking()
				.FirstOrDefaultAsync((Customer c) => c.IsActive && c.ContactNumber == cleanPhone);
			if (existingByPhone != null)
			{
				return BadRequest(new
				{
					message = $"A customer with phone '{cleanPhone}' already exists: {existingByPhone.CustomerName} ({existingByPhone.CustomerCode}). Please reuse the existing customer profile to keep wash history and loyalty points accurate."
				});
			}
		}
		string code = dto.CustomerCode;
		if (string.IsNullOrWhiteSpace(code))
		{
			code = await GenerateUniqueCodeAsync(db.Customers.Select((Customer c) => c.CustomerCode), "CUST-");
		}
		Customer customer = new Customer
		{
			CustomerCode = code,
			CustomerName = dto.CustomerName.Trim(),
			ContactNumber = (dto.ContactNumber?.Trim() ?? string.Empty),
			EmailAddress = (dto.EmailAddress?.Trim() ?? string.Empty),
			Address = (dto.Address?.Trim() ?? string.Empty),
			IsActive = true,
			CreatedAt = DateTime.UtcNow
		};
		db.Customers.Add(customer);
		await db.SaveChangesAsync();
		return Ok(new
		{
			success = true,
			customerId = customer.CustomerId,
			customerCode = customer.CustomerCode,
			message = "Customer created successfully."
		});
	}

	[HttpPut("customers/{id}")]
	public async Task<IActionResult> UpdateCustomer(int id, [FromBody] CustomerDto dto)
	{
		TenantAccessResult access = await ValidateAccessAsync("CustomerRecords", "TenantAdmin", "Admin", "Manager");
		if (!access.IsAuthorized)
		{
			return access.ErrorResult;
		}
		int companyId = access.CompanyId;
		using TenantCrmDbContext db = await _tenantFactory.CreateDbContextAsync(companyId);
		Customer customer = await db.Customers.FindAsync(id);
		if (customer == null)
		{
			return NotFound(new
			{
				message = "Customer not found."
			});
		}
		customer.CustomerName = dto.CustomerName.Trim();
		customer.ContactNumber = dto.ContactNumber?.Trim() ?? string.Empty;
		customer.EmailAddress = dto.EmailAddress?.Trim() ?? string.Empty;
		customer.Address = dto.Address?.Trim() ?? string.Empty;
		await db.SaveChangesAsync();
		return Ok(new
		{
			success = true,
			message = "Customer updated successfully."
		});
	}

	[HttpDelete("customers/{id}")]
	[Authorize(Roles = "SuperAdmin,TenantAdmin,Admin,Manager")]
	public async Task<IActionResult> ArchiveCustomer(int id)
	{
		TenantAccessResult access = await ValidateAccessAsync("CustomerRecords", "TenantAdmin", "Admin", "Manager");
		if (!access.IsAuthorized)
		{
			return access.ErrorResult;
		}
		int companyId = access.CompanyId;
		using TenantCrmDbContext db = await _tenantFactory.CreateDbContextAsync(companyId);
		Customer customer = await db.Customers.FindAsync(id);
		if (customer == null)
		{
			return NotFound(new
			{
				message = "Customer not found."
			});
		}
		customer.IsActive = false;
		await db.SaveChangesAsync();
		return Ok(new
		{
			success = true,
			message = "Customer safely archived without deleting records."
		});
	}


	[HttpGet("crm/loyalty-segments")]
	public async Task<IActionResult> GetLoyaltyAndSegments([FromQuery] string? segment = null)
	{
		TenantAccessResult access = await ValidateAccessAsync("BIAnalytics", "TenantAdmin", "Admin", "Manager");
		if (!access.IsAuthorized)
		{
			return access.ErrorResult;
		}
		int companyId = access.CompanyId;
		using TenantCrmDbContext db = await _tenantFactory.CreateDbContextAsync(companyId);
		await EnsureTenantSchemaAsync(db, companyId);
		List<CustomerCrmSnapshot> all = await BuildCustomerCrmSnapshotsAsync(db);
		List<CustomerCrmSnapshot> filtered = ((!string.IsNullOrWhiteSpace(segment) && !segment.Equals("All", StringComparison.OrdinalIgnoreCase)) ? all.Where((CustomerCrmSnapshot c) => c.Segment.Equals(segment, StringComparison.OrdinalIgnoreCase)).ToList() : all);
		var recentTxs = await (from t in (from t in db.CustomerLoyaltyTransactions.Include((CustomerLoyaltyTransaction t) => t.Customer).AsNoTracking()
				orderby t.CreatedAt descending
				select t).Take(30)
			select new
			{
				TransactionId = t.TransactionId,
				CustomerId = t.CustomerId,
				CustomerName = ((t.Customer != null) ? t.Customer.CustomerName : "Customer"),
				PointsDelta = t.PointsDelta,
				TransactionType = t.TransactionType,
				RewardTitle = t.RewardTitle,
				Notes = t.Notes,
				CreatedByEmail = t.CreatedByEmail,
				CreatedAt = t.CreatedAt
			}).ToListAsync();
		int loyalCount = Enumerable.Count(all, (CustomerCrmSnapshot c) => c.Segment == "Loyal Customer");
		int returningCount = Enumerable.Count(all, (CustomerCrmSnapshot c) => c.Segment == "Returning Customer");
		int firstTimeCount = Enumerable.Count(all, (CustomerCrmSnapshot c) => c.Segment == "First-Time Customer");
		int newCount = Enumerable.Count(all, (CustomerCrmSnapshot c) => c.Segment == "New Customer");
		int inactiveCount = Enumerable.Count(all, (CustomerCrmSnapshot c) => c.Segment == "Inactive / At-Risk");
		int winBackCount = Enumerable.Count(all, (CustomerCrmSnapshot c) => c.Segment == "Win-Back / Retention");
		return Ok(new
		{
			summary = new
			{
				totalCustomers = all.Count,
				loyalCount = loyalCount,
				returningCount = returningCount,
				firstTimeCount = firstTimeCount,
				newCount = newCount,
				inactiveCount = inactiveCount,
				winBackCount = winBackCount,
				vipCount = loyalCount,
				regularCount = returningCount + firstTimeCount,
				atRiskCount = inactiveCount,
				dormantCount = winBackCount,
				totalPointsIssued = all.Sum((CustomerCrmSnapshot c) => c.PointsEarned + c.PointsBonus),
				totalPointsAvailable = all.Sum((CustomerCrmSnapshot c) => c.PointsBalance)
			},
			customers = filtered,
			recentTransactions = recentTxs
		});
	}

	[HttpPost("crm/loyalty/{customerId}/redeem")]
	public async Task<IActionResult> RedeemLoyaltyPoints(int customerId, [FromBody] LoyaltyPointActionDto dto)
	{
		TenantAccessResult access = await ValidateAccessAsync("BIAnalytics", "TenantAdmin", "Admin", "Manager");
		if (!access.IsAuthorized)
		{
			return access.ErrorResult;
		}
		int companyId = access.CompanyId;
		if (dto.Points <= 0)
		{
			return BadRequest(new
			{
				message = "Points to redeem must be greater than zero."
			});
		}
		using TenantCrmDbContext db = await _tenantFactory.CreateDbContextAsync(companyId);
		await EnsureTenantSchemaAsync(db, companyId);
		CustomerCrmSnapshot cust = (await BuildCustomerCrmSnapshotsAsync(db)).FirstOrDefault((CustomerCrmSnapshot c) => c.CustomerId == customerId);
		if (cust == null)
		{
			return NotFound(new
			{
				message = "Customer not found."
			});
		}
		if (dto.Points > cust.PointsBalance)
		{
			return BadRequest(new
			{
				message = $"Insufficient balance. {cust.CustomerName} currently has {cust.PointsBalance} pts available."
			});
		}
		string email = User.FindFirstValue("http://schemas.xmlsoap.org/ws/2005/05/identity/claims/emailaddress") ?? "staff@carwashcrm.com";
		db.CustomerLoyaltyTransactions.Add(new CustomerLoyaltyTransaction
		{
			CustomerId = customerId,
			PointsDelta = -dto.Points,
			TransactionType = "Redeem",
			RewardTitle = (string.IsNullOrWhiteSpace(dto.RewardTitle) ? "In-Bay Loyalty Reward" : dto.RewardTitle.Trim()),
			Notes = (dto.Notes?.Trim() ?? "Redeemed at service counter"),
			CreatedByEmail = email,
			CreatedAt = DateTime.UtcNow
		});
		await db.SaveChangesAsync();
		return Ok(new
		{
			success = true,
			newBalance = cust.PointsBalance - dto.Points,
			message = $"Redeemed {dto.Points} pts for {cust.CustomerName} ({dto.RewardTitle})."
		});
	}

	[HttpPost("crm/loyalty/{customerId}/bonus")]
	[Authorize(Roles = "SuperAdmin,TenantAdmin,Admin,Manager")]
	public async Task<IActionResult> AwardBonusLoyaltyPoints(int customerId, [FromBody] LoyaltyPointActionDto dto)
	{
		TenantAccessResult access = await ValidateAccessAsync("BIAnalytics", "TenantAdmin", "Admin", "Manager");
		if (!access.IsAuthorized)
		{
			return access.ErrorResult;
		}
		int companyId = access.CompanyId;
		if (dto.Points <= 0)
		{
			return BadRequest(new
			{
				message = "Bonus points must be greater than zero."
			});
		}
		using TenantCrmDbContext db = await _tenantFactory.CreateDbContextAsync(companyId);
		await EnsureTenantSchemaAsync(db, companyId);
		Customer cust = await db.Customers.FindAsync(customerId);
		if (cust == null)
		{
			return NotFound(new
			{
				message = "Customer not found."
			});
		}
		string email = User.FindFirstValue("http://schemas.xmlsoap.org/ws/2005/05/identity/claims/emailaddress") ?? "admin@carwashcrm.com";
		db.CustomerLoyaltyTransactions.Add(new CustomerLoyaltyTransaction
		{
			CustomerId = customerId,
			PointsDelta = dto.Points,
			TransactionType = "Bonus",
			RewardTitle = (string.IsNullOrWhiteSpace(dto.RewardTitle) ? "Manager Loyalty Bonus" : dto.RewardTitle.Trim()),
			Notes = (dto.Notes?.Trim() ?? "Manual bonus points awarded"),
			CreatedByEmail = email,
			CreatedAt = DateTime.UtcNow
		});
		await db.SaveChangesAsync();
		return Ok(new
		{
			success = true,
			message = $"Awarded +{dto.Points} bonus pts to {cust.CustomerName}."
		});
	}

	private async Task<List<CustomerCrmSnapshot>> ResolveCampaignAudienceAsync(TenantCrmDbContext db, string targetSegment)
	{
		List<CustomerCrmSnapshot> all = await BuildCustomerCrmSnapshotsAsync(db);
		if (string.IsNullOrWhiteSpace(targetSegment) || targetSegment.Equals("All Active", StringComparison.OrdinalIgnoreCase))
		{
			return all;
		}
		if (targetSegment.Equals("Low-Rating Recovery", StringComparison.OrdinalIgnoreCase))
		{
			List<int> lowRatedIds = await (from f in db.CustomerFeedbacks.AsNoTracking()
				where f.Rating <= 3 || f.FeedbackType.Contains("Complaint")
				select f.CustomerId).Distinct().ToListAsync();
			return all.Where((CustomerCrmSnapshot c) => lowRatedIds.Contains(c.CustomerId)).ToList();
		}
		return all.Where((CustomerCrmSnapshot c) => c.Segment.Equals(targetSegment, StringComparison.OrdinalIgnoreCase)).ToList();
	}

	[HttpGet("crm/campaigns")]
	public async Task<IActionResult> GetCampaigns()
	{
		TenantAccessResult access = await ValidateAccessAsync("BIAnalytics", "TenantAdmin", "Admin", "Manager");
		if (!access.IsAuthorized)
		{
			return access.ErrorResult;
		}
		int companyId = access.CompanyId;
		using TenantCrmDbContext db = await _tenantFactory.CreateDbContextAsync(companyId);
		await EnsureTenantSchemaAsync(db, companyId);
		return Ok(await (from c in db.CustomerCampaigns.AsNoTracking()
			orderby c.CreatedAt descending
			select c).ToListAsync());
	}

	[HttpGet("crm/campaigns/preview")]
	public async Task<IActionResult> PreviewCampaignAudience([FromQuery] string segment = "All Active")
	{
		TenantAccessResult access = await ValidateAccessAsync("BIAnalytics", "TenantAdmin", "Admin", "Manager");
		if (!access.IsAuthorized)
		{
			return access.ErrorResult;
		}
		int companyId = access.CompanyId;
		using TenantCrmDbContext db = await _tenantFactory.CreateDbContextAsync(companyId);
		await EnsureTenantSchemaAsync(db, companyId);
		List<CustomerCrmSnapshot> audience = await ResolveCampaignAudienceAsync(db, segment);
		return Ok(new
		{
			segment = segment,
			count = audience.Count,
			sampleCustomers = (from c in audience.Take(6)
				select new { c.CustomerId, c.CustomerName, c.ContactNumber, c.Segment }).ToList()
		});
	}

	[HttpPost("crm/campaigns")]
	[Authorize(Roles = "SuperAdmin,TenantAdmin,Admin,Manager")]
	public async Task<IActionResult> LaunchCampaign([FromBody] CreateCampaignDto dto)
	{
		TenantAccessResult access = await ValidateAccessAsync("BIAnalytics", "TenantAdmin", "Admin", "Manager");
		if (!access.IsAuthorized)
		{
			return access.ErrorResult;
		}
		int companyId = access.CompanyId;
		if (string.IsNullOrWhiteSpace(dto.Title) || string.IsNullOrWhiteSpace(dto.MessageBody))
		{
			return BadRequest(new
			{
				message = "Campaign title and message body are required."
			});
		}
		using TenantCrmDbContext db = await _tenantFactory.CreateDbContextAsync(companyId);
		await EnsureTenantSchemaAsync(db, companyId);
		string targetSegment = (string.IsNullOrWhiteSpace(dto.TargetSegment) ? "All Active" : dto.TargetSegment.Trim());
		List<CustomerCrmSnapshot> audience = await ResolveCampaignAudienceAsync(db, targetSegment);
		string email = User.FindFirstValue("http://schemas.xmlsoap.org/ws/2005/05/identity/claims/emailaddress") ?? "admin@carwashcrm.com";
		CustomerCampaign campaign = new CustomerCampaign
		{
			Title = dto.Title.Trim(),
			TargetSegment = targetSegment,
			Channel = (string.IsNullOrWhiteSpace(dto.Channel) ? "SMS" : dto.Channel.Trim()),
			PromoCode = (string.IsNullOrWhiteSpace(dto.PromoCode) ? null : dto.PromoCode.Trim()),
			MessageBody = dto.MessageBody.Trim(),
			RecipientCount = audience.Count,
			Status = "Sent",
			SentByEmail = email,
			CreatedAt = DateTime.UtcNow
		};
		db.CustomerCampaigns.Add(campaign);
		int followUpsCreated = 0;
		if (dto.CreateFollowUps && audience.Count > 0)
		{
			List<int> openCustIds = await (from f in db.FollowUps.AsNoTracking()
				where f.CustomerId != (int?)null && (f.Status == "Pending" || f.Status == "Scheduled" || f.Status == "Returned - Booking Made" || f.Status == "Returned - Checked In")
				select f.CustomerId.Value).Distinct().ToListAsync();
			foreach (CustomerCrmSnapshot c in audience.Where((CustomerCrmSnapshot a) => !openCustIds.Contains(a.CustomerId)).Take(15))
			{
				db.FollowUps.Add(new FollowUp
				{
					CustomerId = c.CustomerId,
					Subject = "Campaign Outreach: " + campaign.Title,
					Notes = (string.IsNullOrEmpty(campaign.PromoCode) ? (campaign.Channel + " Campaign: " + campaign.MessageBody) : $"{campaign.Channel} Campaign (Code: {campaign.PromoCode}): {campaign.MessageBody}"),
					ScheduledDate = DateTime.UtcNow.AddDays(1.0),
					Status = "Scheduled",
					CreatedAt = DateTime.UtcNow
				});
				followUpsCreated++;
			}
		}
		await db.SaveChangesAsync();
		return Ok(new
		{
			success = true,
			campaignId = campaign.CampaignId,
			recipientCount = campaign.RecipientCount,
			followUpsCreated = followUpsCreated,
			message = $"Campaign '{campaign.Title}' dispatched to {campaign.RecipientCount} customer(s)." + ((followUpsCreated > 0) ? $" Created {followUpsCreated} outreach follow-ups." : "")
		});
	}


	[HttpPost("customers/bulk-email")]
	public async Task<IActionResult> SendBulkEmailToCustomers([FromBody] BulkEmailCustomersDto dto)
	{
		TenantAccessResult access = await ValidateAccessAsync("CustomerRecords", "TenantAdmin", "Admin", "Manager");
		if (!access.IsAuthorized)
		{
			return access.ErrorResult;
		}
		if (dto == null || string.IsNullOrWhiteSpace(dto.Subject) || string.IsNullOrWhiteSpace(dto.Body))
		{
			return BadRequest(new { message = "Email subject and message body are required." });
		}
		int companyId = access.CompanyId;
		string actorEmail = User.FindFirstValue(ClaimTypes.Email) ?? User.Identity?.Name ?? "admin@carwashcrm.com";
		using TenantCrmDbContext db = await _tenantFactory.CreateDbContextAsync(companyId);
		IQueryable<Customer> q = db.Customers.AsNoTracking().Where((Customer c) => c.IsActive);
		if (dto.CustomerIds != null && dto.CustomerIds.Count > 0)
		{
			List<int> ids = dto.CustomerIds.Distinct().ToList();
			q = q.Where((Customer c) => ids.Contains(c.CustomerId));
		}
		List<Customer> targets = await q.OrderBy((Customer c) => c.CustomerName).ToListAsync();
		List<string> withEmail = targets
			.Where((Customer c) => !string.IsNullOrWhiteSpace(c.EmailAddress) && c.EmailAddress.Contains("@"))
			.Select((Customer c) => c.EmailAddress.Trim())
			.Distinct(StringComparer.OrdinalIgnoreCase)
			.ToList();
		int skippedNoEmail = targets.Count - targets.Count((Customer c) => !string.IsNullOrWhiteSpace(c.EmailAddress) && c.EmailAddress.Contains("@"));
		if (withEmail.Count == 0)
		{
			return BadRequest(new { message = "None of the selected customers have an email address on file." });
		}
		IEmailService emailService = HttpContext.RequestServices.GetService(typeof(IEmailService)) as IEmailService;
		if (emailService == null)
		{
			return StatusCode(500, new { message = "Email service is not configured." });
		}
		var (ok, sentCount, errMsg) = await emailService.SendBulkEmailAsync(companyId, withEmail, dto.Subject.Trim(), dto.Body.Trim(), "CustomerOutreach", actorEmail);
		if (!ok)
		{
			return StatusCode(500, new { message = $"SMTP Error: {errMsg}" });
		}
		string note = !string.IsNullOrWhiteSpace(errMsg) ? $" ({errMsg})" : "";
		return Ok(new
		{
			success = true,
			sentCount = sentCount,
			skippedNoEmailCount = skippedNoEmail,
			message = $"Email dispatched to {sentCount} customer(s) with email.{note}" + ((skippedNoEmail > 0) ? $" {skippedNoEmail} customer(s) without an email were skipped." : "")
		});
	}

	[HttpGet("customers/bulk-email/history")]
	public async Task<IActionResult> GetBulkEmailHistory()
	{
		TenantAccessResult access = await ValidateAccessAsync("CustomerRecords", "TenantAdmin", "Admin", "Manager");
		if (!access.IsAuthorized)
		{
			return access.ErrorResult;
		}
		int companyId = access.CompanyId;
		var logs = await _masterContext.EmailNotificationLogs
			.AsNoTracking()
			.Where(e => e.CompanyId == companyId && e.NotificationType == "CustomerOutreach")
			.OrderByDescending(e => e.SentAt)
			.Take(100)
			.Select(e => new
			{
				id = e.Id,
				recipientEmail = e.RecipientEmail,
				subject = e.Subject,
				status = e.Status,
				sentAt = e.SentAt,
				triggeredBy = e.TriggeredBy,
				details = e.ErrorMessage ?? ""
			})
			.ToListAsync();
		return Ok(logs);
	}
}