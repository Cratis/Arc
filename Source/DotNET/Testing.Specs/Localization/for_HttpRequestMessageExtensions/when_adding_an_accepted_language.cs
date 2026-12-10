// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net.Http.Headers;

namespace Cratis.Arc.Testing.Localization.for_HttpRequestMessageExtensions;

public class when_adding_an_accepted_language : Specification
{
    readonly HttpRequestMessage _request = new(HttpMethod.Get, "/products");

    void Establish() => _request.Headers.AcceptLanguage.Add(new StringWithQualityHeaderValue("en", 0.5));

    void Because() => _request.WithAcceptLanguage("nb");

    [Fact] void should_include_both_languages_in_the_request() =>
        _request.Headers.AcceptLanguage.Select(language => language.Value).ShouldEqual(["en", "nb"]);

    void Destroy() => _request.Dispose();
}
