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

    [Theory]
    [InlineData(24)]
    [InlineData(25)]
    public void should_bound_nested_branches(int depth)
    {
        MessageCatalog ReadNested() => Load(root =>
        {
            JsonNode program = new JsonArray(new JsonArray("text", "ok"));
            for (var i = 0; i < depth; i++) program = new JsonArray(new JsonArray("select", "n", new JsonObject { ["other"] = program }));
            root["layers"]![1]!["messages"]![Title] = program;
        });
        if (depth > 24) Assert.ThrowsAny<JsonException>(ReadNested);
        else Assert.Equal("ok", ReadNested().Render(Title, new Dictionary<string, object?> { ["n"] = "x" }, CultureInfo.InvariantCulture)?.Text);
    }

    [Theory]
    [InlineData(1048576)]
    [InlineData(1048592)]
    public void should_read_at_most_one_byte_beyond_the_limit(int length)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "portable", "portable-project.json");
        var bytes = File.ReadAllBytes(path);
        using var input = new MemoryStream(length);
        input.Write(bytes);
        while (input.Length < length) input.WriteByte(32);
        input.Position = 0;
        if (length > 1048576) Assert.Throws<JsonException>(() => MessageCatalog.Load(input));
        else Assert.NotNull(MessageCatalog.Load(input));
        Assert.Equal(Math.Min(length, 1048577), input.Position);
    }

    [Theory]
    [InlineData("[]")]
    [InlineData("[[]]")]
    [InlineData("[[[\"i\",0,false,[]]]]")]
    public void should_reject_incomplete_cardinal_rules(string rule) => Assert.Throws<JsonException>(() => Load(root =>
        root["profiles"]!["en"]!["rules"]!["one"] = JsonNode.Parse(rule)));

    [Theory]
    [InlineData("=01")]
    [InlineData("=+1")]
    [InlineData("=-0")]
    [InlineData("=1.0")]
    [InlineData("=9007199254740992")]
    [InlineData("=1")]
    public void should_refuse_noncanonical_or_duplicate_exact_selectors(string extra)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "portable", "portable-project.json");
        var artifact = JsonNode.Parse(File.ReadAllText(path))!;
        artifact["layers"]![1]!["messages"]![Title] = "PLACEHOLDER";
        var program = "[[\"plural\",\"n\",{\"=1\":[],\"" + extra + "\":[],\"other\":[]}]]";
        var json = artifact.ToJsonString().Replace("\"PLACEHOLDER\"", program, StringComparison.Ordinal);
        using var input = new MemoryStream(Encoding.UTF8.GetBytes(json));
        Assert.Throws<JsonException>(() => MessageCatalog.Load(input));
    }

    static MessageCatalog Load(Action<JsonNode>? change = null)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "portable", "portable-project.json");
        var artifact = JsonNode.Parse(File.ReadAllText(path))!;
        change?.Invoke(artifact);
        using var input = new MemoryStream(Encoding.UTF8.GetBytes(artifact.ToJsonString(new JsonSerializerOptions { MaxDepth = 128 })));
        return MessageCatalog.Load(input);
    }
}
