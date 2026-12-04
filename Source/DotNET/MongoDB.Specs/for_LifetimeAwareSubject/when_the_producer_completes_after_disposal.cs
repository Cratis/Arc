// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.MongoDB.for_LifetimeAwareSubject;

public class when_the_producer_completes_after_disposal : Specification
{
    LifetimeAwareSubject<int> _subject;
    IDisposable _subscription;
    int _stops;
    int _completions;

    void Establish()
    {
        _subject = LifetimeAwareSubject<int>.Create(() => _stops++, producerSignalsTermination: true);
        _subscription = _subject.Subscribe(_ => { }, () => _completions++);
        _subject.Dispose();
    }

    void Because() => _subject.OnCompleted();

    void Destroy() => _subscription.Dispose();

    [Fact] void should_stop_the_producer_once() => _stops.ShouldEqual(1);
    [Fact] void should_deliver_completion_to_the_subscriber() => _completions.ShouldEqual(1);
}
