using System;
using System.Collections.Generic;

namespace carwash.asp.DTOs.Tenant;

public class ConvertLeadRequestDto
{
	public int? ExistingCustomerId { get; set; }

	public string? CustomerName { get; set; }

	public string? ContactNumber { get; set; }

	public string? VehicleModel { get; set; }

	public string? EmailAddress { get; set; }

	public string? Address { get; set; }

	public string? Notes { get; set; }
}

public class ConvertReferralDto
{
	public string? VehicleInfo { get; set; }

	public string? EmailAddress { get; set; }
}

public class CreateActivityDto
{
	public string? ActivityType { get; set; }

	public string Subject { get; set; } = string.Empty;

	public string? Description { get; set; }

	public int? CustomerId { get; set; }

	public int? AssignedEmployeeId { get; set; }

	public DateTime? DueDate { get; set; }
}

public class CreateBookingDto
{
	public int CustomerId { get; set; }

	public string? NewCustomerName { get; set; }

	public string? NewCustomerPhone { get; set; }

	public string? NewCustomerEmail { get; set; }

	public string? NewCustomerVehicle { get; set; }

	public int ServiceId { get; set; }

	public List<int>? ServiceIds { get; set; }

	public int? EmployeeId { get; set; }

	public int? BranchId { get; set; }

	public decimal TotalAmount { get; set; }

	public string? PaymentMethod { get; set; }

	public bool OverrideConflict { get; set; }

	public string? BookingSource { get; set; }

	public string? Notes { get; set; }

	public string? BookingStatus { get; set; }

	public string? PaymentStatus { get; set; }

	public DateTime? BookingDate { get; set; }

	public int? DurationMinutes { get; set; }

	public int? TzOffsetMinutes { get; set; }

	public int? PromotionId { get; set; }

	public string? PromoCode { get; set; }

	public int RedeemPoints { get; set; } = 0;

	public bool IsWalkIn { get; set; } = false;

	public bool ApplyReferralReward { get; set; } = true;
}

public class CreateCampaignDto
{
	public string Title { get; set; } = string.Empty;

	public string TargetSegment { get; set; } = "All Active";

	public string Channel { get; set; } = "SMS";

	public string? PromoCode { get; set; }

	public string MessageBody { get; set; } = string.Empty;

	public bool CreateFollowUps { get; set; } = false;
}

public class CreateFeedbackDto
{
	public int? BookingId { get; set; }

	public int CustomerId { get; set; }

	public string? FeedbackType { get; set; } = "General / Overall Experience";

	public int Rating { get; set; } = 5;

	public string? Comments { get; set; }
}

public class CreateFollowUpDto
{
	public int CustomerId { get; set; }

	public int? AssignedEmployeeId { get; set; }

	public string Subject { get; set; } = string.Empty;

	public string? Notes { get; set; }

	public DateTime? ScheduledDate { get; set; }

	public string? Status { get; set; }
}

public class CreateLeadDto
{
	public string CustomerName { get; set; } = string.Empty;

	public string? ContactNumber { get; set; }

	public string? EmailAddress { get; set; }

	public string? VehicleModel { get; set; }

	public decimal EstimatedValue { get; set; }

	public string? LeadSource { get; set; }

	public string? Notes { get; set; }

	public int? AssignedEmployeeId { get; set; }
}

public class CreateOpportunityDto
{
	public string Title { get; set; } = string.Empty;

	public int? CustomerId { get; set; }

	public decimal EstimatedAmount { get; set; }

	public string? Stage { get; set; }

	public int ProbabilityPercent { get; set; } = 50;

	public DateTime? ExpectedCloseDate { get; set; }

	public int? AssignedEmployeeId { get; set; }

	public string? Notes { get; set; }
}

public class CreatePromotionDto
{
	public string PromoCode { get; set; } = string.Empty;

	public string Title { get; set; } = string.Empty;

	public string? Description { get; set; }

	public string? DiscountType { get; set; }

	public decimal DiscountValue { get; set; }

	public DateTime StartDate { get; set; }

	public DateTime EndDate { get; set; }

	public int MinInactiveDays { get; set; } = 0;
}

public class CreateReferralDto
{
	public int ReferrerCustomerId { get; set; }

	public string ReferredCustomerName { get; set; } = string.Empty;

	public string? ReferredCustomerPhone { get; set; }

	public string? RewardDescription { get; set; }
}

public class CreateServiceRequestDto
{
	public int CustomerId { get; set; }

	public DateTime? PreferredDate { get; set; }

	public string Description { get; set; } = string.Empty;

	public int? AssignedEmployeeId { get; set; }
}

public class CreateTeamAccountDto
{
	public string Email { get; set; } = string.Empty;

	public string Password { get; set; } = string.Empty;

	public string Role { get; set; } = "Staff";

