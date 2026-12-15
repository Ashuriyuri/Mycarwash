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
public class BookingsAndQueueController : TenantControllerBase
{
	public BookingsAndQueueController(
		ITenantDbContextFactory tenantFactory,
		MasterCrmDbContext masterContext,
		IAuditService auditService,
		ISubscriptionEntitlementService entitlements,
		UserManager<IdentityUser> userManager)
		: base(tenantFactory, masterContext, auditService, entitlements, userManager)
	{
	}

	private async Task<int?> ResolveBookingBranchScopeAsync(TenantCrmDbContext db, int? requestedBranchId = null)
	{
		bool isAdmin = User.IsInRole("TenantAdmin") || User.IsInRole("Admin") || User.IsInRole("SuperAdmin");
		string? claimBranch = User.FindFirstValue("BranchName");
		var branches = await db.Branches.AsNoTracking().Where(b => b.IsActive).OrderBy(b => b.BranchId).ToListAsync();
		if (!isAdmin && !string.IsNullOrWhiteSpace(claimBranch))
		{
			var matched = branches.FirstOrDefault(b => b.BranchName.Equals(claimBranch, StringComparison.OrdinalIgnoreCase));
			return matched?.BranchId ?? -1;
		}
		if (requestedBranchId.HasValue && requestedBranchId.Value > 0)
		{
			return requestedBranchId.Value;
		}
		return null;
	}

	[HttpGet("bookings")]
	public async Task<IActionResult> GetBookings([FromQuery] string? status, [FromQuery] int? branchId = null)
	{
		TenantAccessResult access = await ValidateAccessAsync("Bookings");
		if (!access.IsAuthorized)
		{
			return access.ErrorResult;
		}
		int companyId = access.CompanyId;
		using TenantCrmDbContext db = await _tenantFactory.CreateDbContextAsync(companyId);
		await EnsureTenantSchemaAsync(db, companyId);
		IQueryable<Booking> query = db.Bookings.Include((Booking b) => b.Customer).Include((Booking b) => b.Service).Include((Booking b) => b.BookingServices)
			.ThenInclude((BookingService bs) => bs.Service)
			.Include((Booking b) => b.Employee)
			.Include((Booking b) => b.Branch)
			.Include((Booking b) => b.Payments)
			.AsNoTracking();
		int? scopedBranchId = await ResolveBookingBranchScopeAsync(db, branchId);
		if (scopedBranchId.HasValue) query = query.Where((Booking b) => b.BranchId == scopedBranchId.Value);
		if (!string.IsNullOrWhiteSpace(status) && !status.Equals("All", StringComparison.OrdinalIgnoreCase))
		{
			query = query.Where((Booking b) => b.BookingStatus == status);
		}
		var list = (await (from b in query
			orderby b.BookingDate descending, b.CreatedAt descending
			select b).ToListAsync()).Select((Booking b) =>
		{
			int bookingId = b.BookingId;
			string bookingCode = b.BookingCode;
			int customerId = b.CustomerId;
			string customerName = ((b.Customer != null) ? b.Customer.CustomerName : "Walk-in Customer");
			string customerPhone = ((b.Customer != null) ? b.Customer.ContactNumber : "");
			string customerEmail = ((b.Customer != null) ? b.Customer.EmailAddress : "");
			string vehicleDetails = ((b.Customer != null) ? b.Customer.Address : "");
			int serviceId = b.ServiceId;
			string serviceName = (b.BookingServices.Any() ? string.Join(", ", b.BookingServices.Select((BookingService bs) => (bs.Service != null) ? bs.Service.ServiceName : "")) : ((b.Service != null) ? b.Service.ServiceName : "Wash Package"));
			return new
			{
				BookingId = bookingId,
				BookingCode = bookingCode,
				CustomerId = customerId,
				CustomerName = customerName,
				CustomerPhone = customerPhone,
				CustomerEmail = customerEmail,
				VehicleDetails = vehicleDetails,
				ServiceId = serviceId,
				ServiceName = serviceName,
				ServiceIds = (b.BookingServices.Any() ? b.BookingServices.Select((BookingService bs) => bs.ServiceId).ToList() : new List<int> { b.ServiceId }),
				ServiceDetails = (b.BookingServices.Any() ? b.BookingServices.Select((BookingService bs) => new
				{
					serviceId = bs.ServiceId,
					serviceName = ((bs.Service != null) ? bs.Service.ServiceName : "Service"),
					unitPrice = bs.UnitPrice,
					quantity = bs.Quantity
				}).ToList() : new[]
				{
					new
					{
						serviceId = b.ServiceId,
						serviceName = ((b.Service != null) ? b.Service.ServiceName : "Wash Package"),
						unitPrice = ((b.Service != null) ? b.Service.Price : b.TotalAmount),
						quantity = 1
					}
				}.ToList()),
				EmployeeId = b.EmployeeId,
				EmployeeName = ((b.Employee != null) ? b.Employee.EmployeeName : "Unassigned"),
				BranchId = b.BranchId,
				BranchName = ((b.Branch != null) ? b.Branch.BranchName : ""),
				BookingDate = DateTime.SpecifyKind(b.BookingDate, DateTimeKind.Utc),
				DurationMinutes = ((b.DurationMinutes > 0) ? b.DurationMinutes : 30),
				ScheduledEndTime = DateTime.SpecifyKind(GetBookingEndUtc(b), DateTimeKind.Utc),
				StartTime = (b.StartTime.HasValue ? DateTime.SpecifyKind(b.StartTime.Value, DateTimeKind.Utc) : (DateTime?)null),
				EndTime = (b.EndTime.HasValue ? DateTime.SpecifyKind(b.EndTime.Value, DateTimeKind.Utc) : (DateTime?)null),
				BookingStatus = b.BookingStatus,
				TotalAmount = b.TotalAmount,
				AppliedPromotionId = b.AppliedPromotionId,
				AppliedPromoCode = b.AppliedPromoCode,
				DiscountAmount = b.DiscountAmount,
				PromoRedemptionStatus = b.PromoRedemptionStatus,
				RedeemedReferralId = b.RedeemedReferralId,
				RedeemedLoyaltyPoints = b.RedeemedLoyaltyPoints,
				Notes = b.Notes,
				PaymentStatus = (b.Payments.Any((Payment p) => string.Equals(p.PaymentStatus, "Paid", StringComparison.OrdinalIgnoreCase)) ? "Paid" : "Unpaid"),
				PaymentMethod = (b.Payments.Select((Payment p) => p.PaymentMethod).FirstOrDefault() ?? "Cash"),
				CreatedAt = b.CreatedAt
			};
		}).ToList();
		return Ok(list);
	}

