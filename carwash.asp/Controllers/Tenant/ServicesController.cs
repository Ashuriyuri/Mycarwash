#nullable disable warnings
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using carwash.asp.Services;
using carwash.domain.entities;
using carwash.infrastructure.Data;
using carwash.infrastructure.Services;
using carwash.asp.DTOs.Tenant;

namespace carwash.asp.Controllers;

[ApiController]
[Route("api/tenant")]
[Authorize]
public class ServicesController : TenantControllerBase
{
	public ServicesController(
		ITenantDbContextFactory tenantFactory,
		MasterCrmDbContext masterContext,
		IAuditService auditService,
		ISubscriptionEntitlementService entitlements,
		UserManager<IdentityUser> userManager)
		: base(tenantFactory, masterContext, auditService, entitlements, userManager)
	{
	}

	[HttpGet("services")]
	public async Task<IActionResult> GetServices([FromQuery] bool includeInactive = true)
	{
		TenantAccessResult access = await ValidateAccessAsync("ServicePackages");
		if (!access.IsAuthorized)
		{
			return access.ErrorResult;
		}
		int companyId = access.CompanyId;
		using TenantCrmDbContext db = await _tenantFactory.CreateDbContextAsync(companyId);
		await EnsureTenantSchemaAsync(db, companyId);
		IQueryable<Service> query = db.Services.AsNoTracking();
		if (!includeInactive)
		{
			query = query.Where((Service s) => s.IsActive);
		}
		List<Service> list = (from s in await query.ToListAsync()
			orderby (!string.IsNullOrWhiteSpace(s.ServiceCode) && s.ServiceCode.StartsWith("SVC-", StringComparison.OrdinalIgnoreCase) && int.TryParse(s.ServiceCode.Substring(4), out var result)) ? (0, result) : (1, s.ServiceId), s.ServiceCode, s.ServiceId
			select s).ToList();
		return Ok(list);
	}

	[HttpPost("services")]
	public async Task<IActionResult> CreateService([FromBody] ServiceDto dto)
	{
		TenantAccessResult access = await ValidateAccessAsync("ServicePackages", "TenantAdmin", "Admin", "Manager");
		if (!access.IsAuthorized)
		{
			return access.ErrorResult;
		}
		if (dto == null || string.IsNullOrWhiteSpace(dto.ServiceName))
		{
			return BadRequest(new { message = "Service name is required." });
		}
		if (dto.Price <= 0m)
		{
			return BadRequest(new { message = "Service price must be greater than zero." });
		}
		int companyId = access.CompanyId;
		using TenantCrmDbContext db = await _tenantFactory.CreateDbContextAsync(companyId);
		await EnsureTenantSchemaAsync(db, companyId);
		string code = dto.ServiceCode;
		if (string.IsNullOrWhiteSpace(code))
		{
			code = await GenerateUniqueCodeAsync(db.Services.Select((Service s) => s.ServiceCode), "SVC-", 3, fillGaps: true);
		}
		Service service = new Service
		{
			ServiceCode = code,
			ServiceName = dto.ServiceName.Trim(),
			Description = dto.Description?.Trim(),
			Price = dto.Price,
			DurationMinutes = NormalizeDurationMinutes(dto.DurationMinutes, 30, 360),
			IsActive = true,
			CreatedAt = DateTime.UtcNow
		};
		db.Services.Add(service);
		await db.SaveChangesAsync();
		return Ok(new
		{
			success = true,
			serviceId = service.ServiceId,
			serviceCode = service.ServiceCode,
			durationMinutes = service.DurationMinutes,
			message = "Service package created successfully."
		});
	}

	[HttpPut("services/{id}")]
	public async Task<IActionResult> UpdateService(int id, [FromBody] ServiceDto dto)
	{
		TenantAccessResult access = await ValidateAccessAsync("ServicePackages", "TenantAdmin", "Admin", "Manager");
		if (!access.IsAuthorized)
		{
			return access.ErrorResult;
		}
		if (dto == null || string.IsNullOrWhiteSpace(dto.ServiceName))
		{
			return BadRequest(new { message = "Service name is required." });
		}
		if (dto.Price <= 0m)
		{
			return BadRequest(new { message = "Service price must be greater than zero." });
		}
		int companyId = access.CompanyId;
		using TenantCrmDbContext db = await _tenantFactory.CreateDbContextAsync(companyId);
		await EnsureTenantSchemaAsync(db, companyId);
		Service service = await db.Services.FindAsync(id);
		if (service == null)
		{
			return NotFound(new { message = "Service not found." });
		}
		service.ServiceName = dto.ServiceName.Trim();
		service.Description = dto.Description?.Trim();
		service.Price = dto.Price;
		service.DurationMinutes = NormalizeDurationMinutes(dto.DurationMinutes, (service.DurationMinutes > 0) ? service.DurationMinutes : 30, 360);
		await db.SaveChangesAsync();
		return Ok(new
		{
			success = true,
			durationMinutes = service.DurationMinutes,
			message = "Service updated successfully without altering historical booking price snapshots."
		});
	}

	[HttpPut("services/{id}/toggle-status")]
	public async Task<IActionResult> ToggleServiceStatus(int id)
	{
		TenantAccessResult access = await ValidateAccessAsync("ServicePackages", "TenantAdmin", "Admin", "Manager");
		if (!access.IsAuthorized)
		{
			return access.ErrorResult;
		}
		int companyId = access.CompanyId;
		using TenantCrmDbContext db = await _tenantFactory.CreateDbContextAsync(companyId);
		Service service = await db.Services.FindAsync(id);
		if (service == null)
		{
			return NotFound(new { message = "Service not found." });
		}
		service.IsActive = !service.IsActive;
		await db.SaveChangesAsync();
		return Ok(new
		{
			success = true,
			isActive = service.IsActive,
			message = "Service successfully " + (service.IsActive ? "activated" : "deactivated") + "."
		});
	}

	[HttpDelete("services/{id}")]
	public async Task<IActionResult> DeleteService(int id)
	{
		TenantAccessResult access = await ValidateAccessAsync("ServicePackages", "TenantAdmin", "Admin", "Manager");
		if (!access.IsAuthorized)
		{
			return access.ErrorResult;
		}
		int companyId = access.CompanyId;
		using TenantCrmDbContext db = await _tenantFactory.CreateDbContextAsync(companyId);
		Service service = await db.Services.FindAsync(id);
		if (service == null)
		{
			return NotFound(new { message = "Service not found." });
		}
		service.IsActive = false;
		await db.SaveChangesAsync();
		return Ok(new
		{
			success = true,
			message = "Service package archived (marked Inactive)."
		});
	}
}
