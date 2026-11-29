using System.Text.Json;
using BillingMcpServer.Domain;
using BillingMcpServer.Tools;
using Microsoft.AspNetCore.Mvc.Testing;
using ModelContextProtocol.Client;

namespace BillingMcpServer.Tests;

public sealed class BillingToolsEndToEndTests : IAsyncDisposable
{
    private const string ToolName = "most_expensive_call_this_month";
    private const string PlaceholderDescription = "Tool 1 description";
    private const string RealDescription =
        "Find the single costliest phone call on the customer's current bill. Returns when the call happened, " +
        "which company line placed it, the number dialled, how long it lasted, and what it cost -- useful for " +
        "investigating an unexpected charge.";

    private const string CompareToolName = "compare_current_bill_to_last_x_bills";
    private const string ComparePlaceholderDescription = "Tool 2 description";
    private const string ComparePlaceholderXDescription = "Tool 2 x parameter description";
    private const string CompareRealDescription =
        "Compare the customer's current bill total against the grand totals of however many prior bills you " +
        "specify, so you can tell whether spending is trending up or down. Returns the current total, each " +
        "requested prior month's total individually, and the delta (absolute and percentage) against the " +
        "average of those prior totals. If you ask for more history than exists, it uses everything available " +
        "and says so.";
    private const string CompareRealXDescription =
        "How many of the most recent prior bills to compare the current bill against. Defaults to 3 when " +
        "omitted. If this exceeds the available prior history, all available prior bills are used instead and " +
        "the response notes that it clamped.";

    private const string ProjectToolName = "project_next_x_months";
    private const string ProjectPlaceholderDescription = "Tool 3 description";
    private const string ProjectPlaceholderXDescription = "x parameter placeholder";
    private const string ProjectRealDescription =
        "Project likely billing totals for the next several months, based on a linear-regression trend fitted " +
        "over the customer's trailing 6 months of actual bills. Returns both the historical months the trend is " +
        "based on and the projected future months, so you can sanity-check the projection rather than trust an " +
        "opaque number.";
    private const string ProjectRealXDescription =
        "How many future months to project, starting the month after the most recent actual bill. Defaults to 3 " +
        "when omitted; capped at 6 regardless of what's requested, since the trend is only fitted over 6 months " +
        "of history.";

    private static readonly DateOnly[] ExpectedHistoricalMonths =
    {
        new(2026, 6, 1), new(2026, 7, 1), new(2026, 8, 1),
        new(2026, 9, 1), new(2026, 10, 1), new(2026, 11, 1),
    };

    private static readonly decimal[] ExpectedHistoricalTotals =
        { 107.66m, 100.37m, 119.17m, 114.73m, 107.73m, 138.49m };

    private readonly WebApplicationFactory<Program> _factory = new();
    private readonly Lazy<Task<McpClient>> _client;

    public BillingToolsEndToEndTests()
    {
        _client = new(CreateClientAsync);
    }

    private static string? GetParameterDescription(McpClientTool tool, string parameterName) =>
        tool.ProtocolTool.InputSchema
            .GetProperty("properties")
            .GetProperty(parameterName)
            .GetProperty("description")
            .GetString();

    private async Task<McpClient> CreateClientAsync()
    {
        var httpClient = _factory.CreateClient();
        var transport = new HttpClientTransport(
            new HttpClientTransportOptions
            {
                Endpoint = httpClient.BaseAddress!,
                TransportMode = HttpTransportMode.StreamableHttp,
            },
            httpClient,
            ownsHttpClient: true);

        return await McpClient.CreateAsync(transport);
    }

    [Fact]
    public async Task ToolsList_ReturnsJsonSourcedDescription_NotTheCompiledInPlaceholder()
    {
        var client = await _client.Value;

        var tools = await client.ListToolsAsync();
        var tool = Assert.Single(tools, t => t.Name == ToolName);

        Assert.Equal(RealDescription, tool.Description);
        Assert.NotEqual(PlaceholderDescription, tool.Description);
    }