	[HttpGet("bookings/availability")]
	public async Task<IActionResult> GetBookingAvailability([FromQuery] string? date = null, [FromQuery] string? month = null, [FromQuery] int durationMinutes = 30, [FromQuery] int? employeeId = null, [FromQuery] int? excludeBookingId = null, [FromQuery] int? tzOffsetMinutes = null)
	{
		TenantAccessResult access = await ValidateAccessAsync("Bookings");
		if (!access.IsAuthorized)
		{
			return access.ErrorResult;
		}
		int companyId = access.CompanyId;
		TimeSpan shopOffset;
		List<Employee> activeStaff;
		List<Booking> nonCancelledBookings;
		using (TenantCrmDbContext db = await _tenantFactory.CreateDbContextAsync(companyId))
		{
			await EnsureTenantSchemaAsync(db, companyId);
			shopOffset = ResolveShopOffset(tzOffsetMinutes);
			DateTime nowLocal = DateTime.SpecifyKind(DateTime.UtcNow.Add(shopOffset), DateTimeKind.Unspecified);
			DateTime todayLocal = nowLocal.Date;
			DateTime targetDate = todayLocal;
			if (!string.IsNullOrWhiteSpace(date) && DateTime.TryParseExact(date.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsedDate))
			{
				targetDate = parsedDate.Date;
			}
			DateTime monthStart = new DateTime(targetDate.Year, targetDate.Month, 1);
			if (!string.IsNullOrWhiteSpace(month) && DateTime.TryParseExact(month.Trim() + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsedMonth))
			{
				monthStart = new DateTime(parsedMonth.Year, parsedMonth.Month, 1);
			}
			DateTime monthEnd = monthStart.AddMonths(1).AddDays(-1.0);
			int normDuration = NormalizeDurationMinutes(durationMinutes);
			DateTime rangeMinLocal = ((targetDate < monthStart) ? targetDate : monthStart);
			DateTime rangeMaxLocal = ((targetDate > monthEnd) ? targetDate : monthEnd);
			DateTime rangeStartUtc = FromShopLocalToUtc(rangeMinLocal.AddDays(-1.0), shopOffset);
			DateTime rangeEndUtc = FromShopLocalToUtc(rangeMaxLocal.AddDays(2.0), shopOffset);
			activeStaff = await (from e in db.Employees.AsNoTracking()
				where e.IsActive
				orderby e.EmployeeName
				select e).ToListAsync();
			nonCancelledBookings = await (from b in db.Bookings.AsNoTracking()
				where b.BookingStatus != "Cancelled" && b.BookingDate >= rangeStartUtc && b.BookingDate <= rangeEndUtc
				select b).ToListAsync();
			List<object> monthDays = new List<object>();
			DateTime d = monthStart;
			while (d <= monthEnd)
			{
				bool isPastDay = d < todayLocal;
				int availSlotsForDay = 0;
				if (!isPastDay && activeStaff.Count > 0)
				{
					DateTime openLocal = d.AddHours(8.0);
					DateTime closeLocal = d.AddHours(18.0);
					DateTime t = openLocal;
					while (t < closeLocal)
					{
						if ((!(d == todayLocal) || !(t <= nowLocal)) && !(t.AddMinutes(normDuration) > closeLocal) && EvalInterval(t, normDuration, d).Count > 0)
						{
							availSlotsForDay++;
						}
						t = t.AddMinutes(15.0);
					}
				}
				bool isFullyBooked = !isPastDay && availSlotsForDay == 0;
				monthDays.Add(new
				{
					date = d.ToString("yyyy-MM-dd"),
					day = d.Day,
					isPast = isPastDay,
					isFullyBooked = isFullyBooked,
					availableSlotCount = availSlotsForDay
				});
				d = d.AddDays(1.0);
			}
			List<object> slots = new List<object>();
			DateTime targetOpen = targetDate.AddHours(8.0);
			DateTime targetClose = targetDate.AddHours(18.0);
			DateTime t2 = targetOpen;
			while (t2 < targetClose)
			{
				bool isPastSlot = targetDate < todayLocal || (targetDate == todayLocal && t2 <= nowLocal);
				bool beyondClosing = t2.AddMinutes(normDuration) > targetClose;
				List<Employee> freeForDuration = ((!isPastSlot && !beyondClosing) ? EvalInterval(t2, normDuration, targetDate) : new List<Employee>());
				List<Employee> freeForSingleBlock = ((!isPastSlot) ? EvalInterval(t2, 15, targetDate) : new List<Employee>());
				slots.Add(new
				{
					time = t2.ToString("HH:mm"),
					label = t2.ToString("h:mm tt", CultureInfo.InvariantCulture),
					isPast = isPastSlot,
					isBeyondClosing = beyondClosing,
					isAvailable = (!isPastSlot && !beyondClosing && freeForDuration.Count > 0),
					availableStaffCount = freeForDuration.Count,
					availableStaffIds = freeForDuration.Select((Employee e) => e.EmployeeId).ToList(),
					isSingleSlotFree = (!isPastSlot && freeForSingleBlock.Count > 0),
					singleSlotFreeStaffIds = freeForSingleBlock.Select((Employee e) => e.EmployeeId).ToList()
				});
				t2 = t2.AddMinutes(15.0);
			}
			return Ok(new
			{
				selectedDate = targetDate.ToString("yyyy-MM-dd"),
				todayLocal = todayLocal.ToString("yyyy-MM-dd"),
				month = monthStart.ToString("yyyy-MM"),
				durationMinutes = normDuration,
				operatingHours = new
				{
					openTime = "08:00",
					closeTime = "18:00",
					intervalMinutes = 15
				},
				activeStaff = activeStaff.Select((Employee e) => new { e.EmployeeId, e.EmployeeName, e.Position }).ToList(),
				monthDays = monthDays,
				slots = slots
			});
		}
		List<Employee> EvalInterval(DateTime slotStartLocal, int durMins, DateTime dayDate)
		{
			DateTime intervalStartUtc = FromShopLocalToUtc(slotStartLocal, shopOffset);
			DateTime intervalEndUtc = intervalStartUtc.AddMinutes(durMins);
			List<Employee> list = GetAvailableStaffForInterval(activeStaff, nonCancelledBookings, intervalStartUtc, intervalEndUtc, shopOffset, dayDate, excludeBookingId);
			if (employeeId.HasValue && employeeId.Value > 0)
			{
				list = list.Where((Employee e) => e.EmployeeId == employeeId.Value).ToList();
			}
			return list;
		}
	}

