using LS.FileReader.Attributes;

namespace LS.FileReader.Tests.Dtos
{
    public enum ShipmentStatus
    {
        Pending,
        Delivered
    }

    /// <summary>Declared out of column order on purpose: <see cref="Phone"/> comes first here but Order puts it second.</summary>
    public class TestShipment
    {
        [HeaderColumn("Phone", Order = 2, Example = "0125551001")]
        public string? Phone { get; set; }

        [HeaderColumn("Customer", "Customer Name", Order = 1, Required = true, Description = "Billing customer", Example = "Acme Sdn Bhd")]
        public string? Customer { get; set; }

        [HeaderColumn("Ship Date", Order = 3, Required = true)]
        public DateOnly ShipDate { get; set; }

        [HeaderColumn("Weight (kg)", Order = 4)]
        public decimal Weight { get; set; }

        [HeaderColumn("Pallets", Order = 5)]
        public int? Pallets { get; set; }

        [HeaderColumn("State", Order = 6, ListStrict = false)]
        public string? State { get; set; }

        [HeaderColumn("Status", Order = 7)]
        public ShipmentStatus Status { get; set; }

        [HeaderColumn("Fragile")]
        public bool Fragile { get; set; }

        [HeaderColumn("Picked Up At")]
        public DateTime? PickedUpAt { get; set; }
    }
}
