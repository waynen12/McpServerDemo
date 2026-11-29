using System.ComponentModel;
using BillingMcpServer.Data;
using BillingMcpServer.Domain;
using ModelContextProtocol.Server;

namespace BillingMcpServer.Tools;

[McpServerToolType]
public static class BillingTools
{
    [McpServerTool(Name = "most_expensive_call_this_month", UseStructuredContent = true)]
    [Description("Tool 1 description")]
    public static CallCharge MostExpensiveCallThisMonth(BillingRepository repository)
    {
        var currentBill = repository.CurrentBill;
        return currentBill.LineItems
            .OfType<CallCharge>()
            .MaxBy(call => call.Cost)
            ?? throw new InvalidOperationException("The current bill has no call charges.");
    }
}
