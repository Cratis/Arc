// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Commands.for_ReadModelKeyProviders.when_resolving;

public class and_there_is_no_caller : Specification
{
    Exception?[] _exceptions;

    void Because() => _exceptions = new bool?[] { null, false, true }
        .Select(refuse => Catch.Exception(() => ReadModelKeyProviders.Resolve(new LookUpByAttribute<CallerSubject>(), new(typeof(object), typeof(object), null, RefuseUnidentifiedCallers: refuse))))
        .ToArray();

    [Fact] void should_report_no_caller_whatever_the_setting() => _exceptions.ShouldEachConformTo(exception => exception is ReadModelKeyResolutionDenied { Reason: ReadModelKeyRefusal.NoCaller });
}
