// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Arc.Chronicle.Rehearsals;
using Cratis.Arc.Commands;
using Cratis.Arc.Rehearsals;
using Cratis.Chronicle;
using Cratis.Chronicle.Events;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Arc.Chronicle.Rehearsals.given;

/// <summary>
/// An Arc application connected to a Chronicle kernel, declaring the rehearsal Staging, which Chronicle may merge, and
/// Demo, which it may not. Each specification has its own event store.
/// </summary>
/// <param name="fixture">The <see cref="ChronicleKernelFixture"/>.</param>
public class an_application_with_rehearsals(ChronicleKernelFixture fixture) : Specification
{
    protected const string Staging = "Staging";
    protected const string Demo = "Demo";

    protected WebApplication _host;
    protected string _eventStore;
    protected EventSourceId _eventSourceId;

    async Task Establish()
    {
        // Short enough for the MongoDB database names Chronicle composes from it, such as '{event store}+es+Default~staging'.
        _eventStore = $"arc-{Guid.NewGuid().ToString("N")[..12]}";
        _eventSourceId = EventSourceId.New();

        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.AddCratisArc(configureBuilder: arc => arc
            .WithChronicle(options =>
            {
                options.EventStore = _eventStore;
                options.ConnectionString = fixture.ConnectionString;
            })
            .WithRehearsal(Staging, rehearsal => rehearsal.Chronicle(chronicle => chronicle.AllowMerge()))
            .WithRehearsal(Demo));
        _host = builder.Build();
        _host.UseCratisArc();
        await _host.StartAsync();

        // The host registers the declared rehearsals when it starts; this waits for that same registration.
        await _host.Services.GetRequiredService<IChronicleRehearsals>().RegisterAll(_eventStore, EventStoreNamespaceName.Default);
    }

    async Task Destroy()
    {
        await _host.StopAsync();
        await _host.DisposeAsync();
    }

    protected async Task<CommandResult> RunInRehearsal(string rehearsal, object command)
    {
        var declared = _host.Services.GetRequiredService<IRehearsals>().All.Single(_ => _.Name.Value == rehearsal);
        using var entered = _host.Services.GetRequiredService<IRehearsalAccessor>().Enter(declared);
        return await _host.Services.GetRequiredService<ICommandPipeline>().Execute(command);
    }

    protected Task<IEventStore> Production() =>
        _host.Services.GetRequiredService<IChronicleClient>().GetEventStore(_eventStore, EventStoreNamespaceName.Default);

    protected Task<IEventStore> Rehearsal(string rehearsal) =>
        _host.Services.GetRequiredService<IChronicleClient>().GetEventStore(_eventStore, RehearsalNamespaces.For(EventStoreNamespaceName.Default, new RehearsalName(rehearsal)));

    protected async Task<IImmutableList<AppendedEvent>> EventsIn(IEventStore eventStore) =>
        await eventStore.EventLog.GetFromSequenceNumber(EventSequenceNumber.First, _eventSourceId);
}
