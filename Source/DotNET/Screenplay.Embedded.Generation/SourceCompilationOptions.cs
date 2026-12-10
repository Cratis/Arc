// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Screenplay.Embedded.Generation;

/// <summary>
/// The effective compiler settings of the source being compiled.
/// </summary>
internal sealed record SourceCompilationOptions
{
    /// <summary>
    /// Gets the preprocessor symbols separated by semicolons.
    /// </summary>
    public string? DefineConstants { get; init; }

    /// <summary>
    /// Gets the language version the source is compiled with.
    /// </summary>
    public string? LanguageVersion { get; init; }

    /// <summary>
    /// Gets the project output type.
    /// </summary>
    public string? OutputType { get; init; }

    /// <summary>
    /// Gets the effective MSBuild compiler features.
    /// </summary>
    public string? Features { get; init; }

    /// <summary>
    /// Gets the namespaces allowed to declare interceptors.
    /// </summary>
    public string? InterceptorsNamespaces { get; init; }

    /// <summary>
    /// Gets the legacy interceptor namespaces.
    /// </summary>
    public string? InterceptorsPreviewNamespaces { get; init; }
}
