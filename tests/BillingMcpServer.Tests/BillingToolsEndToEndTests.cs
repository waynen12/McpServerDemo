using System.Text.Json;
using BillingMcpServer.Domain;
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

    private readonly WebApplicationFactory<Program> _factory = new();
    private readonly Lazy<Task<McpClient>> _client;

    public BillingToolsEndToEndTests()
    {
        _client = new(CreateClientAsync);
    }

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
