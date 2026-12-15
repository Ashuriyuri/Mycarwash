using System;

namespace carwash.domain.entities
{
    public class CustomerLoyaltyTransaction
    {
        public int TransactionId { get; set; }
        public int CustomerId { get; set; }
        public Customer? Customer { get; set; }
        public int? BookingId { get; set; }
        public Booking? Booking { get; set; }
        public int PointsDelta { get; set; }
        public string TransactionType { get; set; } = "Earn"; // Earn, Bonus, Redeem
        public string? RewardTitle { get; set; }
        public string? Notes { get; set; }
        public string? CreatedByEmail { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
