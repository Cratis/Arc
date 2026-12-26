// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Linq;
using Cratis.Chronicle.ReadModels;
using Microsoft.Extensions.Logging;

namespace Cratis.Arc.Chronicle.ReadModels.for_ReadModelObservableExtensions.when_releasing_protected_values;

public class of_the_rows_of_a_list : Specification
{
    public record Person(int Id, string Name);

    IReadModels _readModels;
    Person[] _stored;
    Person[] _released;
    Person[] _served;
    int _releases;

    void Establish()
    {
        _readModels = Substitute.For<IReadModels>();
        _readModels.Release(Arg.Any<Person>()).Returns(call =>
        {
            Interlocked.Increment(ref _releases);
            return Task.FromResult(call.Arg<Person>() with { Name = $"readable {call.Arg<Person>().Id}" });
        });
        _stored = [.. Enumerable.Range(1, 40).Select(id => new Person(id, $"encrypted {id}"))];
    }

    async Task Because()
    {
        _released = [.. await Observable.Return<IEnumerable<Person>>(_stored).ReleaseProtected(_readModels).FirstAsync()];

        // What the pipeline does with every row when it is served.
        var interceptor = new ReadModelInterceptor<Person>(_readModels, Substitute.For<ILogger<ReadModelInterceptor<Person>>>());
        _served = [.. await Task.WhenAll(_released.Select(interceptor.Intercept))];
    }

    [Fact] void should_give_every_row_with_its_protected_values_readable() => _released.Select(row => row.Name).ShouldEqual(_stored.Select(row => $"readable {row.Id}"));
    [Fact] void should_keep_the_order_of_the_rows() => _released.Select(row => row.Id).ShouldEqual(_stored.Select(row => row.Id));
    [Fact] void should_not_release_a_row_again_when_it_is_served() => _releases.ShouldEqual(_stored.Length);
    [Fact] void should_serve_the_rows_as_they_were_released() => _served.ShouldEqual(_released);
}
