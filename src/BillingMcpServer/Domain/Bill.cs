namespace BillingMcpServer.Domain;

/// <summary>One monthly billing statement. <paramref name="Month"/> is the first day of the billing month.</summary>
public sealed record Bill(DateOnly Month, decimal Total, IReadOnlyList<BillLineItem> LineItems)
{
    public static Bill Create(DateOnly month, IReadOnlyList<BillLineItem> lineItems) =>
        new(month, lineItems.Sum(item => item.Cost), lineItems);
}
