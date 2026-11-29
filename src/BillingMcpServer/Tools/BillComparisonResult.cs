namespace BillingMcpServer.Tools;

/// <summary>Result of comparing the <c>Current Bill</c> to its previous <c>x</c> bills.</summary>
public sealed record BillComparisonResult(
    decimal CurrentBillTotal,
    IReadOnlyList<PriorBillTotal> PriorBillTotals,
    decimal AveragePriorTotal,
    decimal DeltaAbsolute,
    decimal DeltaPercentage,
    bool WasClamped,
    string? ClampNote);

/// <summary>One prior <c>Bill</c>'s grand <c>Total</c>, tagged by its <c>Month</c>.</summary>
public sealed record PriorBillTotal(DateOnly Month, decimal Total);
