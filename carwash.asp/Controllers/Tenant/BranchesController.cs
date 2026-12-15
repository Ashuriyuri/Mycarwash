using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using carwash.asp.Services;
using carwash.domain.entities;
using carwash.infrastructure.Data;
using carwash.infrastructure.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace carwash.asp.Controllers;

[ApiController]
[Route("api/tenant")]
[Authorize]
public class BranchesController : TenantControllerBase
{
	public BranchesController(
		ITenantDbContextFactory tenantFactory,
		MasterCrmDbContext masterContext,
		IAuditService auditService,
		ISubscriptionEntitlementService entitlements,
		UserManager<IdentityUser> userManager)
		: base(tenantFactory, masterContext, auditService, entitlements, userManager)
	{
	}

	[HttpGet("branches")]
	public async Task<IActionResult> GetBranches()
	{
		TenantAccessResult access = await ValidateAccessAsync(null);
		if (!access.IsAuthorized)
		{
			return access.ErrorResult!;
		}
		int companyId = access.CompanyId;
		using TenantCrmDbContext db = await _tenantFactory.CreateDbContextAsync(companyId);
		return Ok(await (from b in db.Branches.AsNoTracking()
			where b.IsActive
			orderby b.BranchId
			select b).ToListAsync());
	}

	public sealed class UpdateBranchDto
	{
		public string BranchName { get; set; } = string.Empty;
		public string BranchAddress { get; set; } = string.Empty;
	}

	[HttpPut("branches/{id}")]
	public async Task<IActionResult> UpdateBranch(int id, [FromBody] UpdateBranchDto dto)
	{
		TenantAccessResult access = await ValidateAccessAsync(CrmModuleKeys.MultiBranch, "TenantAdmin", "Admin");
		if (!access.IsAuthorized)
		{
			return access.ErrorResult!;
		}
		if (dto == null || string.IsNullOrWhiteSpace(dto.BranchName))
		{
			return BadRequest(new { message = "Branch name is required." });
		}
		int companyId = access.CompanyId;
		using TenantCrmDbContext db = await _tenantFactory.CreateDbContextAsync(companyId);
		Branch? branch = await db.Branches.FindAsync(id);
		if (branch == null)
		{
			return NotFound(new { message = "Branch not found." });
		}
		string oldName = branch.BranchName;
		string newName = dto.BranchName.Trim();
		branch.BranchName = newName;
		branch.BranchAddress = dto.BranchAddress?.Trim() ?? string.Empty;
		await db.SaveChangesAsync();

		// Keep BranchName claims in sync so branch-locked Managers/Staff are never locked out after rename
		if (!string.Equals(oldName, newName, StringComparison.OrdinalIgnoreCase))
		{
			var branchClaims = await _masterContext.UserClaims
				.Where(uc => uc.ClaimType == "BranchName" && uc.ClaimValue == oldName)
				.ToListAsync();
			foreach (var claim in branchClaims)
			{
				bool belongsToCompany = await _masterContext.UserClaims.AnyAsync(c =>
					c.UserId == claim.UserId && c.ClaimType == "CompanyId" && c.ClaimValue == companyId.ToString());
				if (belongsToCompany)
				{
					claim.ClaimValue = newName;
				}
			}
			await _masterContext.SaveChangesAsync();
		}

		return Ok(new
		{
			success = true,
			message = $"Branch '{branch.BranchName}' updated successfully."
		});
	}

	public sealed class CreateBranchStaffItemDto
	{
		public string StaffName { get; set; } = string.Empty;
		public string Position { get; set; } = "Carwash Specialist";
		public string ContactNumber { get; set; } = string.Empty;
		public string? Email { get; set; }
		public string? Password { get; set; }
	}

	public sealed class CreateBranchDto
	{
		public string BranchName { get; set; } = string.Empty;
		public string BranchAddress { get; set; } = string.Empty;
		public string? ManagerName { get; set; }
		public string? ManagerPhone { get; set; }
		public string? ManagerEmail { get; set; }
		public string? ManagerPassword { get; set; }
		public List<CreateBranchStaffItemDto>? StaffMembers { get; set; }
	}