	[HttpPost("bookings")]
	public async Task<IActionResult> CreateBooking([FromBody] CreateBookingDto dto)
	{
		TenantAccessResult access = await ValidateAccessAsync("Bookings");
		if (!access.IsAuthorized)
		{
			return access.ErrorResult;
		}
		int companyId = access.CompanyId;
		bool hasPromos = access.EnabledModules.Contains("PromotionOffers");
		bool hasBi = access.EnabledModules.Contains("BIAnalytics");
		access.EnabledModules.Contains("ActivitiesFollowUps");
		bool hasReferrals = access.EnabledModules.Contains("CustomerReferrals");
		int num;
		if (!hasPromos)
		{
			int? promotionId = dto.PromotionId;
			num = (((promotionId.HasValue && promotionId.GetValueOrDefault() > 0) || !string.IsNullOrWhiteSpace(dto.PromoCode)) ? 1 : 0);
		}
		else
		{
			num = 0;
		}
		if (num != 0)
		{
			return StatusCode(403, new
			{
				error = "MODULE_NOT_ENTITLED",
				module = "PromotionOffers",
				message = "Promotion Offers are not available on the Basic Plan."
			});
		}
		TenantCrmDbContext db = await _tenantFactory.CreateDbContextAsync(companyId);
		try
		{
			await EnsureTenantSchemaAsync(db, companyId);
			List<int> requestedIds = ((dto.ServiceIds != null && dto.ServiceIds.Count > 0) ? dto.ServiceIds.Distinct().ToList() : new List<int> { dto.ServiceId });
			List<Service> activeServices = await db.Services.Where((Service s) => requestedIds.Contains(s.ServiceId) && s.IsActive).ToListAsync();
			if (activeServices.Count == 0)
			{
				return BadRequest(new
				{
					message = "No valid, active services selected for this booking."
				});
			}
			int serviceTotalDuration = activeServices.Sum((Service s) => (s.DurationMinutes > 0) ? s.DurationMinutes : 30);
			int normalizedServiceDuration = NormalizeDurationMinutes(serviceTotalDuration);
			int maxAllowedDuration = Math.Min(480, normalizedServiceDuration + 30);
			if (dto.DurationMinutes.HasValue && dto.DurationMinutes.Value > 0 && dto.DurationMinutes.Value < normalizedServiceDuration)
			{
				return BadRequest(new
				{
					message = $"Selected duration ({dto.DurationMinutes.Value} mins) cannot be shorter than the combined service duration ({normalizedServiceDuration} mins)."
				});
			}
			if (dto.DurationMinutes.HasValue && dto.DurationMinutes.Value > maxAllowedDuration)
			{
				return BadRequest(new
				{
					message = $"Selected duration ({dto.DurationMinutes.Value} mins) cannot exceed the service duration ({normalizedServiceDuration} mins) by more than 30 minutes."
				});
			}
			int effectiveDuration = ((dto.DurationMinutes.HasValue && dto.DurationMinutes.Value > 0) ? Math.Clamp(dto.DurationMinutes.Value, 5, 480) : normalizedServiceDuration);
			TimeSpan shopOffset = ResolveShopOffset(dto.TzOffsetMinutes);
			DateTime nowLocal = DateTime.SpecifyKind(DateTime.UtcNow.Add(shopOffset), DateTimeKind.Unspecified);
			DateTime normalizedScheduleTime;
			if (dto.BookingDate.HasValue)
			{
				if (dto.BookingDate.Value.Kind == DateTimeKind.Local)
				{
					normalizedScheduleTime = dto.BookingDate.Value.ToUniversalTime();
				}
				else
				{
					normalizedScheduleTime = ((dto.BookingDate.Value.Kind == DateTimeKind.Utc) ? dto.BookingDate.Value : FromShopLocalToUtc(dto.BookingDate.Value, shopOffset));
				}
			}
			else
			{
				int minsPast = (nowLocal.Minute / 15 + 1) * 15;
				DateTime nextSlotLocal = new DateTime(nowLocal.Year, nowLocal.Month, nowLocal.Day, nowLocal.Hour, 0, 0).AddMinutes(minsPast);
				normalizedScheduleTime = FromShopLocalToUtc(nextSlotLocal, shopOffset);
			}
			DateTime scheduleLocal = ToShopLocal(normalizedScheduleTime, shopOffset);
			if (scheduleLocal.Date < nowLocal.Date)
			{
				return BadRequest(new
				{
					message = "Past dates cannot be booked. Please select today or a future date."
				});
			}
			if (!dto.IsWalkIn && scheduleLocal.Date == nowLocal.Date && scheduleLocal <= nowLocal)
			{
				return BadRequest(new
				{
					message = "Past time slots for today cannot be booked. Please select an upcoming time slot."
				});
			}
			if (false && !dto.IsWalkIn && (scheduleLocal.Minute % 15 != 0 || scheduleLocal.Second != 0))
			{
				return BadRequest(new
				{
					message = "Booking times must use 15-minute intervals (e.g., 8:00 AM, 8:15 AM, 8:30 AM, 8:45 AM)."
				});
			}
			DateTime openLocal = scheduleLocal.Date.AddHours(6.0);
			DateTime closeLocal = scheduleLocal.Date.AddHours(23.0);
			DateTime endLocal = scheduleLocal.AddMinutes(effectiveDuration);
			if (!dto.IsWalkIn && (scheduleLocal < openLocal || endLocal > closeLocal))
			{
				return BadRequest(new
				{
					message = $"Bookings must be scheduled between 6:00 AM and 11:00 PM (selected duration: {effectiveDuration} mins)."
				});
			}
			DateTime scheduledEndUtc = normalizedScheduleTime.AddMinutes(effectiveDuration);
			if (dto.CustomerId <= 0 && !string.IsNullOrWhiteSpace(dto.NewCustomerName))
			{
				string targetPhoneDigits = NormalizePhoneDigits(dto.NewCustomerPhone);
				Customer existingMatch = null;
				if (!string.IsNullOrWhiteSpace(targetPhoneDigits))
				{
					existingMatch = (await db.Customers.Where((Customer c) => c.IsActive).ToListAsync()).FirstOrDefault((Customer c) => !string.IsNullOrWhiteSpace(c.ContactNumber) && NormalizePhoneDigits(c.ContactNumber) == targetPhoneDigits);
				}
				if (existingMatch != null)
				{
					dto.CustomerId = existingMatch.CustomerId;
				}
				else
				{
					string newCustCode = await GenerateUniqueCodeAsync(db.Customers.Select((Customer c) => c.CustomerCode), "CUST-");
					Customer newCust = new Customer
					{
						CustomerCode = newCustCode,
						CustomerName = dto.NewCustomerName.Trim(),
						ContactNumber = (dto.NewCustomerPhone?.Trim() ?? ""),
						EmailAddress = (dto.NewCustomerEmail?.Trim() ?? ""),
						Address = (dto.NewCustomerVehicle?.Trim() ?? ""),
						IsActive = true,
						CreatedAt = DateTime.UtcNow
					};
					db.Customers.Add(newCust);
					await db.SaveChangesAsync();
					dto.CustomerId = newCust.CustomerId;
				}
			}
			if (dto.CustomerId <= 0)
			{
				return BadRequest(new
				{
					message = "A valid customer must be selected or provided for this booking."
				});
			}
			decimal computedTotal = activeServices.Sum((Service s) => s.Price);
			decimal baseTotal = (computedTotal > 0m ? computedTotal : Math.Max(0m, dto.TotalAmount));
			decimal discountAmount = 0m;
			Promotion appliedPromo = null;
			if (hasPromos)
			{
				if (dto.PromotionId.HasValue && dto.PromotionId.Value > 0)
				{
					appliedPromo = await db.Promotions.AsNoTracking().FirstOrDefaultAsync((Promotion p) => p.PromotionId == dto.PromotionId.Value && p.IsActive && p.StartDate <= DateTime.UtcNow && p.EndDate >= DateTime.UtcNow);
				}
				else if (!string.IsNullOrWhiteSpace(dto.PromoCode))
				{
					string pCode = dto.PromoCode.Trim().ToUpperInvariant();
					appliedPromo = await db.Promotions.AsNoTracking().FirstOrDefaultAsync((Promotion p) => p.PromoCode == pCode && p.IsActive && p.StartDate <= DateTime.UtcNow && p.EndDate >= DateTime.UtcNow);
				}
			}
			if (appliedPromo != null)
			{
				if (appliedPromo.DiscountType.Equals("Percentage", StringComparison.OrdinalIgnoreCase))
				{
					discountAmount = Math.Round(baseTotal * (appliedPromo.DiscountValue / 100m), 2);
				}
				else if (appliedPromo.DiscountType.Equals("FixedAmount", StringComparison.OrdinalIgnoreCase) || appliedPromo.DiscountType.Equals("Fixed", StringComparison.OrdinalIgnoreCase))
				{
					discountAmount = Math.Min(baseTotal, appliedPromo.DiscountValue);
				}
				else
				{
					discountAmount = 0m;
				}
			}
			decimal total = Math.Max(0m, baseTotal - discountAmount);
			string formattedNotes = dto.Notes ?? "";
			if (!string.IsNullOrWhiteSpace(dto.BookingSource))
			{
				formattedNotes = (string.IsNullOrWhiteSpace(formattedNotes) ? ("[Source: " + dto.BookingSource + "]") : ("[Source: " + dto.BookingSource + "] " + formattedNotes));
			}
			if (appliedPromo != null)
			{
				string promoTag = (appliedPromo.DiscountType.Equals("Freebie", StringComparison.OrdinalIgnoreCase) ? $"[Promo: {appliedPromo.PromoCode} | Freebie: {appliedPromo.Title}]" : $"[Promo: {appliedPromo.PromoCode} | Discount: ₱{discountAmount:N2}]");
				formattedNotes = (string.IsNullOrWhiteSpace(formattedNotes) ? promoTag : (formattedNotes + " " + promoTag));
			}
			DateTime scheduleTime = normalizedScheduleTime;
			string initialStatus = (string.IsNullOrWhiteSpace(dto.BookingStatus) ? "Pending" : dto.BookingStatus.Trim());
			if (IsStaffOnly && initialStatus.Equals("Cancelled", StringComparison.OrdinalIgnoreCase))
			{
				return StatusCode(403, new
				{
					error = "ROLE_FORBIDDEN",
					message = "Staff cannot create a cancelled booking."
				});
			}
			int? reservedReferralId = null;
			if (dto.RedeemPoints < 0)
			{
				return BadRequest(new
				{
					message = "Redeemed loyalty points cannot be negative."
				});
			}
			if (dto.RedeemPoints > 0)
			{
				if (!(hasBi | hasPromos))
				{
					return StatusCode(403, new
					{
						error = "MODULE_NOT_ENTITLED",
						module = "BIAnalytics",
						message = "Loyalty point redemption requires Platinum Loyalty / Promotions entitlement."
					});
				}
				if (dto.RedeemPoints % 20 != 0 || dto.RedeemPoints > 200)
				{
					return BadRequest(new
					{
						message = $"Loyalty points must be redeemed in {20}-point increments (up to 200 points per booking)."
					});
				}
			}
			string initialPayStatus = (string.Equals(dto.PaymentStatus, "Paid", StringComparison.OrdinalIgnoreCase) ? "Paid" : "Unpaid");
			Booking createdBooking = null;
			string assignedEmpName = "Unassigned";
			IActionResult conflictOrErrorResult = null;
			string actorEmail = User.FindFirstValue("http://schemas.xmlsoap.org/ws/2005/05/identity/claims/emailaddress") ?? "system@carwashcrm.com";
			DateTime dayRangeStartUtc = FromShopLocalToUtc(scheduleLocal.Date.AddDays(-1.0), shopOffset);
			DateTime dayRangeEndUtc = FromShopLocalToUtc(scheduleLocal.Date.AddDays(2.0), shopOffset);
			IExecutionStrategy strategy = db.Database.CreateExecutionStrategy();
			await strategy.ExecuteAsync(async () =>
			{
				await using IDbContextTransaction tx = await db.Database.BeginTransactionAsync();
				if (await AcquireSqlAppLockAsync(resource: $"CarwashBookingLock_C{companyId}_{scheduleLocal:yyyyMMdd}", db: db, tx: tx) < 0)
				{
					await tx.RollbackAsync();
					conflictOrErrorResult = StatusCode(409, new
					{
						message = "Scheduling queue is busy right now. Please try again."
					});
				}
				else
				{
					int redeemedPointsToApply = dto.RedeemPoints;
					decimal finalBookingTotal = total;
					decimal finalDiscountAmount = discountAmount;
					string finalNotes = formattedNotes;
					decimal loyaltyDiscountPhp = 0m;
					if (redeemedPointsToApply > 0)
					{
						int currentBalance = await ComputeCustomerLoyaltyBalanceAsync(db, dto.CustomerId);
						if (redeemedPointsToApply > currentBalance)
						{
							await tx.RollbackAsync();
							conflictOrErrorResult = BadRequest(new
							{
								message = $"Insufficient loyalty points balance ({currentBalance} pts available)."
							});
							return;
						}
						loyaltyDiscountPhp = Math.Min(finalBookingTotal, (decimal)(redeemedPointsToApply / 20) * 50m);
						finalDiscountAmount += loyaltyDiscountPhp;
						finalBookingTotal = Math.Max(0m, finalBookingTotal - loyaltyDiscountPhp);
						string loyaltyTag = $"[Loyalty Redeemed: {redeemedPointsToApply} pts (-₱{loyaltyDiscountPhp:N2})]";
						finalNotes = (string.IsNullOrWhiteSpace(finalNotes) ? loyaltyTag : (finalNotes + " " + loyaltyTag));
					}
					List<Employee> activeStaff = await (from e in db.Employees.AsNoTracking()
						where e.IsActive
						orderby e.EmployeeName
						select e).ToListAsync();
					if (activeStaff.Count == 0)
					{
						await tx.RollbackAsync();
						conflictOrErrorResult = BadRequest(new
						{
							message = "No active staff members are configured to accept bookings."
						});
					}
					else
					{
						List<Employee> availableStaff = GetAvailableStaffForInterval(activeStaff, await (from b in db.Bookings.AsNoTracking()
							where b.BookingStatus != "Cancelled" && b.BookingDate >= dayRangeStartUtc && b.BookingDate <= dayRangeEndUtc
							select b).ToListAsync(), scheduleTime, scheduledEndUtc, shopOffset, scheduleLocal.Date);
						int? requestedEmpId = ((!IsStaffOnly && dto.EmployeeId.HasValue && dto.EmployeeId.Value > 0) ? new int?(dto.EmployeeId.Value) : ((int?)null));
						int chosenEmpId;
						if (requestedEmpId.HasValue)
						{
							Employee matchEmp = availableStaff.FirstOrDefault((Employee e) => e.EmployeeId == requestedEmpId.Value);
							if (matchEmp == null)
							{
								await tx.RollbackAsync();
								conflictOrErrorResult = StatusCode(409, new
								{
									message = "Selected staff member already has an overlapping booking during this time window. Please choose another staff member or time slot."
								});
								return;
							}
							chosenEmpId = matchEmp.EmployeeId;
							assignedEmpName = matchEmp.EmployeeName;
						}
						else
						{
							if (availableStaff.Count == 0)
							{
								await tx.RollbackAsync();
								conflictOrErrorResult = StatusCode(409, new
								{
									message = "No staff member is available for the entire selected time window. Please pick another time slot or date."
								});
								return;
							}
							chosenEmpId = availableStaff[0].EmployeeId;
							assignedEmpName = availableStaff[0].EmployeeName;
						}
						int count = await db.Bookings.CountAsync();
						string code = await GenerateUniqueCodeAsync(db.Bookings.Select((Booking b) => b.BookingCode), $"BK-{DateTime.UtcNow:yyyyMM}-");
						int? assignedBranchId = await ResolveBookingBranchScopeAsync(db, dto.BranchId);
						if (!assignedBranchId.HasValue)
						{
							assignedBranchId = await db.Branches.AsNoTracking().Where(br => br.IsActive).OrderBy(br => br.BranchId).Select(br => (int?)br.BranchId).FirstOrDefaultAsync();
						}
						if (assignedBranchId.HasValue && assignedBranchId.Value <= 0) assignedBranchId = null;
						Booking booking = new Booking
						{
							BookingCode = code,
							BranchId = assignedBranchId,
							CustomerId = dto.CustomerId,
							ServiceId = activeServices[0].ServiceId,
							EmployeeId = chosenEmpId,
							BookingDate = scheduleTime,
							DurationMinutes = effectiveDuration,
							ScheduledEndTime = scheduledEndUtc,
							StartTime = ((initialStatus == "In Progress") ? new DateTime?(scheduleTime) : ((DateTime?)null)),
							BookingStatus = initialStatus,
							TotalAmount = finalBookingTotal,
							AppliedPromotionId = appliedPromo?.PromotionId,
							AppliedPromoCode = appliedPromo?.PromoCode,
							DiscountAmount = finalDiscountAmount,
							PromoRedemptionStatus = ((appliedPromo != null) ? "Applied" : null),
							RedeemedReferralId = reservedReferralId,
							RedeemedLoyaltyPoints = redeemedPointsToApply,
							Notes = finalNotes,
							CreatedAt = DateTime.UtcNow
						};
						db.Bookings.Add(booking);
						await db.SaveChangesAsync();
						if (redeemedPointsToApply > 0)
						{
							db.CustomerLoyaltyTransactions.Add(new CustomerLoyaltyTransaction
							{
								CustomerId = dto.CustomerId,
								PointsDelta = -redeemedPointsToApply,
								TransactionType = "Redeem",
								RewardTitle = "Booking Discount (" + code + ")",
								Notes = $"Redeemed {redeemedPointsToApply} pts (-₱{loyaltyDiscountPhp:N2}) on booking {code}",
								CreatedByEmail = actorEmail,
								CreatedAt = DateTime.UtcNow
							});
						}
						foreach (Service svc in activeServices)
						{
							db.BookingServices.Add(new BookingService
							{
								BookingId = booking.BookingId,
								ServiceId = svc.ServiceId,
								UnitPrice = svc.Price,
								Quantity = 1,
								Subtotal = svc.Price
							});
						}
						Payment payment = new Payment
						{
							BookingId = booking.BookingId,
							Amount = finalBookingTotal,
							PaymentMethod = (string.IsNullOrWhiteSpace(dto.PaymentMethod) ? "Cash" : dto.PaymentMethod),
							PaymentStatus = initialPayStatus,
							PaymentDate = DateTime.UtcNow,
							ReferenceNumber = $"REF-{count + 1:D4}"
						};
						db.Payments.Add(payment);
						await db.SaveChangesAsync();
						await tx.CommitAsync();
						createdBooking = booking;
					}
				}
			});
			if (conflictOrErrorResult != null)
			{
				return conflictOrErrorResult;
			}
			await ApplyBookingLifecycleSideEffectsAsync(db, createdBooking, access, actorEmail);
			return Ok(new
			{
				success = true,
				bookingId = createdBooking.BookingId,
				bookingCode = createdBooking.BookingCode,
				customerId = createdBooking.CustomerId,
				employeeId = createdBooking.EmployeeId,
				assignedEmployeeName = assignedEmpName,
				durationMinutes = createdBooking.DurationMinutes,
				scheduledEndTime = createdBooking.ScheduledEndTime,
				totalAmount = createdBooking.TotalAmount,
				redeemedLoyaltyPoints = createdBooking.RedeemedLoyaltyPoints,
				bookingStatus = createdBooking.BookingStatus,
				paymentStatus = initialPayStatus,
				promoRedemptionStatus = createdBooking.PromoRedemptionStatus,
				message = "Booking created and assigned to " + assignedEmpName + "."
			});
		}
		finally
		{
			if (db != null)
			{
				((IDisposable)db).Dispose();
			}
		}
	}

