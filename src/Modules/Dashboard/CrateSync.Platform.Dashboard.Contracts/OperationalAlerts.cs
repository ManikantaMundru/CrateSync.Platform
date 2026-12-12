namespace CrateSync.Platform.Dashboard.Contracts;

public sealed record OperationalAlerts(
    DateTimeOffset AsOfUtc,
    long AgeingStockBalances,
    long UnavailableStockBalances,
    long AwaitingDispatch,
    long AwaitingReceipt,
    long? OverdueInvoices);
