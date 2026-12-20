// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Arc.EntityFrameworkCore.Observe.for_SqlServerChangeNotifier.given;

public class a_notifier : Specification
{
    protected static readonly TimeSpan _timeout = TimeSpan.FromSeconds(5);

    protected SqlServerChangeNotifier _notifier;
    protected IServiceBrokerManager _serviceBroker = Substitute.For<IServiceBrokerManager>();
    protected int _starts;
    protected int _stops;

    void Establish() => _notifier = new SqlServerChangeNotifier(
        string.Empty,
        _serviceBroker,
        NullLogger<SqlServerChangeNotifier>.Instance,
        _ =>
        {
            Interlocked.Increment(ref _starts);
            return false; // A compatible listener already exists, but Start still takes a reference.
        },
        _ =>
        {
            Interlocked.Increment(ref _stops);
            return false;
        });

    async Task Destroy() => await _notifier.DisposeAsync().AsTask().WaitAsync(_timeout);
}