	[HttpPost("branches")]
	public async Task<IActionResult> CreateBranch([FromBody] CreateBranchDto dto)
	{
		TenantAccessResult access = await ValidateAccessAsync(CrmModuleKeys.MultiBranch, "TenantAdmin", "Admin");
		if (!access.IsAuthorized)
		{
			return access.ErrorResult!;
		}
		if (dto == null || string.IsNullOrWhiteSpace(dto.BranchName))
		{
			return BadRequest(new { message = "Branch name is required." });
		}

		int companyId = access.CompanyId;
		using TenantCrmDbContext db = await _tenantFactory.CreateDbContextAsync(companyId);
		await EnsureTenantSchemaAsync(db, companyId);

		string bName = dto.BranchName.Trim();
		if (await db.Branches.AnyAsync(b => b.IsActive && b.BranchName.ToLower() == bName.ToLower()))
		{
			return BadRequest(new { message = $"An active branch named '{bName}' already exists." });
		}

		Branch branch = new Branch
		{
			BranchName = bName,
			BranchAddress = dto.BranchAddress?.Trim() ?? string.Empty,
			IsActive = true,
			CreatedAt = DateTime.UtcNow
		};
		db.Branches.Add(branch);
		await db.SaveChangesAsync();

		var company = await _masterContext.Companies.AsNoTracking().FirstOrDefaultAsync(c => c.CompanyId == companyId);
		int createdStaffCount = 0;
		int createdLoginsCount = 0;

		async Task TryCreateLoginAsync(string? email, string? password, string roleName)
		{
			if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password)) return;
			string cleanEmail = email.Trim();
			var existingUser = await _userManager.FindByEmailAsync(cleanEmail);
			if (existingUser != null) return;

			var newUser = new IdentityUser
			{
				UserName = cleanEmail,
				Email = cleanEmail,
				EmailConfirmed = true
			};
			var createRes = await _userManager.CreateAsync(newUser, password);
			if (createRes.Succeeded)
			{
				await _userManager.AddToRoleAsync(newUser, roleName);
				await _userManager.AddClaimAsync(newUser, new Claim("CompanyId", companyId.ToString()));
				if (company != null)
				{
					await _userManager.AddClaimAsync(newUser, new Claim("CompanyCode", company.CompanyCode));
					await _userManager.AddClaimAsync(newUser, new Claim("CompanyName", company.CompanyName));
				}
				await _userManager.AddClaimAsync(newUser, new Claim("BranchId", branch.BranchId.ToString()));
				await _userManager.AddClaimAsync(newUser, new Claim("BranchName", branch.BranchName));
				createdLoginsCount++;
			}
		}

		if (!string.IsNullOrWhiteSpace(dto.ManagerName))
		{
			string mgrCode = await GenerateUniqueCodeAsync(db.Employees.Select(e => e.EmployeeCode), "EMP-");
			db.Employees.Add(new Employee
			{
				EmployeeCode = mgrCode,
				EmployeeName = dto.ManagerName.Trim(),
				ContactNumber = dto.ManagerPhone?.Trim() ?? string.Empty,
				Position = "Branch Manager / Supervisor",
				BranchId = branch.BranchId,
				IsActive = true,
				CreatedAt = DateTime.UtcNow
			});
			await db.SaveChangesAsync();
			createdStaffCount++;
			await TryCreateLoginAsync(dto.ManagerEmail, dto.ManagerPassword, "Manager");
		}

		if (dto.StaffMembers != null && dto.StaffMembers.Count > 0)
		{
			foreach (var st in dto.StaffMembers)
			{
				if (string.IsNullOrWhiteSpace(st.StaffName)) continue;
				string stCode = await GenerateUniqueCodeAsync(db.Employees.Select(e => e.EmployeeCode), "EMP-");
				db.Employees.Add(new Employee
				{
					EmployeeCode = stCode,
					EmployeeName = st.StaffName.Trim(),
					ContactNumber = st.ContactNumber?.Trim() ?? string.Empty,
					Position = string.IsNullOrWhiteSpace(st.Position) ? "Carwash Specialist" : st.Position.Trim(),
					BranchId = branch.BranchId,
					IsActive = true,
					CreatedAt = DateTime.UtcNow
				});
				await db.SaveChangesAsync();
				createdStaffCount++;
				await TryCreateLoginAsync(st.Email, st.Password, "Staff");
			}
		}

		return Ok(new
		{
			success = true,
			branchId = branch.BranchId,
			branchName = branch.BranchName,
			createdStaffCount,
			createdLoginsCount,
			message = $"Branch '{branch.BranchName}' created with {createdStaffCount} staff member(s) and {createdLoginsCount} login account(s)."
		});
	}
}
