using System.Reflection;
using System.Text.Json;

namespace BillingMcpServer.ToolMetadata;

/// <summary>
/// Real tool descriptions, loaded once from an embedded JSON resource separate from the billing
/// dataset. The <c>AddListToolsFilter</c> registered in <c>Program.cs</c> rewrites <c>Tool.Description</c>
/// at <c>tools/list</c> time using this repository, so the compiled-in <c>[Description]</c> on each
/// tool method only ever serves as a placeholder fallback.
/// </summary>
public sealed class ToolMetadataRepository
{
    private const string ResourceName = "BillingMcpServer.ToolMetadata.tool-metadata.json";

    private readonly Dictionary<string, string> _descriptionsByToolName;
    private readonly Dictionary<string, Dictionary<string, string>> _parameterDescriptionsByToolName;

    private ToolMetadataRepository(
        Dictionary<string, string> descriptionsByToolName,
        Dictionary<string, Dictionary<string, string>> parameterDescriptionsByToolName)
    {
        _descriptionsByToolName = descriptionsByToolName;
        _parameterDescriptionsByToolName = parameterDescriptionsByToolName;
    }

    public static ToolMetadataRepository LoadFromEmbeddedResource() =>
        LoadFrom(typeof(ToolMetadataRepository).Assembly, ResourceName);

    private static readonly JsonSerializerOptions SerializerOptions = new() { PropertyNameCaseInsensitive = true };

    internal static ToolMetadataRepository LoadFrom(Assembly assembly, string resourceName)
    {
        using var stream = assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"Embedded resource '{resourceName}' was not found.");

        var dto = JsonSerializer.Deserialize<ToolMetadataFileDto>(stream, SerializerOptions)
            ?? throw new InvalidOperationException($"Embedded resource '{resourceName}' deserialized to null.");

        var descriptionsByToolName = dto.Tools.ToDictionary(tool => tool.Name, tool => tool.Description);
        var parameterDescriptionsByToolName = dto.Tools
            .Where(tool => tool.Parameters is not null)
            .ToDictionary(tool => tool.Name, tool => tool.Parameters!);
        return new ToolMetadataRepository(descriptionsByToolName, parameterDescriptionsByToolName);
    }

    public bool TryGetDescription(string toolName, out string description) =>
        _descriptionsByToolName.TryGetValue(toolName, out description!);

    public bool TryGetParameterDescriptions(string toolName, out Dictionary<string, string> parameterDescriptions) =>
        _parameterDescriptionsByToolName.TryGetValue(toolName, out parameterDescriptions!);
}

internal sealed record ToolMetadataFileDto(List<ToolMetadataEntryDto> Tools);

internal sealed record ToolMetadataEntryDto(string Name, string Description, Dictionary<string, string>? Parameters = null);
