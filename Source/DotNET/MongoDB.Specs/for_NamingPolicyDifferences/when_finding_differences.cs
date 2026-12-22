// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Serialization;

namespace Cratis.Arc.MongoDB.for_NamingPolicyDifferences;

public class when_finding_differences : Specification
{
    string[] _differences;

    void Because() => _differences = [.. NamingPolicyDifferences.Find(new DefaultNamingPolicy(), new RenamingPolicy(), [typeof(Invoice), typeof(Unsupported)])];

    [Fact] void should_report_only_the_names_that_differ() => _differences.Length.ShouldEqual(2);
    [Fact] void should_report_the_collection() => _differences[0].ShouldEqual($"collection for Invoice: '{new DefaultNamingPolicy().GetReadModelName(typeof(Invoice))}' -> 'bills'");
    [Fact] void should_report_the_field() => _differences[1].ShouldEqual($"field for Total: '{new DefaultNamingPolicy().GetPropertyName("Total")}' -> 'sum'");

    record Invoice(int Total, string Currency);

    record Unsupported(string Currency);

    sealed class RenamingPolicy : DefaultNamingPolicy
    {
        /// <inheritdoc/>
        protected override string GetPropertyNameImplementation(string name) => name == "Total" ? "sum" : base.GetPropertyNameImplementation(name);

        /// <inheritdoc/>
        protected override string GetReadModelNameImplementation(Type readModelType)
        {
            if (readModelType == typeof(Unsupported))
            {
                throw new NotSupportedException("Unsupported is not stored in MongoDB");
            }

            return readModelType == typeof(Invoice) ? "bills" : base.GetReadModelNameImplementation(readModelType);
        }
    }
}
