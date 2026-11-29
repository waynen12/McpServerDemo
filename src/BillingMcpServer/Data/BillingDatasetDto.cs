using System.Text.Json.Serialization;

namespace BillingMcpServer.Data;

internal sealed record BillingDatasetDto(CustomerDto Customer, List<BillDto> Bills);

internal sealed record CustomerDto(string Name, string AccountNumber);

internal sealed record BillDto(DateOnly Month, List<BillLineItemDto> LineItems);

[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
[JsonDerivedType(typeof(RecurringChargeDto), "recurringCharge")]
[JsonDerivedType(typeof(CallChargeDto), "callCharge")]
internal abstract record BillLineItemDto;

internal sealed record RecurringChargeDto(string Description, decimal Cost) : BillLineItemDto;

internal sealed record CallChargeDto(
    DateTimeOffset Timestamp,
    string CallerName,
    string CallerNumber,
    string DialledNumber,
    int DurationSeconds,
    decimal Cost) : BillLineItemDto;
