// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Linq;
using System.Reactive.Subjects;
using Cratis.Chronicle.ReadModels;

namespace Cratis.Arc.Chronicle.ReadModels.for_ReadModelObservableExtensions.when_releasing_protected_values;

public class and_a_newer_list_arrives : Specification
{
    public record Person(int Id, string Name);

    readonly List<string[]> _emissions = [];
    readonly TaskCompletionSource _firstMayFinish = new();

    void Because()
    {
        var readModels = Substitute.For<IReadModels>();
        readModels.Release(Arg.Any<Person>()).Returns(async call =>
        {
            var person = call.Arg<Person>();
            if (person.Name == "old")
            {
                await _firstMayFinish.Task;
            }

            return person with { Name = $"readable {person.Name}" };
        });

        var source = new Subject<IEnumerable<Person>>();
        using var subscription = source.ReleaseProtected(readModels).Subscribe(rows => _emissions.Add([.. rows.Select(row => row.Name)]));
        source.OnNext([new(1, "old")]);
        source.OnNext([new(1, "new")]);
        SpinWait.SpinUntil(() => _emissions.Count > 0, TimeSpan.FromSeconds(5));
        _firstMayFinish.SetResult();
        Thread.Sleep(100);
    }

    [Fact] void should_emit_one_list() => _emissions.Count.ShouldEqual(1);
    [Fact] void should_emit_only_the_newer_list() => _emissions[0].ShouldEqual(["readable new"]);
}
