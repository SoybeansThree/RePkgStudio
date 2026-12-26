using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using RePkgStudio.Core.Models;

namespace RePkgStudio.Core.Services;

public static class OutputManifestStore
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter() },
    };

    public static string GetPath(string outputDirectory) =>
        Path.Combine(outputDirectory, OutputManifest.FileName);

    public static OutputManifest? TryRead(string outputDirectory)
    {
        var path = GetPath(outputDirectory);
        if (!File.Exists(path))
        {
            return null;
        }

        try
        {
            var json = File.ReadAllText(path, Encoding.UTF8);
            return JsonSerializer.Deserialize<OutputManifest>(json, Options);
        }
        catch
        {
            return null;
        }
    }

    public static void Write(string outputDirectory, OutputManifest manifest)
    {
        Directory.CreateDirectory(outputDirectory);
        var path = GetPath(outputDirectory);
        var temp = path + ".tmp";
        var json = JsonSerializer.Serialize(manifest, Options);
        File.WriteAllText(temp, json, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        File.Move(temp, path, overwrite: true);
    }
}
