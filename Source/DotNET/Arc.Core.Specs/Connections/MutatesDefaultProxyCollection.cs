// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Connections;

/// <summary>
/// Collection definition for specs that replace the process-wide <see cref="HttpClient.DefaultProxy"/>, which every
/// handler using the default proxy reads, so they never run alongside other specs.
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class MutatesDefaultProxyCollection
{
    /// <summary>
    /// The name of the collection.
    /// </summary>
    public const string Name = "MutatesDefaultProxy";
}
