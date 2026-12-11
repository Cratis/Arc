// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Claims;
using Cratis.Arc.Authorization;
using Cratis.Arc.Commands;
using Cratis.Chronicle.ReadModels;
using Cratis.Execution;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Arc.Chronicle.Commands.for_CommandKeyResolutions.given;

public class a_resolution_scope : Specification
{
    protected Recorder _recorder;
    protected ClaimsPrincipal _principal;
    protected ICurrentPrincipalAccessor _accessor;
    protected ServiceProvider _services;
    protected CommandContextValues _values;
    protected CancellationTokenSource _cancellation;
    protected ResolveKeyWithAttribute<ProbeResolver> _declaration;
    IDisposable _frame;

    void Establish()
    {
        _recorder = new();
        _principal = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", "caller")], "test"));
        _accessor = Substitute.For<ICurrentPrincipalAccessor>();
        _accessor.Current.Returns(_ => _principal);
        _services = new ServiceCollection().AddSingleton(_accessor).AddSingleton(_recorder).BuildServiceProvider();
        _values = new();
        _cancellation = new();
        _declaration = new();
        _frame = AuthorizationCommandIdentity.Enter(_principal);
    }

    void Destroy()
    {
        _frame.Dispose();
        _services.Dispose();
        _cancellation.Dispose();
    }

    protected CommandContext ContextFor(Probe command, bool authorized = true) =>
        new(CorrelationId.New(), typeof(Probe), command, [], _values, ServiceProvider: _services, CancellationToken: _cancellation.Token)
        {
            AuthorizationGranted = authorized
        };

    public record Probe(string Key);

    public sealed class Recorder
    {
        public int Invocations;
        public Func<Probe, CancellationToken, ValueTask<ReadModelKey?>> Behaviour = (probe, _) => new(new ReadModelKey(probe.Key));
    }

    public sealed class ProbeResolver(Recorder recorder) : ICommandKeyResolver<Probe>
    {
        public ValueTask<ReadModelKey?> Resolve(Probe command, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref recorder.Invocations);
            return recorder.Behaviour(command, cancellationToken);
        }
    }
}
