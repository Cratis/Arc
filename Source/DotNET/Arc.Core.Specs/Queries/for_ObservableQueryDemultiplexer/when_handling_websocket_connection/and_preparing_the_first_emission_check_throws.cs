// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Subjects;
using System.Text.Json;
using System.Text.Json.Serialization;
using Cratis.Execution;

namespace Cratis.Arc.Queries.for_ObservableQueryDemultiplexer.when_handling_websocket_connection;

public class and_preparing_the_first_emission_check_throws : given.a_guarded_websocket_connection
{
    readonly Subject<IEnumerable<Item>> _items = new();

    void Establish()
    {
        _streamingData = _items;
        _arcOptions.Value.JsonSerializerOptions.Converters.Add(new FailsOnFirstRead());
        _queryContextManager.Current.Returns(new QueryContext(
            QueryName,
            CorrelationId.New(),
            Paging.NotPaged,
            Sorting.None,
            new QueryArguments { ["id"] = new Version(1, 0) }));
    }

    Task Because() => RunConnection(async () =>
    {
        _items.OnNext([new Item(1)]);
        _items.OnNext([new Item(2)]);
        await WaitFor(() => CountQueryResultsFor(FirstQueryId) > 0);
    });

    [Fact] void should_report_the_subscription_error() => HasErrorFor(FirstQueryId).ShouldBeTrue();
    [Fact] void should_only_write_the_successful_emission() => CountQueryResultsFor(FirstQueryId).ShouldEqual(1);
    [Fact] void should_treat_the_next_emission_as_the_first() => _guardCalls.Single().IsFirstEmission.ShouldBeTrue();
    [Fact] void should_not_remove_an_item_the_client_never_received() =>
        ((JsonElement)DataOfQueryResultsFor(FirstQueryId).Single())
            .Deserialize<QueryResult>(_arcOptions.Value.JsonSerializerOptions)!.ChangeSet!.Removed.ShouldBeEmpty();

    void Destroy() => _items.Dispose();

    record Item(int Id);

    sealed class FailsOnFirstRead : JsonConverter<Version>
    {
        bool _hasRead;

        public override Version Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            if (!_hasRead)
            {
                _hasRead = true;
                throw new InvalidOperationException("The query argument could not be read.");
            }

            return Version.Parse(reader.GetString()!);
        }

        public override void Write(Utf8JsonWriter writer, Version value, JsonSerializerOptions options) =>
            writer.WriteStringValue(value.ToString());
    }
}
