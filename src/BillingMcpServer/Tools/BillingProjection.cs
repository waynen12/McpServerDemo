namespace BillingMcpServer.Tools;

public sealed record MonthlyTotal(DateOnly Month, decimal Total);

public sealed record BillingProjection(
    IReadOnlyList<MonthlyTotal> HistoricalMonths,
    IReadOnlyList<MonthlyTotal> ProjectedMonths);