	private static async Task ApplyBookingLifecycleSideEffectsAsync(TenantCrmDbContext db, Booking booking, TenantAccessResult access, string actorEmail)
	{
		DateTime now = DateTime.UtcNow;
		if (booking.BookingStatus == "In Progress" && !booking.StartTime.HasValue)
		{
			booking.StartTime = now;
		}
		else if (booking.BookingStatus == "Completed")
		{
			Booking booking2 = booking;
			DateTime? startTime = booking2.StartTime;
			startTime.GetValueOrDefault();
			if (!startTime.HasValue)
			{
				DateTime bookingDate = booking.BookingDate;
				booking2.StartTime = bookingDate;
			}
			booking2 = booking;
			startTime = booking2.EndTime;
			startTime.GetValueOrDefault();
			if (!startTime.HasValue)
			{
				booking2.EndTime = now;
			}
		}
		bool isPaid = await db.Payments.AnyAsync((Payment p) => p.BookingId == booking.BookingId && p.PaymentStatus == "Paid");
		bool isQualifying = (booking.BookingStatus == "Completed") & isPaid;
		if (!string.IsNullOrWhiteSpace(booking.AppliedPromoCode) || (!string.IsNullOrWhiteSpace(booking.Notes) && booking.Notes.Contains("[Promo:", StringComparison.OrdinalIgnoreCase)))
		{
			if (booking.BookingStatus == "Cancelled")
			{
				booking.PromoRedemptionStatus = "Voided";
			}
			else if (isQualifying)
			{
				booking.PromoRedemptionStatus = "Redeemed";
			}
			else
			{
				booking.PromoRedemptionStatus = "Applied";
			}
		}
		if (booking.CustomerId > 0 && access.EnabledModules.Contains("ActivitiesFollowUps"))
		{
			try
			{
				foreach (FollowUp fu in await db.FollowUps.Where((FollowUp f) => f.CustomerId == (int?)booking.CustomerId && (f.Status == "Pending" || f.Status == "Scheduled" || f.Status == "Returned - Booking Made" || f.Status == "Returned - Checked In")).ToListAsync())
				{
					if (booking.BookingStatus == "Cancelled")
					{
						if (fu.Status == "Returned - Booking Made" || fu.Status == "Returned - Checked In")
						{
							fu.Status = "Pending";
							string revertNote = "Booking " + booking.BookingCode + " cancelled — returned to follow-up queue";
							if (string.IsNullOrWhiteSpace(fu.Notes) || !fu.Notes.Contains(revertNote))
							{
								fu.Notes = (string.IsNullOrWhiteSpace(fu.Notes) ? revertNote : (fu.Notes + " | " + revertNote));
							}
						}
					}
					else if (isQualifying)
					{
						fu.Status = "Completed";
						string doneNote = "Verified completed & paid wash (" + booking.BookingCode + ")";
						if (string.IsNullOrWhiteSpace(fu.Notes) || !fu.Notes.Contains(doneNote))
						{
							fu.Notes = (string.IsNullOrWhiteSpace(fu.Notes) ? doneNote : (fu.Notes + " | " + doneNote));
						}
					}
					else if (booking.BookingStatus == "In Queue" || booking.BookingStatus == "In Progress" || booking.BookingStatus == "Completed")
					{
						if (fu.Status == "Pending" || fu.Status == "Scheduled" || fu.Status == "Returned - Booking Made")
						{
							fu.Status = "Returned - Checked In";
						}
					}
					else if (booking.BookingStatus == "Pending" && (fu.Status == "Pending" || fu.Status == "Scheduled"))
					{
						fu.Status = "Returned - Booking Made";
					}
				}
			}
			catch
			{
			}
		}
		if (isQualifying && booking.CustomerId > 0 && (access.EnabledModules.Contains("BIAnalytics") || access.EnabledModules.Contains("PromotionOffers")))
		{
			try
			{
				await EnsureTenantSchemaAsync(db, access.CompanyId);
				if (!(await db.CustomerLoyaltyTransactions.AnyAsync((CustomerLoyaltyTransaction t) => t.CustomerId == booking.CustomerId && t.TransactionType == "Earn" && t.RewardTitle != null && t.RewardTitle.Contains(booking.BookingCode))))
				{
					db.CustomerLoyaltyTransactions.Add(new CustomerLoyaltyTransaction
					{
						CustomerId = booking.CustomerId,
						PointsDelta = ComputeWashLoyaltyPoints(booking.TotalAmount),
						TransactionType = "Earn",
						RewardTitle = "Completed Wash (" + booking.BookingCode + ")",
						Notes = $"Auto-earned +{ComputeWashLoyaltyPoints(booking.TotalAmount)} loyalty pts (₱{booking.TotalAmount:N2} service) on verified paid wash {booking.BookingCode}",
						CreatedByEmail = actorEmail,
						CreatedAt = now
					});
				}
			}
			catch
			{
			}
		}
		if (string.Equals(booking.BookingStatus, "Cancelled", StringComparison.OrdinalIgnoreCase) && booking.RedeemedLoyaltyPoints > 0 && booking.CustomerId > 0)
		{
			try
			{
				await EnsureTenantSchemaAsync(db, access.CompanyId);
				if (!(await db.CustomerLoyaltyTransactions.AnyAsync((CustomerLoyaltyTransaction t) => t.CustomerId == booking.CustomerId && t.TransactionType == "Refund" && t.RewardTitle != null && t.RewardTitle.Contains(booking.BookingCode))))
				{
					db.CustomerLoyaltyTransactions.Add(new CustomerLoyaltyTransaction
					{
						CustomerId = booking.CustomerId,
						PointsDelta = booking.RedeemedLoyaltyPoints,
						TransactionType = "Refund",
						RewardTitle = "Cancelled Booking Refund (" + booking.BookingCode + ")",
						Notes = $"Auto-refunded {booking.RedeemedLoyaltyPoints} pts after cancelling {booking.BookingCode}",
						CreatedByEmail = actorEmail,
						CreatedAt = now
					});
				}
			}
			catch
			{
			}
		}
		await db.SaveChangesAsync();
	}

