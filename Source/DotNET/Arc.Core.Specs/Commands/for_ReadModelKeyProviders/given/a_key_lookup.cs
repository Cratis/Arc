// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Claims;
using Cratis.Arc.Authorization;
using Microsoft.Extensions.Logging;

namespace Cratis.Arc.Commands.for_ReadModelKeyProviders.given;

public class a_key_lookup : Specification
{
    protected const string Key = "resolved-key";

    protected const string AnonymousClaim = "unverified-claim";

    protected static readonly ClaimsPrincipal _unauthenticated = new(new ClaimsIdentity([new Claim("sub", AnonymousClaim)]));
    protected static readonly ClaimsPrincipal _system = SystemPrincipal.WithRoles();
    protected static readonly ClaimsPrincipal _ordinary = new(new ClaimsIdentity([new Claim("sub", "caller-value")], "test"));

    protected RecordingLogger _logger;

    void Establish() => _logger = new();

    protected Outcome Resolve<TProvider>(ClaimsPrincipal caller, bool? refuseUnidentifiedCallers = null)
        where TProvider : class, IReadModelKeyProvider, new()
    {
        using var frame = AuthorizationCommandIdentity.Enter(caller);
        object? key = null;
        var request = refuseUnidentifiedCallers is { } refuse
            ? new ReadModelKeyProviderRequest(typeof(object), typeof(TheCommand), caller, _logger, refuse)
            : new ReadModelKeyProviderRequest(typeof(object), typeof(TheCommand), caller, _logger);
        var exception = Catch.Exception(() => key = ReadModelKeyProviders.Resolve(new LookUpByAttribute<TProvider>(), request));

        return new(key, exception);
    }

    protected record Outcome(object? Key, Exception? Exception)
    {
        public ReadModelKeyRefusal? Refusal => (Exception as ReadModelKeyResolutionDenied)?.Reason;
    }

    protected class TheCommand;

    public abstract class SuppliesKey : IReadModelKeyProvider
    {
        public int Calls { get; private set; }

        public ReadModelKeyLookup Resolve(ReadModelKeyContext context)
        {
            Calls++;
            return ReadModelKeyLookup.Found(Key);
        }
    }

    protected sealed class RecordingLogger : ILogger
    {
        public List<string> Warnings { get; } = [];

        public List<string> Refusals { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (logLevel == LogLevel.Warning)
            {
                Warnings.Add(formatter(state, exception));
            }
            else if (logLevel == LogLevel.Information)
            {
                Refusals.Add(formatter(state, exception));
            }
        }
    }
}
