using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ModelBench.Running;

public static class JsonFile
{
    private const string UnwrittenSuffix = ".tmp";

    private static readonly JsonSerializerOptions Format = new JsonSerializerOptions
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
    };

    public static bool TryRead<T>(string file, [NotNullWhen(true)] out T? value)
        where T : class
    {
        value = null;
        if (!File.Exists(file))
        {
            return false;
        }

        try
        {
            value = JsonSerializer.Deserialize<T>(File.ReadAllText(file), Format);
            return value is not null;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    public static void Write<T>(string file, T value)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file) ?? "");
        File.WriteAllText(file + UnwrittenSuffix, JsonSerializer.Serialize(value, Format));
        File.Move(file + UnwrittenSuffix, file, overwrite: true);
    }
}
