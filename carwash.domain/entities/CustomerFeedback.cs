using System;

namespace carwash.domain.entities
{
    public class CustomerFeedback
    {
        public int FeedbackId { get; set; }

        public int? BookingId { get; set; }
        public Booking? Booking { get; set; }

        public int? BranchId { get; set; }
        public Branch? Branch { get; set; }

        public int CustomerId { get; set; }
        public Customer? Customer { get; set; }

        public string FeedbackType { get; set; } = "General / Overall Experience"; // Service Quality, Staff, Speed, Pricing, Facility, Complaint, General
        public int Rating { get; set; } = 5; // 1 to 5 stars
        public string? Comments { get; set; }
        public bool IsActive { get; set; } = true;
        public DateTime FeedbackDate { get; set; } = DateTime.UtcNow;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