	[HttpPut("bookings/{id}"), Authorize(Roles = "SuperAdmin,TenantAdmin,Admin,Manager")]
	public async Task<IActionResult> UpdateBooking(int id, [FromBody] UpdateBookingDto dto)
	{
		TenantAccessResult access = await ValidateAccessAsync("Bookings");
		if (!access.IsAuthorized)
		{
			return access.ErrorResult;
		}
		int companyId = access.CompanyId;
		TenantCrmDbContext db = await _tenantFactory.CreateDbContextAsync(companyId);
		try
		{
			await EnsureTenantSchemaAsync(db, companyId);
			Booking booking = await db.Bookings.Include((Booking b) => b.Payments).Include((Booking b) => b.BookingServices).FirstOrDefaultAsync((Booking b) => b.BookingId == id);
			if (booking == null)
			{
				return NotFound(new
				{
					message = $"Booking #{id} not found."
				});
			}
			bool wasCancelled = string.Equals(booking.BookingStatus, "Cancelled", StringComparison.OrdinalIgnoreCase);
			if (dto.ServiceIds != null && dto.ServiceIds.Count > 0)
			{
				List<int> distinctSvcIds = dto.ServiceIds.Distinct().ToList();
				List<Service> selectedServices = await db.Services.Where((Service s) => distinctSvcIds.Contains(s.ServiceId) && (s.IsActive || s.ServiceId == booking.ServiceId)).ToListAsync();
				if (selectedServices.Count > 0)
				{
					booking.ServiceId = selectedServices[0].ServiceId;
					if (booking.BookingServices.Any())
					{
						db.BookingServices.RemoveRange(booking.BookingServices);
					}
					foreach (Service svc in selectedServices)
					{
						db.BookingServices.Add(new BookingService
						{
							BookingId = booking.BookingId,
							ServiceId = svc.ServiceId,
							UnitPrice = svc.Price,
							Quantity = 1,
							Subtotal = svc.Price
						});
					}
					int svcSumDur = NormalizeDurationMinutes(selectedServices.Sum((Service s) => (s.DurationMinutes > 0) ? s.DurationMinutes : 30));
					if (!dto.DurationMinutes.HasValue)
					{
						booking.DurationMinutes = svcSumDur;
					}
					if (!dto.TotalAmount.HasValue || dto.TotalAmount.Value <= 0m)
					{
						booking.TotalAmount = selectedServices.Sum((Service s) => s.Price);
					}
				}
			}
			else if (dto.ServiceId.HasValue && dto.ServiceId.Value > 0)
			{
				Service svc2 = await db.Services.FindAsync(dto.ServiceId.Value);
				if (svc2 != null)
				{
					booking.ServiceId = svc2.ServiceId;
					if (booking.BookingServices.Any())
					{
						db.BookingServices.RemoveRange(booking.BookingServices);
					}
					db.BookingServices.Add(new BookingService
					{
						BookingId = booking.BookingId,
						ServiceId = svc2.ServiceId,
						UnitPrice = svc2.Price,
						Quantity = 1,
						Subtotal = svc2.Price
					});
					if (!dto.DurationMinutes.HasValue)
					{
						booking.DurationMinutes = NormalizeDurationMinutes((svc2.DurationMinutes > 0) ? svc2.DurationMinutes : 30);
					}
					if (!dto.TotalAmount.HasValue || dto.TotalAmount.Value <= 0m)
					{
						booking.TotalAmount = svc2.Price;
					}
				}
			}
			if (dto.DurationMinutes.HasValue && dto.DurationMinutes.Value > 0)
			{
				booking.DurationMinutes = Math.Clamp(dto.DurationMinutes.Value, 5, 480);
			}
			else if (booking.DurationMinutes <= 0)
			{
				booking.DurationMinutes = 30;
			}
			TimeSpan shopOffset = ResolveShopOffset(dto.TzOffsetMinutes);
			if (dto.BookingDate.HasValue)
			{
				Booking booking2 = booking;
				DateTime bookingDate;
				if (dto.BookingDate.Value.Kind == DateTimeKind.Local)
				{
					bookingDate = dto.BookingDate.Value.ToUniversalTime();
				}
				else
				{
					bookingDate = ((dto.BookingDate.Value.Kind == DateTimeKind.Utc) ? dto.BookingDate.Value : FromShopLocalToUtc(dto.BookingDate.Value, shopOffset));
				}
				booking2.BookingDate = bookingDate;
			}
			booking.ScheduledEndTime = booking.BookingDate.AddMinutes(booking.DurationMinutes);
			if (!IsStaffOnly && dto.EmployeeId.HasValue)
			{
				booking.EmployeeId = ((dto.EmployeeId.Value > 0) ? new int?(dto.EmployeeId.Value) : ((int?)null));
			}
			if (dto.TotalAmount.HasValue && dto.TotalAmount.Value > 0m)
			{
				booking.TotalAmount = dto.TotalAmount.Value;
			}
			if (!string.IsNullOrWhiteSpace(dto.BookingStatus))
			{
				if (IsStaffOnly && dto.BookingStatus.Equals("Cancelled", StringComparison.OrdinalIgnoreCase))
				{
					return StatusCode(403, new
					{
						error = "ROLE_FORBIDDEN",
						message = "Only Managers or Admins can cancel bookings."
					});
				}
				if (IsStaffOnly && (dto.BookingStatus == "In Progress" || dto.BookingStatus == "Completed") && !booking.EmployeeId.HasValue)
				{
					return BadRequest(new
					{
						message = "This job has no assigned detailer yet. A Manager or Admin must assign staff first."
					});
				}
				booking.BookingStatus = dto.BookingStatus;
			}
			bool scheduleRelevantChanged = !string.Equals(booking.BookingStatus, "Cancelled", StringComparison.OrdinalIgnoreCase) && (wasCancelled || dto.BookingDate.HasValue || dto.DurationMinutes.HasValue || (!IsStaffOnly && dto.EmployeeId.HasValue) || (dto.ServiceIds != null && dto.ServiceIds.Count > 0) || (dto.ServiceId.HasValue && dto.ServiceId.Value > 0));
			if (dto.Notes != null)
			{
				booking.Notes = dto.Notes;
			}
			if (booking.Payments.Any())
			{
				Payment pay = booking.Payments.First();
				bool currentlyPaid = booking.Payments.Any((Payment p) => string.Equals(p.PaymentStatus, "Paid", StringComparison.OrdinalIgnoreCase));
				if (!string.IsNullOrWhiteSpace(dto.PaymentMethod))
				{
					pay.PaymentMethod = dto.PaymentMethod;
				}
				if (!string.IsNullOrWhiteSpace(dto.PaymentStatus))
				{
					string normalizedPay = (string.Equals(dto.PaymentStatus, "Paid", StringComparison.OrdinalIgnoreCase) ? "Paid" : "Unpaid");
					if (currentlyPaid && normalizedPay != "Paid")
					{
						return BadRequest(new
						{
							message = "Once a booking is marked as Paid, it cannot be reverted back to Unpaid."
						});
					}
					pay.PaymentStatus = normalizedPay;
				}
				pay.Amount = booking.TotalAmount;
			}
			if (!scheduleRelevantChanged)
			{
				await db.SaveChangesAsync();
			}
			else
			{
				DateTime scheduleLocal = ToShopLocal(booking.BookingDate, shopOffset);
				DateTime startUtc = ((booking.BookingDate.Kind == DateTimeKind.Utc) ? booking.BookingDate : DateTime.SpecifyKind(booking.BookingDate, DateTimeKind.Utc));
				DateTime endUtc = startUtc.AddMinutes(booking.DurationMinutes);
				DateTime dayStartUtc = FromShopLocalToUtc(scheduleLocal.Date.AddDays(-1.0), shopOffset);
				DateTime dayEndUtc = FromShopLocalToUtc(scheduleLocal.Date.AddDays(2.0), shopOffset);
				IActionResult overlapErr = null;
				IExecutionStrategy strategy = db.Database.CreateExecutionStrategy();
				await strategy.ExecuteAsync(async () =>
				{
					await using IDbContextTransaction tx = await db.Database.BeginTransactionAsync();
					if (await AcquireSqlAppLockAsync(resource: $"CarwashBookingLock_C{companyId}_{scheduleLocal:yyyyMMdd}", db: db, tx: tx) < 0)
					{
						await tx.RollbackAsync();
						overlapErr = StatusCode(409, new
						{
							message = "Scheduling queue is busy right now. Please try again."
						});
					}
					else
					{
						List<Employee> freeStaff = GetAvailableStaffForInterval(await (from e in db.Employees.AsNoTracking()
							where e.IsActive
							orderby e.EmployeeName
							select e).ToListAsync(), await (from b in db.Bookings.AsNoTracking()
							where b.BookingId != id && b.BookingStatus != "Cancelled" && b.BookingDate >= dayStartUtc && b.BookingDate <= dayEndUtc
							select b).ToListAsync(), startUtc, endUtc, shopOffset, scheduleLocal.Date, id);
						if (booking.EmployeeId.HasValue && booking.EmployeeId.Value > 0)
						{
							if (!freeStaff.Any((Employee e) => e.EmployeeId == booking.EmployeeId.Value))
							{
								await tx.RollbackAsync();
								overlapErr = StatusCode(409, new
								{
									message = "Selected staff member already has an overlapping booking during this time window."
								});
								return;
							}
						}
						else
						{
							if (freeStaff.Count <= 0)
							{
								await tx.RollbackAsync();
								overlapErr = StatusCode(409, new
								{
									message = "No staff member is available for the requested time window."
								});
								return;
							}
							booking.EmployeeId = freeStaff[0].EmployeeId;
						}
						await db.SaveChangesAsync();
						await tx.CommitAsync();
					}
				});
				if (overlapErr != null)
				{
					return overlapErr;
				}
			}
			await ApplyBookingLifecycleSideEffectsAsync(db, booking, access, User.FindFirstValue("http://schemas.xmlsoap.org/ws/2005/05/identity/claims/emailaddress") ?? "system@carwashcrm.com");
			return Ok(new
			{
				success = true,
				bookingId = booking.BookingId,
				message = "Booking details updated successfully."
			});
		}
		finally
		{
			if (db != null)
			{
				((IDisposable)db).Dispose();
			}
		}
	}

