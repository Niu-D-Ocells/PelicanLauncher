using System.Globalization;
using System.Text.Json;

namespace PelicanLauncher.Core.Localization;

public static class Strings
{
    private static readonly IReadOnlyDictionary<string, string> English = Load("en");
    private static readonly IReadOnlyDictionary<string, string> Spanish = Load("es");
    public static string Language { get; private set; } = Resolve(null, CultureInfo.CurrentUICulture);

    public static string Resolve(string? preference, CultureInfo system) => preference switch
    {
        "en" or "es" => preference,
        _ => system.TwoLetterISOLanguageName == "es" ? "es" : "en"
    };

    public static void Select(string? preference) => Language = Resolve(preference, CultureInfo.CurrentUICulture);

    public static IReadOnlyDictionary<string, string> Catalog(string language) =>
        language == "es" ? Spanish : English;

    public static string T(string key, params object?[] values)
    {
        var language = Language;
        var format = Catalog(language).GetValueOrDefault(key) ?? English[key];
        return values.Length == 0 ? format : string.Format(CultureInfo.GetCultureInfo(language), format, values);
    }

    // Do not mix OS or framework diagnostics in a different language into the UI.
    public static string ErrorText(Exception error)
    {
        if (error.TargetSite?.DeclaringType?.Assembly == typeof(Strings).Assembly) return error.Message;
        return error switch
        {
            HttpRequestException => T("NetworkError"),
            OperationCanceledException => T("Timeout"),
            UnauthorizedAccessException => T("AccessError"),
            JsonException => T("InvalidJson"),
            InvalidDataException => T("InvalidArchive"),
            IOException => T("FileError"),
            _ => T("UnexpectedError")
        };
    }

    private static Dictionary<string, string> Load(string language)
    {
        using var stream = typeof(Strings).Assembly.GetManifestResourceStream($"Strings.{language}.json")
            ?? throw new InvalidDataException(language);
        using var document = JsonDocument.Parse(stream);
        return document.RootElement.EnumerateObject()
            .ToDictionary(p => p.Name, p => p.Value.GetString() ?? "", StringComparer.Ordinal);
    }
}
