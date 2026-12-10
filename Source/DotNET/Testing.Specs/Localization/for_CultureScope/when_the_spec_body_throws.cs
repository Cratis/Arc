// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;

namespace Cratis.Arc.Testing.Localization.for_CultureScope;

public class when_the_spec_body_throws : Specification
{
    (string Culture, string UICulture) _restored;
    Exception _failure;

    Task Because() => Task.Run(() =>
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("sv-SE");

        _failure = Catch.Exception(() =>
        {
            using var scope = CultureScope.For("nb");
            new CancellationToken(canceled: true).ThrowIfCancellationRequested();
        });

        _restored = (CultureInfo.CurrentCulture.Name, CultureInfo.CurrentUICulture.Name);
    });

    [Fact] void should_restore_the_previous_cultures() => _restored.ShouldEqual(("en-US", "sv-SE"));
    [Fact] void should_propagate_the_exception() => _failure.ShouldBeOfExactType<OperationCanceledException>();
}
