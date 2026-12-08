namespace CrateSync.Platform.Invoicing.Domain.Invoices;

public readonly record struct InvoiceId
{
    public InvoiceId(Guid value)
    {
        if (value == Guid.Empty)
            throw new ArgumentException("Invoice ID cannot be empty.", nameof(value));

        Value = value;
    }

    public Guid Value { get; }

    public static InvoiceId New() => new(Guid.NewGuid());
    public static InvoiceId From(Guid value) => new(value);
}
