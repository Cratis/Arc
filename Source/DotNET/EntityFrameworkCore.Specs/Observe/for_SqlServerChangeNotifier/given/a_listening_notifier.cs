// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Data.SqlClient;

namespace Cratis.Arc.EntityFrameworkCore.Observe.for_SqlServerChangeNotifier.given;

public class a_listening_notifier : a_notifier
{
    protected CancellationToken _listeningToken;
    protected Func<CancellationToken, Task> _rearm = _ => Task.CompletedTask;
    protected Action _onChanged = () => { };
    Action<SqlNotificationEventArgs>? _notify;

    async Task Establish()
    {
        _notifier.DependencySetup = (notify, token) =>
        {
            if (_notify is not null)
            {
                return _rearm(token);
            }

            _notify = notify;
            _listeningToken = token;
            return Task.CompletedTask;
        };

        await _notifier.StartListening("TestEntities", "dbo", ["Id"], () => _onChanged());
    }

    protected void NotifyChange(SqlNotificationInfo info = SqlNotificationInfo.Update) => _notify?.Invoke(new(SqlNotificationType.Change, info, SqlNotificationSource.Data));
}