	[HttpPut("bookings/{id}/assign-staff")]
	public async Task<IActionResult> AssignBookingStaff(int id, [FromQuery] int employeeId)
	{
		TenantAccessResult access = await ValidateAccessAsync("Bookings", "TenantAdmin", "Admin", "Manager");
		if (!access.IsAuthorized)
		{
			return access.ErrorResult;
		}
		int companyId = access.CompanyId;
		using TenantCrmDbContext db = await _tenantFactory.CreateDbContextAsync(companyId);
		await EnsureTenantSchemaAsync(db, companyId);
		Booking booking = await db.Bookings.FindAsync(id);
		if (booking == null)
		{
			return NotFound(new
			{
				message = "Booking not found."
			});
		}
		Employee emp = await db.Employees.FindAsync(employeeId);
		if (emp == null || !emp.IsActive)
		{
			return BadRequest(new
			{
				message = "Employee not found or inactive."
			});
		}
		if (!string.Equals(booking.BookingStatus, "Cancelled", StringComparison.OrdinalIgnoreCase))
		{
			DateTime bStartUtc = ((booking.BookingDate.Kind == DateTimeKind.Utc) ? booking.BookingDate : DateTime.SpecifyKind(booking.BookingDate, DateTimeKind.Utc));
			DateTime bEndUtc = GetBookingEndUtc(booking);
			if ((await (from b in db.Bookings.AsNoTracking()
				where b.BookingId != id && b.EmployeeId == (int?)employeeId && b.BookingStatus != "Cancelled" && b.BookingDate >= ((DateTime)bStartUtc).AddDays(-1.0) && b.BookingDate <= ((DateTime)bEndUtc).AddDays(1.0)
				select b).ToListAsync()).Any((Booking b) => IntervalsOverlap(bStartUtc, bEndUtc, b.BookingDate, GetBookingEndUtc(b))))
			{
				return StatusCode(409, new
				{
					message = "'" + emp.EmployeeName + "' already has an overlapping booking during this time window."
				});
			}
		}
		booking.EmployeeId = employeeId;
		await db.SaveChangesAsync();
		return Ok(new
		{
			success = true,
			message = $"Staff member '{emp.EmployeeName}' assigned to Booking {booking.BookingCode}."
		});
	}

