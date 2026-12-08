// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Introspection;

namespace Cratis.Arc.OptionsBinding;

/// <summary>
/// Binds <see cref="DevelopmentHeader"/> from configuration.
/// </summary>
internal static class DevelopmentHeaderBinding
{
    /// <summary>
    /// Gets how <see cref="DevelopmentHeader"/> is bound.
    /// </summary>
    internal static readonly ObjectType Bound = new(typeof(DevelopmentHeader), static () => new DevelopmentHeader(), Members);

    static Member[] Members() =>
    [
        Member.Of<DevelopmentHeader, string>("Name", Leaves.String, static _ => _.Name, static (o, v) => o.Name = v),
        Member.Of<DevelopmentHeader, string>("Value", Leaves.String, static _ => _.Value, static (o, v) => o.Value = v),
        Member.Of<DevelopmentHeader, string>("Description", Leaves.String, static _ => _.Description, static (o, v) => o.Description = v)
    ];
}
