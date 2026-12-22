// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reflection;
using Cratis.Arc.Validation;
using Cratis.Serialization;

namespace Cratis.Arc.MongoDB;

/// <summary>
/// Finds names that two naming policies give differently.
/// </summary>
static class NamingPolicyDifferences
{
    static readonly string[] _samplePropertyNames = ["SampleProperty", "Id", "UserId", "XMLName"];

    /// <summary>
    /// Finds the collection and field names that change when one naming policy replaces another.
    /// </summary>
    /// <param name="previous">The policy that was replaced.</param>
    /// <param name="current">The policy that replaced it.</param>
    /// <param name="readModelTypes">The read models to compare names for, in addition to sample names.</param>
    /// <returns>A description of each difference, computed as it is enumerated.</returns>
    /// <remarks>
    /// A name that either policy fails to give is left out, because a policy does not have to support every read model.
    /// </remarks>
    public static IEnumerable<string> Find(INamingPolicy previous, INamingPolicy current, IEnumerable<Type> readModelTypes)
    {
        var types = readModelTypes.Append(typeof(SampleReadModel)).ToArray();
        var collections = types.Select(type => Compare(
            $"collection for {type.Name}",
            previous,
            current,
            policy => policy.GetReadModelName(type)));
        var fields = types
            .SelectMany(type => ModelGraphValidator.PropertiesThroughReflection(type, BindingFlags.Public | BindingFlags.Instance))
            .Select(property => property.Name)
            .Concat(_samplePropertyNames)
            .Distinct()
            .Select(name => Compare($"field for {name}", previous, current, policy => policy.GetPropertyName(name)));

        return collections.Concat(fields).OfType<string>();
    }

    static string? Compare(string subject, INamingPolicy previous, INamingPolicy current, Func<INamingPolicy, string> getName)
    {
        try
        {
            var previousName = getName(previous);
            var currentName = getName(current);
            return previousName == currentName ? null : $"{subject}: '{previousName}' -> '{currentName}'";
        }
        catch (Exception)
        {
            // The comparison only feeds a warning, so a name a policy cannot give must not stop the host.
            return null;
        }
    }

    static class SampleReadModel;
}
