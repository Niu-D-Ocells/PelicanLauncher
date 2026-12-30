using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using PelicanLauncher.Core.Localization;
using PelicanLauncher.Core.Services;
using Xunit;

namespace PelicanLauncher.Tests;

public sealed class LocalizationTests
{
    [Theory]
    [InlineData(null, "es-ES", "es")]
    [InlineData(null, "es-MX", "es")]
    [InlineData(null, "en-US", "en")]
    [InlineData(null, "ja-JP", "en")]
    [InlineData("es", "de-DE", "es")]
    [InlineData("en", "es-AR", "en")]
    [InlineData("unknown", "fr-FR", "en")]
    public void ResolvesSystemAndOverride(string? setting, string culture, string expected) =>
        Assert.Equal(expected, Strings.Resolve(setting, CultureInfo.GetCultureInfo(culture)));

    [Fact]
    public void CatalogsHaveIdenticalKeysAndFormatArguments()
    {
        var en = Strings.Catalog("en");
        var es = Strings.Catalog("es");
        Assert.NotEmpty(en);
        Assert.Equal(en.Keys.Order(), es.Keys.Order());
        foreach (var key in en.Keys)
        {
            Assert.False(string.IsNullOrWhiteSpace(en[key]), $"en: {key}");
            Assert.False(string.IsNullOrWhiteSpace(es[key]), $"es: {key}");
            Assert.Equal(CompositeFormat.Parse(en[key]).MinimumArgumentCount,
                         CompositeFormat.Parse(es[key]).MinimumArgumentCount);
            Assert.Equal(Arguments(en[key]), Arguments(es[key]));
        }

        static string[] Arguments(string value) =>
            Regex.Matches(value, @"\{[0-9]+[^}]*\}").Select(m => m.Value).Order().ToArray();
    }

    [Fact]
    public void AllReferencedKeysAreTranslated()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root != null && !File.Exists(Path.Combine(root.FullName, "PelicanLauncher.sln")))
            root = root.Parent;
        Assert.NotNull(root);
        var used = new HashSet<string>();
        foreach (var file in Directory.EnumerateFiles(Path.Combine(root.FullName, "src"), "*", SearchOption.AllDirectories))
        {
            if (Path.GetExtension(file) is not (".cs" or ".axaml") ||
                file.Split(Path.DirectorySeparatorChar).Any(part => part is "obj" or "bin")) continue;
            var source = File.ReadAllText(file);
            foreach (Match match in Regex.Matches(source, """(?:\bT\("|DynamicResource L\.)(\w+)"""))
                used.Add(match.Groups[1].Value);
        }
        Assert.Equal(Strings.Catalog("en").Keys.Order(), used.Order());
    }

    [Fact]
    public void OldConfigUsesSystemAndPersistsOverrideWithoutChangingProfile()
    {
        var dir = Directory.CreateTempSubdirectory("launcher-lang-");
        try
        {
            var store = new ProfileStore(dir.FullName);
            File.WriteAllText(store.ConfigFilePath, """{"activeProfileId":"farm","profiles":[{"id":"farm","name":"Mi granja","enabledOptionalModIds":["Pelican4Ever.Chat"]}]}""");
            var config = store.LoadConfig();
            Assert.Null(config.Language);
            config.Language = "en";
            store.SaveConfig(config);
            var reloaded = store.LoadConfig();
            Assert.Equal("en", reloaded.Language);
            Assert.Equal("farm", reloaded.ActiveProfileId);
            Assert.Equal("Mi granja", reloaded.Profiles.Single().Name);
            Assert.Equal("Pelican4Ever.Chat", reloaded.Profiles.Single().EnabledOptionalModIds.Single());
        }
        finally { dir.Delete(true); }
    }
}
