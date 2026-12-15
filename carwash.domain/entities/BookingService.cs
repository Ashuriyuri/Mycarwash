using System;

namespace carwash.domain.entities
{
    public class BookingService
    {
        public int BookingServiceId { get; set; }
        public int BookingId { get; set; }
        public Booking? Booking { get; set; }

        public int ServiceId { get; set; }
        public Service? Service { get; set; }

        public decimal UnitPrice { get; set; }
        public int Quantity { get; set; } = 1;
        public decimal Subtotal { get; set; }
    }
}
