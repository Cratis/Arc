// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Cratis.Arc.Localization.for_MessageCatalog;

public class when_rendering_without_a_host
{
    const string Title = "app.hours.title";
    static readonly Dictionary<string, object?> _empty = [];

    [Theory]
    [InlineData("en", "Hours", "en")]
    [InlineData("nb", "Timer", "nb")]
    [InlineData("nb-NO", "Timer", "nb")]
    [InlineData("no", "Hours", "en")]
    [InlineData("fr", "Hours", "en")]
    [InlineData("ja-JP", "Hours", "en")]
    [InlineData("", "Hours", "en")]
    public void should_select_only_a_supplied_locale(string tag, string text, string locale) =>
        Assert.Equal(new CatalogMessage(text, locale), Load().Render(Title, _empty, CultureInfo.GetCultureInfo(tag)));

    [Fact]
    public void should_select_the_configured_default_before_english() =>
        Assert.Equal(new CatalogMessage("Timer", "nb"), Load(root => root["defaultLocale"] = "nb").Render(Title, _empty, CultureInfo.InvariantCulture));

    [Theory]
    [InlineData("version")]
    [InlineData("opcode")]
    [InlineData("pack")]
    public void should_refuse_an_incompatible_artifact_before_rendering(string change) => Assert.Throws<JsonException>(() => Load(root =>
    {
        if (change == "version") root["version"] = 2;
        if (change == "opcode") root["layers"]![1]!["messages"]![Title]![0]![0] = "future";
        if (change == "pack") root["layers"]![1]!["source"] = "pack";
    }));

    [Fact]
    public async Task should_keep_concurrent_cultures_independent()
    {
        var catalog = Load();
        var tasks = new[] { "en", "nb" }.Select(tag => Task.Run(() =>
        {
            var ambient = CultureInfo.CurrentCulture;
            var ui = CultureInfo.CurrentUICulture;
            var result = catalog.Render(Title, _empty, CultureInfo.GetCultureInfo(tag));
            Assert.Same(ambient, CultureInfo.CurrentCulture);
            Assert.Same(ui, CultureInfo.CurrentUICulture);
            return result?.Locale;
        }));
        Assert.Equal(["en", "nb"], await Task.WhenAll(tasks));
    }

    static MessageCatalog Load(Action<JsonNode>? change = null)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "portable", "portable-project.json");
        var artifact = JsonNode.Parse(File.ReadAllText(path))!;
        change?.Invoke(artifact);
        using var input = new MemoryStream(Encoding.UTF8.GetBytes(artifact.ToJsonString()));
        return MessageCatalog.Load(input);
    }
}