	[HttpPut("bookings/{id}/status")]
	public async Task<IActionResult> UpdateBookingStatus(int id, [FromBody] UpdateStatusDto dto)
	{
		TenantAccessResult access = await ValidateAccessAsync("Bookings");
		if (!access.IsAuthorized)
		{
			return access.ErrorResult;
		}
		int companyId = access.CompanyId;
		using TenantCrmDbContext db = await _tenantFactory.CreateDbContextAsync(companyId);
		await EnsureTenantSchemaAsync(db, companyId);
		Booking booking = await db.Bookings.Include((Booking b) => b.Payments).FirstOrDefaultAsync((Booking b) => b.BookingId == id);
		if (booking == null)
		{
			return NotFound(new
			{
				message = $"Booking #{id} not found."
			});
		}
		if (IsStaffOnly && string.Equals(dto.Status, "Cancelled", StringComparison.OrdinalIgnoreCase))
		{
			return StatusCode(403, new
			{
				error = "ROLE_FORBIDDEN",
				message = "Only Managers or Admins can cancel bookings."
			});
		}
		if (IsStaffOnly && (dto.Status == "In Progress" || dto.Status == "Completed") && !booking.EmployeeId.HasValue)
		{
			return BadRequest(new
			{
				message = "This job has no assigned detailer yet. A Manager or Admin must assign staff first."
			});
		}
		booking.BookingStatus = dto.Status;
		if (!IsStaffOnly && dto.EmployeeId.HasValue && dto.EmployeeId.Value > 0)
		{
			booking.EmployeeId = dto.EmployeeId.Value;
		}
		await db.SaveChangesAsync();
		await ApplyBookingLifecycleSideEffectsAsync(db, booking, access, User.FindFirstValue("http://schemas.xmlsoap.org/ws/2005/05/identity/claims/emailaddress") ?? "system@carwashcrm.com");
		return Ok(new
		{
			success = true,
			bookingId = booking.BookingId,
			status = booking.BookingStatus,
			message = "Booking status updated successfully."
		});
	}

