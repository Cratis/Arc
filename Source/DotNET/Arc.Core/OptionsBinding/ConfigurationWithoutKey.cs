// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Primitives;

namespace Cratis.Arc.OptionsBinding;

/// <summary>
/// A view of a configuration section that hides one key path, so the stock binder never reads it.
/// </summary>
/// <param name="inner">The configuration to view.</param>
/// <param name="hiddenPath">The key path to hide, relative to <paramref name="inner"/>.</param>
internal sealed class ConfigurationWithoutKey(IConfiguration inner, string hiddenPath) : IConfigurationSection
{
    static readonly ConfigurationRoot _empty = new([]);

    /// <inheritdoc/>
    public string Key => (inner as IConfigurationSection)?.Key ?? string.Empty;

    /// <inheritdoc/>
    public string Path => (inner as IConfigurationSection)?.Path ?? string.Empty;

    /// <inheritdoc/>
    public string? Value
    {
        get => (inner as IConfigurationSection)?.Value;
        set
        {
            if (inner is IConfigurationSection section)
            {
                section.Value = value;
            }
        }
    }

    /// <inheritdoc/>
    public string? this[string key]
    {
        get => IsHidden(key) ? null : inner[key];
        set => inner[key] = value;
    }

    /// <inheritdoc/>
    public IConfigurationSection GetSection(string key) => IsHidden(key)
        ? _empty.GetSection(ConfigurationPath.Combine(Path, key))
        : View(inner.GetSection(key), key);

    /// <inheritdoc/>
    public IEnumerable<IConfigurationSection> GetChildren() =>
        inner.GetChildren().Where(child => !IsHidden(child.Key)).Select(child => View(child, child.Key));

    /// <inheritdoc/>
    public IChangeToken GetReloadToken() => inner.GetReloadToken();

    bool IsHidden(string key) =>
        string.Equals(key, hiddenPath, StringComparison.OrdinalIgnoreCase) ||
        key.StartsWith(hiddenPath + ConfigurationPath.KeyDelimiter, StringComparison.OrdinalIgnoreCase);

    IConfigurationSection View(IConfigurationSection section, string key)
    {
        var prefix = key + ConfigurationPath.KeyDelimiter;
        return hiddenPath.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
            ? new ConfigurationWithoutKey(section, hiddenPath[prefix.Length..])
            : section;
    }
}
