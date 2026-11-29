using System.Reflection;
using System.Text.Json;
using BillingMcpServer.Domain;

namespace BillingMcpServer.Data;

/// <summary>
/// In-memory billing dataset, loaded once from an embedded JSON resource. Register as a singleton
/// so the dataset is parsed exactly once per process, not on every tool call.
/// </summary>
public sealed class BillingRepository
{
    private const string ResourceName = "BillingMcpServer.Data.billing-data.json";

    public Customer Customer { get; }

    public IReadOnlyList<Bill> Bills { get; }

    /// <summary>The <see cref="Bill"/> with the most recent <c>Month</c> in the dataset.</summary>
    public Bill CurrentBill { get; }

    private BillingRepository(Customer customer, IReadOnlyList<Bill> bills)
    {
        Customer = customer;
        Bills = bills;
        CurrentBill = bills.MaxBy(bill => bill.Month)
            ?? throw new InvalidOperationException("Billing dataset contains no bills.");
    }

    public static BillingRepository LoadFromEmbeddedResource() =>
        LoadFrom(typeof(BillingRepository).Assembly, ResourceName);

    private static readonly JsonSerializerOptions SerializerOptions = new() { PropertyNameCaseInsensitive = true };

    internal static BillingRepository LoadFrom(Assembly assembly, string resourceName)
    {
        using var stream = assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"Embedded resource '{resourceName}' was not found.");

        var dto = JsonSerializer.Deserialize<BillingDatasetDto>(stream, SerializerOptions)
            ?? throw new InvalidOperationException($"Embedded resource '{resourceName}' deserialized to null.");

        var customer = new Customer(dto.Customer.Name, dto.Customer.AccountNumber);
        var bills = dto.Bills.Select(ToBill).ToList();
        return new BillingRepository(customer, bills);
    }

    private static Bill ToBill(BillDto dto)
    {
        var lineItems = dto.LineItems.Select(ToLineItem).ToList();
        return Bill.Create(dto.Month, lineItems);
    }

    private static BillLineItem ToLineItem(BillLineItemDto dto) => dto switch
    {
        RecurringChargeDto r => new RecurringCharge(r.Description, r.Cost),
        CallChargeDto c => new CallCharge(c.Timestamp, c.CallerName, c.CallerNumber, c.DialledNumber, c.DurationSeconds, c.Cost),
        _ => throw new NotSupportedException($"Unknown bill line item DTO type '{dto.GetType()}'."),
    };
}