	[HttpPut("bookings/{id}/payment-status")]
	public async Task<IActionResult> UpdateBookingPaymentStatus(int id, [FromBody] UpdatePaymentStatusDto dto)
	{
		TenantAccessResult access = await ValidateAccessAsync("Bookings");
		if (!access.IsAuthorized)
		{
			return access.ErrorResult;
		}
		int companyId = access.CompanyId;
		using TenantCrmDbContext db = await _tenantFactory.CreateDbContextAsync(companyId);
		await EnsureTenantSchemaAsync(db, companyId);
		Booking booking = await db.Bookings.Include((Booking b) => b.Payments).FirstOrDefaultAsync((Booking b) => b.BookingId == id);
		if (booking == null)
		{
			return NotFound(new
			{
				message = $"Booking #{id} not found."
			});
		}
		string normalized = (string.Equals(dto.PaymentStatus, "Paid", StringComparison.OrdinalIgnoreCase) ? "Paid" : "Unpaid");
		if (normalized == "Paid" && string.Equals(booking.BookingStatus, "Cancelled", StringComparison.OrdinalIgnoreCase))
		{
			return BadRequest(new { message = "A Cancelled booking cannot be marked as Paid." });
		}
		if (normalized == "Paid" && dto.CompleteBooking && !string.Equals(booking.BookingStatus, "Completed", StringComparison.OrdinalIgnoreCase))
		{
			booking.BookingStatus = "Completed";
			booking.EndTime = DateTime.UtcNow;
			if (!booking.StartTime.HasValue) booking.StartTime = DateTime.UtcNow;
		}
		string method = string.IsNullOrWhiteSpace(dto.PaymentMethod) ? "Cash" : dto.PaymentMethod.Trim();
		string refNum = string.IsNullOrWhiteSpace(dto.ReferenceNumber) ? $"REF-{booking.BookingId:D4}" : dto.ReferenceNumber.Trim();
		if (booking.Payments.Any((Payment payment) => string.Equals(payment.PaymentStatus, "Paid", StringComparison.OrdinalIgnoreCase)) && normalized != "Paid")
		{
			return BadRequest(new
			{
				message = "Once a booking is marked as Paid, it cannot be reverted back to Unpaid."
			});
		}
		if (booking.Payments.Any())
		{
			foreach (Payment p in booking.Payments)
			{
				p.PaymentStatus = normalized;
				p.Amount = booking.TotalAmount;
				if (!string.IsNullOrWhiteSpace(dto.PaymentMethod)) p.PaymentMethod = method;
				if (!string.IsNullOrWhiteSpace(dto.ReferenceNumber)) p.ReferenceNumber = refNum;
				p.PaymentDate = DateTime.UtcNow;
			}
		}
		else
		{
			db.Payments.Add(new Payment
			{
				BookingId = booking.BookingId,
				Amount = booking.TotalAmount,
				PaymentMethod = method,
				PaymentStatus = normalized,
				PaymentDate = DateTime.UtcNow,
				ReferenceNumber = refNum
			});
		}
		await db.SaveChangesAsync();
		await ApplyBookingLifecycleSideEffectsAsync(db, booking, access, User.FindFirstValue("http://schemas.xmlsoap.org/ws/2005/05/identity/claims/emailaddress") ?? "system@carwashcrm.com");
		return Ok(new
		{
			success = true,
			bookingId = booking.BookingId,
			paymentStatus = normalized,
			promoRedemptionStatus = booking.PromoRedemptionStatus,
			message = $"Booking {booking.BookingCode} marked as {normalized}."
		});
	}


	[HttpDelete("bookings/{id}")]
	[Authorize(Roles = "SuperAdmin,TenantAdmin,Admin,Manager")]
	public async Task<IActionResult> DeleteBooking(int id)
	{
		TenantAccessResult access = await ValidateAccessAsync("Bookings", "TenantAdmin", "Admin", "Manager");
		if (!access.IsAuthorized)
		{
			return access.ErrorResult;
		}
		int companyId = access.CompanyId;
		using TenantCrmDbContext db = await _tenantFactory.CreateDbContextAsync(companyId);
		await EnsureTenantSchemaAsync(db, companyId);
		Booking booking = await db.Bookings.Include((Booking b) => b.Payments).FirstOrDefaultAsync((Booking b) => b.BookingId == id);
		if (booking == null)
		{
			return NotFound(new
			{
				message = "Booking not found."
			});
		}
		booking.BookingStatus = "Cancelled";
		await db.SaveChangesAsync();
		await ApplyBookingLifecycleSideEffectsAsync(db, booking, access, User.FindFirstValue("http://schemas.xmlsoap.org/ws/2005/05/identity/claims/emailaddress") ?? "tenant@carwashcrm.com");
		try
		{
			await _auditService.LogActionAsync(User.FindFirstValue("http://schemas.xmlsoap.org/ws/2005/05/identity/claims/nameidentifier") ?? "TenantUser", User.FindFirstValue("http://schemas.xmlsoap.org/ws/2005/05/identity/claims/emailaddress") ?? "tenant@carwashcrm.com", "Booking Cancelled", $"Bookings/{id}", "Success", "Cancelled booking '" + booking.BookingCode + "'", HttpContext.Connection.RemoteIpAddress?.ToString() ?? "Unknown");
		}
		catch
		{
		}
		return Ok(new
		{
			success = true,
			message = "Task/Booking cancelled successfully."
		});
	}

}