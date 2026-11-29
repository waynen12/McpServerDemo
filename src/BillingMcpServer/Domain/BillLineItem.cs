namespace BillingMcpServer.Domain;

public abstract record BillLineItem(decimal Cost);

public sealed record RecurringCharge(string Description, decimal Cost) : BillLineItem(Cost);

public sealed record CallCharge(
    DateTimeOffset Timestamp,
    string CallerName,
    string CallerNumber,
    string DialledNumber,
    int DurationSeconds,
    decimal Cost) : BillLineItem(Cost);
