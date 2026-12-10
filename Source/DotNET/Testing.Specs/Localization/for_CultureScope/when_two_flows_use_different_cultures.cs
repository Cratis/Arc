// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;

namespace Cratis.Arc.Testing.Localization.for_CultureScope;

public class when_two_flows_use_different_cultures : Specification
{
    (string Culture, string UICulture)[] _cultures;

    async Task Because()
    {
        var bothScopesEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var norwegian = ObserveCultures("nb", bothScopesEntered.Task);

        // Keep the French scope open until the Norwegian scope has read its cultures and disposed.
        var french = ObserveCultures("fr", norwegian);
        bothScopesEntered.SetResult();

        _cultures = await Task.WhenAll(norwegian, french).WaitAsync(TimeSpan.FromSeconds(5));
    }

    [Fact] void should_use_norwegian_in_the_first_flow() => _cultures[0].ShouldEqual(("nb", "nb"));
    [Fact] void should_use_french_in_the_second_flow() => _cultures[1].ShouldEqual(("fr", "fr"));

    static async Task<(string Culture, string UICulture)> ObserveCultures(string culture, Task resume)
    {
        using var scope = CultureScope.For(culture);
        await resume;
        return (CultureInfo.CurrentCulture.Name, CultureInfo.CurrentUICulture.Name);
    }
}
