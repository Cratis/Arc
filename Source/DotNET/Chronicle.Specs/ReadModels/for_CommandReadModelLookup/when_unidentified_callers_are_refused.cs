// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Authorization;
using Cratis.Arc.Commands;
using Microsoft.Extensions.Options;

namespace Cratis.Arc.Chronicle.ReadModels.for_CommandReadModelLookup;

public class when_unidentified_callers_are_refused : given.a_caller_lookup
{
    void Establish()
    {
        _frame.Dispose();
        _principal = SystemPrincipal.WithRoles();
        _frame = AuthorizationCommandIdentity.Enter(_principal);
        var options = new ArcOptions();
        options.Command.RefuseUnidentifiedKeyProviderCallers = true;
        _context = _context with { ServiceProvider = new ConfiguredServices(_context.ServiceProvider, Options.Create(options)) };
    }

    void Because() => Refuse<CommandWithCustomKey>();

    [Fact] void should_refuse_in_every_mode() => _exceptions.ShouldEachConformTo(exception => exception is ReadModelKeyResolutionDenied { Reason: ReadModelKeyRefusal.SystemCaller });

    sealed class ConfiguredServices(IServiceProvider services, IOptions<ArcOptions> options) : IServiceProvider
    {
        public object? GetService(Type serviceType) => serviceType == typeof(IOptions<ArcOptions>) ? options : services.GetService(serviceType);
    }

    class CommandWithCustomKey
    {
        public void Handle([LookUpBy<CustomKey>] Model model) { }
    }

    public sealed class CustomKey : IReadModelKeyProvider
    {
        public ReadModelKeyLookup Resolve(ReadModelKeyContext context) => ReadModelKeyLookup.Found("custom");
    }
}
