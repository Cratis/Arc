// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Introspection;

namespace Cratis.Arc.OptionsBinding;

/// <summary>
/// Binds <see cref="DevelopmentContextOptions"/> from configuration.
/// </summary>
internal static class DevelopmentContextOptionsBinding
{
    /// <summary>
    /// Gets how <see cref="DevelopmentContextOptions"/> is bound.
    /// </summary>
    internal static readonly ObjectType Bound = new(typeof(DevelopmentContextOptions), static () => new DevelopmentContextOptions(), Members);

    static Member[] Members() =>
    [
        Member.Of<DevelopmentContextOptions, bool>("ReplaceIdentityHeaders", Leaves.Bool, static _ => _.ReplaceIdentityHeaders, static (o, v) => o.ReplaceIdentityHeaders = v),
        Member.Of<DevelopmentContextOptions, IList<DevelopmentHeader>>("Headers", new ListType<DevelopmentHeader>(DevelopmentHeaderBinding.Bound), static _ => _.Headers, static (o, v) => o.Headers = v)
    ];
}
