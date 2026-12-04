// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reflection;
using Cratis.Arc.Chronicle.Testing.Commands;
using Orleans;

namespace Cratis.Arc.Chronicle.for_ChronicleTestingAssembly;

public class when_inspecting_dependencies : Specification
{
    bool _referencesOrleansStreaming;

    void Because()
    {
        var assembly = typeof(CommandScenarioChronicleExtensions).Assembly;
        var references = assembly.GetReferencedAssemblies().Select(reference => reference.Name);
        var applicationParts = assembly.GetCustomAttributes<ApplicationPartAttribute>().Select(part => part.AssemblyName);
        _referencesOrleansStreaming = references.Concat(applicationParts).Contains("Orleans.Streaming", StringComparer.OrdinalIgnoreCase);
    }

    [Fact] void should_not_require_orleans_streaming() => _referencesOrleansStreaming.ShouldBeFalse();
}