	public int? BranchId { get; set; }

	public string? BranchName { get; set; }
}

public class CustomerCrmSnapshot
{
	public int CustomerId { get; set; }

	public string CustomerCode { get; set; } = string.Empty;

	public string CustomerName { get; set; } = string.Empty;

	public string ContactNumber { get; set; } = string.Empty;

	public string EmailAddress { get; set; } = string.Empty;

	public string VehicleInfo { get; set; } = string.Empty;

	public int VisitCount { get; set; }

	public decimal TotalSpent { get; set; }

	public DateTime? LastVisitDate { get; set; }

	public int DaysSinceLastVisit { get; set; }

	public string Segment { get; set; } = "New";

	public int PointsEarned { get; set; }

	public int PointsBonus { get; set; }

	public int PointsRedeemed { get; set; }

	public int PointsBalance { get; set; }
}

public class CustomerDto
{
	public string CustomerCode { get; set; } = string.Empty;

	public string CustomerName { get; set; } = string.Empty;

	public string? ContactNumber { get; set; }

	public string? EmailAddress { get; set; }

	public string? Address { get; set; }
}

public class EmployeeDto
{
	public string EmployeeCode { get; set; } = string.Empty;

	public string EmployeeName { get; set; } = string.Empty;

	public string? ContactNumber { get; set; }

	public string? Position { get; set; }

	public int? BranchId { get; set; }
}

public class ExecuteBiActionDto
{
	public string ActionType { get; set; } = string.Empty;

	public int TargetId { get; set; }

	public string? Notes { get; set; }
}

public class GeneratePromoFollowUpDto
{
	public int? CustomerId { get; set; }
}

public class InventoryDto
{
	public string MaterialName { get; set; } = string.Empty;

	public string? Description { get; set; }

	public decimal QuantityOnHand { get; set; }

	public decimal ReorderLevel { get; set; }

	public string? Unit { get; set; }
}

public class LoyaltyPointActionDto
{
	public int Points { get; set; }

	public string? RewardTitle { get; set; }

	public string? Notes { get; set; }
}

public class ResetTeamPasswordDto
{
	public string UserId { get; set; } = string.Empty;

	public string NewPassword { get; set; } = string.Empty;
}

public class SendTenantMessageDto
{
	public string Subject { get; set; } = string.Empty;

	public string Body { get; set; } = string.Empty;
}

public class ServiceDto
{
	public string ServiceCode { get; set; } = string.Empty;

	public string ServiceName { get; set; } = string.Empty;

	public string? Description { get; set; }

	public decimal Price { get; set; }

	public int DurationMinutes { get; set; } = 30;
}

public class UpdateActivityDto
{
	public string? ActivityType { get; set; }

	public string Subject { get; set; } = string.Empty;

	public string? Description { get; set; }

	public string? Status { get; set; }

	public DateTime? DueDate { get; set; }

	public int? AssignedEmployeeId { get; set; }
}

public class UpdateBookingDto
{
	public int? ServiceId { get; set; }

	public List<int>? ServiceIds { get; set; }

	public int? EmployeeId { get; set; }

	public decimal? TotalAmount { get; set; }

	public string? BookingStatus { get; set; }

	public string? Notes { get; set; }

	public string? PaymentMethod { get; set; }

	public string? PaymentStatus { get; set; }

	public DateTime? BookingDate { get; set; }

	public int? DurationMinutes { get; set; }

	public int? TzOffsetMinutes { get; set; }
}

public class UpdateFollowUpDto
{
	public string Status { get; set; } = "Completed";

	public string? Notes { get; set; }
}

public class UpdateLeadStatusDto
{
	public string Status { get; set; } = "Contacted";

	public string? Notes { get; set; }
}

public class UpdateOpportunityStageDto
{
	public string Stage { get; set; } = "Prospecting";

	public int? ProbabilityPercent { get; set; }

	public string? Notes { get; set; }
}

public class UpdatePaymentStatusDto
{
	public string PaymentStatus { get; set; } = "Unpaid";

	public string? PaymentMethod { get; set; }

	public string? ReferenceNumber { get; set; }

	public decimal? CashTendered { get; set; }

	public bool CompleteBooking { get; set; } = false;
}

public class UpdateReferralStatusDto
{
	public string? Status { get; set; }

	public string? RewardDescription { get; set; }
}

public class UpdateServiceRequestStatusDto
{
	public string Status { get; set; } = "Pending";

	public int? AssignedEmployeeId { get; set; }
}

public class UpdateStatusDto
{
	public string Status { get; set; } = "In Queue";

	public int? EmployeeId { get; set; }
}

public class BulkEmailCustomersDto
{
	public List<int>? CustomerIds { get; set; }
	public string Subject { get; set; } = string.Empty;
	public string Body { get; set; } = string.Empty;
}
