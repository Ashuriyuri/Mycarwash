using System;
using System.Collections.Generic;

namespace carwash.domain.entities
{
    public class Booking
    {
        public int BookingId { get; set; }
        public string BookingCode { get; set; } = string.Empty;

        public int CustomerId { get; set; }
        public Customer? Customer { get; set; }

        public int ServiceId { get; set; }
        public Service? Service { get; set; }

        public int? EmployeeId { get; set; }
        public Employee? Employee { get; set; }

        public DateTime BookingDate { get; set; } = DateTime.UtcNow;
        public int DurationMinutes { get; set; } = 30;
        public DateTime? ScheduledEndTime { get; set; }
        public DateTime? StartTime { get; set; }
        public DateTime? EndTime { get; set; }
        public string BookingStatus { get; set; } = "Pending";
        public decimal TotalAmount { get; set; }
        public string? Notes { get; set; }

        public int? BranchId { get; set; }
        public Branch? Branch { get; set; }

        public int? AppliedPromotionId { get; set; }
        public string? AppliedPromoCode { get; set; }
        public decimal DiscountAmount { get; set; }
        public string? PromoRedemptionStatus { get; set; } // null, "Applied", "Redeemed", "Voided"
        public int? RedeemedReferralId { get; set; }
        public int RedeemedLoyaltyPoints { get; set; } = 0;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public ICollection<BookingService> BookingServices { get; set; } = new List<BookingService>();
        public ICollection<Payment> Payments { get; set; } = new List<Payment>();
    }
}
