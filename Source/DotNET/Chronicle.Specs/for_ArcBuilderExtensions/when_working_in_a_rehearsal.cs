// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Chronicle.Rehearsals;
using Cratis.Arc.Rehearsals;
using Cratis.Arc.Rehearsals.Configuration;
using Cratis.Chronicle;
using Cratis.Chronicle.Branches;
using Cratis.Chronicle.Observation;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Arc.Chronicle.for_ArcBuilderExtensions;

[Collection("UsesCurrentDirectory")]
public class when_working_in_a_rehearsal : given.a_chronicle_host
{
    EventStoreNamespaceName _requestNamespace;
    EventStoreNamespaceName _productionNamespace;
    IBranches _branches;
    PartnerApi _partnerApiInDelivery;

    void Establish()
    {
        var builder = ArcApplication.CreateBuilder();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["PartnerApi:BaseUrl"] = "https://api.partner.com",
            ["rehearsals:Staging:PartnerApi:BaseUrl"] = "https://sandbox.partner.com"
        });
        builder.AddCratisArc(configureBuilder: arc =>
        {
            arc.WithRehearsal("Staging", rehearsal => rehearsal.Chronicle(chronicle => chronicle.AllowMerge()));
            arc.Services.AddRehearsalOptions<PartnerApi>("PartnerApi", (options, section) => options.BaseUrl = section["BaseUrl"] ?? string.Empty);
            ConfigureChronicle(arc);
        });
        _host = builder.Build();
    }

    void Because()
    {
        var accessor = _host.Services.GetRequiredService<IRehearsalAccessor>();
        _host.Services.GetRequiredService<IRehearsals>().TryGet("Staging", out var staging);

        using (var production = _host.Services.CreateScope())
        {
            _productionNamespace = production.ServiceProvider.GetRequiredService<IEventStoreAccessor>().Namespace;
        }

        using (accessor.Enter(staging))
        {
            using var scope = _host.Services.CreateScope();
            _requestNamespace = scope.ServiceProvider.GetRequiredService<IEventStoreAccessor>().Namespace;
            _branches = scope.ServiceProvider.GetRequiredService<IBranches>();
        }

        var delivery = new ObserverDeliveryContext(EventStore, "Default~staging", "partner-notifier", ObserverDeliveryKind.Reactor, typeof(object));
        var entered = _host.Services.GetServices<IObserverDeliveryScope>().Select(_ => _.Enter(delivery)).ToArray();
        _partnerApiInDelivery = _host.Services.GetRequiredService<IRehearsalOptions<PartnerApi>>().Current;
        foreach (var scope in entered.Reverse())
        {
            scope.Dispose();
        }
    }

    [Fact] void should_append_in_production_outside_a_rehearsal() => _productionNamespace.ShouldEqual(EventStoreNamespaceName.Default);
    [Fact] void should_append_to_the_event_store_of_the_rehearsal() => _requestNamespace.ShouldEqual(new EventStoreNamespaceName("Default~staging"));
    [Fact] void should_give_the_branches_of_the_rehearsal() => _branches.ShouldBeOfExactType<RehearsalBranches>();
    [Fact] void should_resolve_the_configuration_of_the_rehearsal_in_a_delivery() => _partnerApiInDelivery.BaseUrl.ShouldEqual("https://sandbox.partner.com");

    public class PartnerApi
    {
        public string BaseUrl { get; set; } = string.Empty;
    }
}
