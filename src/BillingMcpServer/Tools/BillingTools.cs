using System.ComponentModel;
using BillingMcpServer.Data;
using BillingMcpServer.Domain;
using ModelContextProtocol.Server;

namespace BillingMcpServer.Tools;

[McpServerToolType]
public static class BillingTools
{
    private const int TrailingMonthCount = 6;
    private const int MaxProjectedMonths = 6;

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

    [McpServerTool(Name = "compare_current_bill_to_last_x_bills", UseStructuredContent = true)]
    [Description("Tool 2 description")]
    public static BillComparisonResult CompareCurrentBillToLastXBills(
        BillingRepository repository,
        [Description("Tool 2 x parameter description")] int x = 3)
    {
        var currentBill = repository.CurrentBill;
        var priorBillsAvailable = repository.Bills
            .Where(bill => bill.Month != currentBill.Month)
            .OrderByDescending(bill => bill.Month)
            .ToList();

        var effectiveX = Math.Clamp(x, 1, priorBillsAvailable.Count);
        var wasClamped = effectiveX != x;

        var priorBillTotals = priorBillsAvailable
            .Take(effectiveX)
            .OrderBy(bill => bill.Month)
            .Select(bill => new PriorBillTotal(bill.Month, bill.Total))
            .ToList();

        var averagePriorTotal = priorBillTotals.Average(bill => bill.Total);
        var deltaAbsolute = currentBill.Total - averagePriorTotal;
        var deltaPercentage = deltaAbsolute / averagePriorTotal * 100;

        string? clampNote = null;
        if (wasClamped)
        {
            clampNote = x > priorBillsAvailable.Count
                ? $"Requested comparison against {x} prior bills, but only {priorBillsAvailable.Count} are available; used all {priorBillsAvailable.Count}."
                : $"Requested comparison against {x} prior bills, but at least 1 is required; used 1.";
        }

        return new BillComparisonResult(
            CurrentBillTotal: currentBill.Total,
            PriorBillTotals: priorBillTotals,
            AveragePriorTotal: Math.Round(averagePriorTotal, 2, MidpointRounding.AwayFromZero),
            DeltaAbsolute: Math.Round(deltaAbsolute, 2, MidpointRounding.AwayFromZero),
            DeltaPercentage: Math.Round(deltaPercentage, 2, MidpointRounding.AwayFromZero),
            WasClamped: wasClamped,
            ClampNote: clampNote);
    }

    [McpServerTool(Name = "project_next_x_months", UseStructuredContent = true)]
    [Description("Tool 3 description")]
    public static BillingProjection ProjectNextXMonths(
        BillingRepository repository,
        [Description("x parameter placeholder")] int x = 3)
    {
        var projectedMonthCount = Math.Clamp(x, 0, MaxProjectedMonths);

        var historicalBills = repository.Bills
            .OrderByDescending(bill => bill.Month)
            .Take(TrailingMonthCount)
            .OrderBy(bill => bill.Month)
            .ToList();

        var (slope, intercept) = FitLinearTrend(historicalBills);

        var historicalMonths = historicalBills
            .Select(bill => new MonthlyTotal(bill.Month, bill.Total))
            .ToList();

        var lastHistoricalMonth = historicalBills[^1].Month;
        var projectedMonths = Enumerable.Range(1, projectedMonthCount)
            .Select(offset =>
            {
                var monthIndex = historicalBills.Count - 1 + offset;
                var projectedTotal = Math.Round(
                    (decimal)(intercept + slope * monthIndex), 2, MidpointRounding.AwayFromZero);
                return new MonthlyTotal(lastHistoricalMonth.AddMonths(offset), projectedTotal);
            })
            .ToList();

        return new BillingProjection(historicalMonths, projectedMonths);
    }

    private static (double Slope, double Intercept) FitLinearTrend(IReadOnlyList<Bill> trailingBills)
    {
        var xs = Enumerable.Range(0, trailingBills.Count).Select(i => (double)i).ToArray();
        var ys = trailingBills.Select(bill => (double)bill.Total).ToArray();

        var meanX = xs.Average();
        var meanY = ys.Average();

        var covariance = xs.Zip(ys, (x, y) => (x - meanX) * (y - meanY)).Sum();
        var variance = xs.Sum(x => (x - meanX) * (x - meanX));

        var slope = variance == 0 ? 0 : covariance / variance;
        var intercept = meanY - slope * meanX;
        return (slope, intercept);
    }
}
