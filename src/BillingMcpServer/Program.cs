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
                }
            }

            return result;
        });
    });

var app = builder.Build();

app.MapMcp();

app.Run();

public partial class Program;
