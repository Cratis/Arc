// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Arc.EntityFrameworkCore.Observe.for_SqlServerChangeNotifier.given;

public class a_listening_notifier : Specification
{
    protected static readonly TimeSpan _timeout = TimeSpan.FromSeconds(10);

    protected SqlServerChangeNotifier _notifier;
    protected CancellationToken _listeningToken;
    protected Func<CancellationToken, Task> _rearm = _ => Task.CompletedTask;
    Action<SqlNotificationEventArgs>? _notify;

    async Task Establish()
    {
        _notifier = new SqlServerChangeNotifier(string.Empty, Substitute.For<IServiceBrokerManager>(), NullLogger<SqlServerChangeNotifier>.Instance)
        {
            DependencySetup = (notify, token) =>
            {
                if (_notify is not null)
                {
                    return _rearm(token);
                }

                _notify = notify;
                _listeningToken = token;
                return Task.CompletedTask;
            }
        };

        await _notifier.StartListening("TestEntities", "dbo", ["Id"], () => { });
    }

    protected void NotifyChange() => _notify?.Invoke(new(SqlNotificationType.Change, SqlNotificationInfo.Update, SqlNotificationSource.Data));

    async Task Destroy() => await _notifier.DisposeAsync().AsTask().WaitAsync(_timeout);
}
