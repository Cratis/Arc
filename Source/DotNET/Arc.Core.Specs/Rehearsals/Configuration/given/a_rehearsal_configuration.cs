// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Switching;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Arc.Rehearsals.Configuration.given;

public class a_rehearsal_configuration : Specification
{
    protected IRehearsalAccessor _accessor;
    protected RehearsalContext _context = RehearsalContext.Production;
    protected ServiceProvider _services;

    protected static RehearsalDefinition Staging { get; } = new("Staging", string.Empty, [], [], RehearsalChronicleSettings.Default);

    protected virtual void Register(IServiceCollection services)
    {
    }

    protected void InStaging() => _context = new(Staging, null, AvailabilityOverridePermission.None, RehearsalTrust.Scope);

    void Establish()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["PartnerApi:BaseUrl"] = "https://api.partner.com",
                ["PartnerApi:Timeout"] = "30",
                ["rehearsals:Staging:PartnerApi:BaseUrl"] = "https://sandbox.partner.com"
            })
            .Build();
        _accessor = Substitute.For<IRehearsalAccessor>();
        _accessor.Current.Returns(_ => _context);
        var services = new ServiceCollection()
            .AddSingleton<IConfiguration>(configuration)
            .AddRehearsal("Staging")
            .AddRehearsal("Demo")
            .AddRehearsalServices()
            .AddSingleton(_accessor);
        Register(services);
        _services = services.BuildServiceProvider();
    }

    void Destroy() => _services.Dispose();

    public class PartnerApiOptions
    {
        public string BaseUrl { get; set; } = string.Empty;

        public int Timeout { get; set; }
    }

    public class PartnerClient(string baseUrl)
    {
        public string BaseUrl { get; } = baseUrl;
    }
}
