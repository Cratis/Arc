// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Authorization;
using Cratis.Arc.Commands;

namespace Cratis.Arc.Chronicle.ReadModels.for_CommandReadModelLookup;

public class when_unidentified_callers_are_refused : given.a_caller_lookup
{
    void Establish()
    {
        _frame.Dispose();
        _principal = SystemPrincipal.WithRoles();
        _frame = AuthorizationCommandIdentity.Enter(_principal);
    }

    void Because() => Refuse<CommandWithCustomKey>();

    [Fact] void should_refuse_in_every_mode() => _exceptions.ShouldEachConformTo(exception => exception is ReadModelKeyResolutionDenied { Reason: ReadModelKeyRefusal.SystemCaller });

    class CommandWithCustomKey
    {
        public void Handle([LookUpBy<CustomKey>] Model model) { }
    }

    public sealed class CustomKey : IReadModelKeyProvider
    {
        public ReadModelKeyLookup Resolve(ReadModelKeyContext context) => ReadModelKeyLookup.Found("custom");
    }
}