    [Fact]
    public async Task ToolsList_CompareTool_ReturnsJsonSourcedDescriptionAndXParameterDescription()
    {
        var client = await _client.Value;

        var tools = await client.ListToolsAsync();
        var tool = Assert.Single(tools, t => t.Name == CompareToolName);

        Assert.Equal(CompareRealDescription, tool.Description);
        Assert.NotEqual(ComparePlaceholderDescription, tool.Description);

        var xParameterDescription = GetParameterDescription(tool, "x");

        Assert.Equal(CompareRealXDescription, xParameterDescription);
        Assert.NotEqual(ComparePlaceholderXDescription, xParameterDescription);
    }

    [Fact]
    public async Task ToolsCall_ReturnsTheHighestCostCallChargeOnTheCurrentBill()
    {
        var client = await _client.Value;

        var result = await client.CallToolAsync(ToolName, new Dictionary<string, object?>());

        Assert.NotEqual(true, result.IsError);
        Assert.NotNull(result.StructuredContent);
        var callCharge = JsonSerializer.Deserialize<CallCharge>(
            result.StructuredContent.Value.GetRawText(),
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

        Assert.NotNull(callCharge);
        Assert.Equal("Jordan Lee (Sales)", callCharge!.CallerName);
        Assert.Equal("+1-917-555-0201", callCharge.CallerNumber);
        Assert.Equal("+44-20-7946-0958", callCharge.DialledNumber);
        Assert.Equal(1832, callCharge.DurationSeconds);
        Assert.Equal(42.35m, callCharge.Cost);
        Assert.Equal(DateTimeOffset.Parse("2026-11-14T14:22:00+00:00"), callCharge.Timestamp);
    }

    [Fact]
    public async Task ToolsCall_CompareWithDefaultX_ComparesAgainstPreviousThreeBills()
    {
        var client = await _client.Value;

        var result = await client.CallToolAsync(CompareToolName, new Dictionary<string, object?>());

        Assert.NotEqual(true, result.IsError);
        Assert.NotNull(result.StructuredContent);
        var comparison = JsonSerializer.Deserialize<BillComparisonResult>(
            result.StructuredContent.Value.GetRawText(),
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

        Assert.NotNull(comparison);
        Assert.Equal(138.49m, comparison!.CurrentBillTotal);
        Assert.Equal(
            new[]
            {
                new PriorBillTotal(new DateOnly(2026, 8, 1), 119.17m),
                new PriorBillTotal(new DateOnly(2026, 9, 1), 114.73m),
                new PriorBillTotal(new DateOnly(2026, 10, 1), 107.73m),
            },
            comparison.PriorBillTotals);
        Assert.Equal(113.88m, comparison.AveragePriorTotal);
        Assert.Equal(24.61m, comparison.DeltaAbsolute);
        Assert.Equal(21.61m, comparison.DeltaPercentage);
        Assert.False(comparison.WasClamped);
        Assert.Null(comparison.ClampNote);
    }

    [Fact]
    public async Task ToolsCall_CompareWithExplicitXWithinRange_ComparesAgainstThatManyPriorBills()
    {
        var client = await _client.Value;

        var result = await client.CallToolAsync(
            CompareToolName,
            new Dictionary<string, object?> { ["x"] = 5 });

        Assert.NotEqual(true, result.IsError);
        Assert.NotNull(result.StructuredContent);
        var comparison = JsonSerializer.Deserialize<BillComparisonResult>(
            result.StructuredContent.Value.GetRawText(),
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

        Assert.NotNull(comparison);
        Assert.Equal(138.49m, comparison!.CurrentBillTotal);
        Assert.Equal(
            new[]
            {
                new PriorBillTotal(new DateOnly(2026, 6, 1), 107.66m),
                new PriorBillTotal(new DateOnly(2026, 7, 1), 100.37m),
                new PriorBillTotal(new DateOnly(2026, 8, 1), 119.17m),
                new PriorBillTotal(new DateOnly(2026, 9, 1), 114.73m),
                new PriorBillTotal(new DateOnly(2026, 10, 1), 107.73m),
            },
            comparison.PriorBillTotals);
        Assert.Equal(109.93m, comparison.AveragePriorTotal);
        Assert.Equal(28.56m, comparison.DeltaAbsolute);
        Assert.Equal(25.98m, comparison.DeltaPercentage);
        Assert.False(comparison.WasClamped);
        Assert.Null(comparison.ClampNote);
    }

    [Fact]
    public async Task ToolsCall_CompareWithXExceedingAvailableHistory_ClampsAndNotesIt()
    {
        var client = await _client.Value;

        var result = await client.CallToolAsync(
            CompareToolName,
            new Dictionary<string, object?> { ["x"] = 50 });

        Assert.NotEqual(true, result.IsError);
        Assert.NotNull(result.StructuredContent);
        var comparison = JsonSerializer.Deserialize<BillComparisonResult>(
            result.StructuredContent.Value.GetRawText(),
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

        Assert.NotNull(comparison);
        Assert.Equal(138.49m, comparison!.CurrentBillTotal);
        Assert.Equal(11, comparison.PriorBillTotals.Count);
        Assert.Equal(new DateOnly(2025, 12, 1), comparison.PriorBillTotals[0].Month);
        Assert.Equal(new DateOnly(2026, 10, 1), comparison.PriorBillTotals[^1].Month);
        Assert.Equal(108.31m, comparison.AveragePriorTotal);
        Assert.Equal(30.18m, comparison.DeltaAbsolute);
        Assert.Equal(27.86m, comparison.DeltaPercentage);
        Assert.True(comparison.WasClamped);
        Assert.NotNull(comparison.ClampNote);
    }

    [Fact]
    public async Task ToolsCall_CompareWithZeroX_ClampsUpToOneAndNotesIt()
    {
        var client = await _client.Value;

        var result = await client.CallToolAsync(
            CompareToolName,
            new Dictionary<string, object?> { ["x"] = 0 });

        Assert.NotEqual(true, result.IsError);
        Assert.NotNull(result.StructuredContent);
        var comparison = JsonSerializer.Deserialize<BillComparisonResult>(
            result.StructuredContent.Value.GetRawText(),
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

        Assert.NotNull(comparison);
        Assert.Equal(138.49m, comparison!.CurrentBillTotal);
        Assert.Equal(
            new[] { new PriorBillTotal(new DateOnly(2026, 10, 1), 107.73m) },
            comparison.PriorBillTotals);
        Assert.True(comparison.WasClamped);
        Assert.NotNull(comparison.ClampNote);
    }

    [Fact]
    public async Task ToolsCall_CompareWithNegativeX_ClampsUpToOneAndNotesIt()
    {
        var client = await _client.Value;

        var result = await client.CallToolAsync(
            CompareToolName,
            new Dictionary<string, object?> { ["x"] = -5 });

        Assert.NotEqual(true, result.IsError);
        Assert.NotNull(result.StructuredContent);
        var comparison = JsonSerializer.Deserialize<BillComparisonResult>(
            result.StructuredContent.Value.GetRawText(),
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

        Assert.NotNull(comparison);
        Assert.Equal(138.49m, comparison!.CurrentBillTotal);
        Assert.Equal(
            new[] { new PriorBillTotal(new DateOnly(2026, 10, 1), 107.73m) },
            comparison.PriorBillTotals);
        Assert.True(comparison.WasClamped);
        Assert.NotNull(comparison.ClampNote);
    }

    [Fact]
    public async Task ToolsList_ProjectTool_ReturnsJsonSourcedDescriptionAndXParameterDescription()
    {
        var client = await _client.Value;

        var tools = await client.ListToolsAsync();
        var tool = Assert.Single(tools, t => t.Name == ProjectToolName);

        Assert.Equal(ProjectRealDescription, tool.Description);
        Assert.NotEqual(ProjectPlaceholderDescription, tool.Description);

        var xParameterDescription = GetParameterDescription(tool, "x");

        Assert.Equal(ProjectRealXDescription, xParameterDescription);
        Assert.NotEqual(ProjectPlaceholderXDescription, xParameterDescription);
    }

    [Fact]
    public async Task ToolsCall_ProjectWithDefaultX_ProjectsThreeFutureMonthsOverTrailingSix()
    {
        var client = await _client.Value;

        var result = await client.CallToolAsync(ProjectToolName, new Dictionary<string, object?>());

        Assert.NotEqual(true, result.IsError);
        Assert.NotNull(result.StructuredContent);
        var projection = JsonSerializer.Deserialize<BillingProjection>(
            result.StructuredContent.Value.GetRawText(),
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

        Assert.NotNull(projection);
        Assert.Equal(ExpectedHistoricalMonths, projection!.HistoricalMonths.Select(m => m.Month));
        Assert.Equal(ExpectedHistoricalTotals, projection.HistoricalMonths.Select(m => m.Total));

        Assert.Equal(3, projection.ProjectedMonths.Count);
        Assert.Equal(
            new[] { new DateOnly(2026, 12, 1), new DateOnly(2027, 1, 1), new DateOnly(2027, 2, 1) },
            projection.ProjectedMonths.Select(m => m.Month));

        // Ordinary-least-squares fit over the historical totals above (x = 0..5): slope ~= 4.908286,
        // intercept ~= 102.420952; verifies the regression math itself, not just the response shape.
        Assert.Equal(
            new[] { 131.87m, 136.78m, 141.69m },
            projection.ProjectedMonths.Select(m => m.Total));
    }

    [Fact]
    public async Task ToolsCall_ProjectWithExplicitXWithinRange_ProjectsThatManyFutureMonths()
    {
        var client = await _client.Value;

        var result = await client.CallToolAsync(
            ProjectToolName,
            new Dictionary<string, object?> { ["x"] = 5 });

        Assert.NotEqual(true, result.IsError);
        Assert.NotNull(result.StructuredContent);
        var projection = JsonSerializer.Deserialize<BillingProjection>(
            result.StructuredContent.Value.GetRawText(),
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

        Assert.NotNull(projection);
        Assert.Equal(ExpectedHistoricalMonths, projection!.HistoricalMonths.Select(m => m.Month));
        Assert.Equal(5, projection.ProjectedMonths.Count);
        Assert.Equal(
            new[]
            {
                new DateOnly(2026, 12, 1), new DateOnly(2027, 1, 1), new DateOnly(2027, 2, 1),
                new DateOnly(2027, 3, 1), new DateOnly(2027, 4, 1),
            },
            projection.ProjectedMonths.Select(m => m.Month));
    }

    [Fact]
    public async Task ToolsCall_ProjectWithXAboveCap_CapsProjectionAtSixMonths()
    {
        var client = await _client.Value;

        var result = await client.CallToolAsync(
            ProjectToolName,
            new Dictionary<string, object?> { ["x"] = 50 });

        Assert.NotEqual(true, result.IsError);
        Assert.NotNull(result.StructuredContent);
        var projection = JsonSerializer.Deserialize<BillingProjection>(
            result.StructuredContent.Value.GetRawText(),
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

        Assert.NotNull(projection);
        Assert.Equal(ExpectedHistoricalMonths, projection!.HistoricalMonths.Select(m => m.Month));
        Assert.Equal(6, projection.ProjectedMonths.Count);
        Assert.Equal(new DateOnly(2027, 5, 1), projection.ProjectedMonths[^1].Month);
    }

    public async ValueTask DisposeAsync()
    {
        if (_client.IsValueCreated)
        {
            var client = await _client.Value;
            await client.DisposeAsync();
        }

        await _factory.DisposeAsync();
    }
}
