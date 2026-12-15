using System;

namespace carwash.domain.entities
{
    public class CustomerCampaign
    {
        public int CampaignId { get; set; }
        public string Title { get; set; } = string.Empty;
        public string TargetSegment { get; set; } = "All Active";
        public string Channel { get; set; } = "SMS";
        public string? PromoCode { get; set; }
        public string MessageBody { get; set; } = string.Empty;
        public int RecipientCount { get; set; }
        public string Status { get; set; } = "Sent";
        public string? SentByEmail { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
