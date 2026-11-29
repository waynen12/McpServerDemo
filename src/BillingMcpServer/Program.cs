using System.Text.Json;
using System.Text.Json.Nodes;
using BillingMcpServer.Data;
using BillingMcpServer.ToolMetadata;
using ModelContextProtocol.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton(BillingRepository.LoadFromEmbeddedResource());
builder.Services.AddSingleton(ToolMetadataRepository.LoadFromEmbeddedResource());

builder.Services.AddMcpServer()
    .WithHttpTransport(options =>
    {
        options.SessionMode = HttpServerSessionMode.Stateless;
    })
    .WithToolsFromAssembly()
    .WithRequestFilters(requestFilters =>
    {
        requestFilters.AddListToolsFilter(next => async (context, cancellationToken) =>
        {
            var result = await next(context, cancellationToken);
            var toolMetadata = context.Services?.GetService<ToolMetadataRepository>();
            if (toolMetadata is not null)
            {
                foreach (var tool in result.Tools)
                {
                    if (toolMetadata.TryGetDescription(tool.Name, out var description))
                    {
                        tool.Description = description;
                    }

                    if (toolMetadata.TryGetParameterDescriptions(tool.Name, out var parameterDescriptions))
                    {
                        tool.InputSchema = ApplyParameterDescriptions(tool.InputSchema, parameterDescriptions);
                    }
                }
            }

            return result;
        });
    });

var app = builder.Build();

app.MapMcp();

app.Run();

static JsonElement ApplyParameterDescriptions(
    JsonElement inputSchema,
    Dictionary<string, string> parameterDescriptions)
{
    var schema = JsonNode.Parse(inputSchema.GetRawText())!.AsObject();
    if (schema["properties"] is JsonObject properties)
    {
        foreach (var (parameterName, description) in parameterDescriptions)
        {
            if (properties[parameterName] is JsonObject parameterSchema)
            {
                parameterSchema["description"] = description;
            }
        }
    }

    return JsonSerializer.SerializeToElement(schema);
}

public partial class Program;
