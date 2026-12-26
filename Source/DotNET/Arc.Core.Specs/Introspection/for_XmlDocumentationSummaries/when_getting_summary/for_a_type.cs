// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Introspection.for_XmlDocumentationSummaries.when_getting_summary;

public class for_a_type : Specification
{
    string _result;

    void Because() => _result = XmlDocumentationSummaries.Get(typeof(IntrospectionOptions));

    [Fact] void should_find_the_summary_in_the_application_directory() => _result.ShouldNotBeEmpty();
}
