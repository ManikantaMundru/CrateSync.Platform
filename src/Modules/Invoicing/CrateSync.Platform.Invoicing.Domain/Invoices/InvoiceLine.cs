using CrateSync.Platform.BuildingBlocks.Domain;

namespace CrateSync.Platform.Invoicing.Domain.Invoices;

public sealed class InvoiceLine : Entity<Guid>
{
    private InvoiceLine()
    {
    }

    internal InvoiceLine(Guid id, Guid productVarietyId, int quantity, decimal packSize, decimal unitPrice)
        : base(id)
    {
        if (id == Guid.Empty || productVarietyId == Guid.Empty)
            throw new ArgumentException("Line and product identifiers are required.");
        if (quantity <= 0)
            throw new ArgumentOutOfRangeException(nameof(quantity));
        if (packSize <= 0 || decimal.Round(packSize, 3) != packSize)
            throw new ArgumentOutOfRangeException(nameof(packSize));
        if (unitPrice < 0 || decimal.Round(unitPrice, 2) != unitPrice)
            throw new ArgumentOutOfRangeException(nameof(unitPrice));

        ProductVarietyId = productVarietyId;
        Quantity = quantity;
        PackSize = packSize;
        UnitPrice = unitPrice;
    }

    public Guid ProductVarietyId { get; private set; }
    public int Quantity { get; private set; }
    public decimal PackSize { get; private set; }
    public decimal UnitPrice { get; private set; }
    public decimal LineTotal => Quantity * UnitPrice;
}

public sealed record InvoiceLineData(Guid Id, Guid ProductVarietyId, int Quantity, decimal PackSize, decimal UnitPrice);
