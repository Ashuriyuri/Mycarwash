using System;

namespace carwash.domain.entities
{
    public class MaterialInventory
    {
        public int MaterialInventoryId { get; set; }
        public string MaterialName { get; set; } = string.Empty;
        public string? Description { get; set; }
        public decimal QuantityOnHand { get; set; }
        public decimal ReorderLevel { get; set; }
        public string Unit { get; set; } = "Pcs";
        public DateTime LastUpdatedAt { get; set; } = DateTime.UtcNow;
    }
}
