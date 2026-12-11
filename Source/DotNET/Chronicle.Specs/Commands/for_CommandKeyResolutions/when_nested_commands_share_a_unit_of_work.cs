// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Chronicle.Commands.for_CommandKeyResolutions;

public class when_nested_commands_share_a_unit_of_work : given.a_resolution_scope
{
    string _outer;
    string _nested;
    string _outerAgain;

    async Task Because()
    {
        var outer = ContextFor(new("outer-key"));
        var nested = ContextFor(new("nested-key"));
        _outer = (await CommandKeyResolutions.ResolveAsync(outer, _declaration))!.Value;
        _nested = (await CommandKeyResolutions.ResolveAsync(nested, _declaration))!.Value;
        _outerAgain = (await CommandKeyResolutions.ResolveAsync(outer, _declaration))!.Value;
    }

    [Fact] void should_resolve_the_outer_key() => _outer.ShouldEqual("outer-key");
    [Fact] void should_not_reuse_the_outer_key_for_the_nested_command() => _nested.ShouldEqual("nested-key");
    [Fact] void should_resolve_once_per_command() => _recorder.Invocations.ShouldEqual(2);
    [Fact] void should_reuse_the_result_of_the_same_command() => _outerAgain.ShouldEqual("outer-key");
}
