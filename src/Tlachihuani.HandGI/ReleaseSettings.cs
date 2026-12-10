using System.Text.Json;

namespace HandGI.App;

/// <summary>Reads the distribution defaults installed alongside the application components.</summary>
internal static class ReleaseSettings
{
    public const string FileName = "HandGI.ReleaseSettings.json";
    private static readonly Lazy<JsonElement?> Installed = new(() => Read(AppContext.BaseDirectory));

    public static JsonElement? ReadSection(string name, string? packageDirectory = null)
    {
        var root = packageDirectory is null ? Installed.Value : Read(packageDirectory);
        return root is { } document && document.TryGetProperty(name, out var section) ? section : null;
    }

    private static JsonElement? Read(string componentDirectory)
    {
        var path = Path.GetFullPath(Path.Combine(componentDirectory, "..", "Setup", FileName));
        FileStream source;
        try { source = File.OpenRead(path); }
        catch (FileNotFoundException) { return null; }
        catch (DirectoryNotFoundException) { return null; }

        using (source)
        using (var json = JsonDocument.Parse(source))
        {
            var root = json.RootElement;
            if (root.ValueKind != JsonValueKind.Object ||
                !root.TryGetProperty("FormatVersion", out var version) ||
                version.ValueKind != JsonValueKind.Number || !version.TryGetInt32(out var number) || number != 1)
                throw new InvalidDataException($"Unsupported release configuration in {path}.");
            return root.Clone();
        }
    }
}
