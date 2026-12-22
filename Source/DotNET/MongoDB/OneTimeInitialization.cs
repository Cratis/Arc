// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.MongoDB;

/// <summary>
/// Runs an initialization at most once and remembers whether it failed.
/// </summary>
/// <remarks>
/// The first failure is thrown unchanged. Every later call throws <see cref="MongoDBDefaultsInitializationFailed"/>
/// with the first failure as its inner exception, so a partly applied initialization is never reported as done.
/// </remarks>
sealed class OneTimeInitialization
{
    readonly Lock _lock = new();
    bool _inProgress;
    bool _completed;
    Exception? _failure;

    /// <summary>
    /// Runs the initialization or, if already completed, the supplied follow-up under the same lock.
    /// </summary>
    /// <param name="initialize">The initialization to run.</param>
    /// <param name="afterInitialization">An optional follow-up for later calls. Its failures are not remembered.</param>
    /// <exception cref="MongoDBDefaultsInitializationFailed">An earlier initialization failed.</exception>
    /// <exception cref="MongoDBDefaultsInitializationReentered">The same thread re-entered this method.</exception>
    public void Run(Action initialize, Action? afterInitialization = null)
    {
        lock (_lock)
        {
            if (_inProgress)
            {
                throw new MongoDBDefaultsInitializationReentered();
            }
            if (_failure is not null)
            {
                throw new MongoDBDefaultsInitializationFailed(_failure);
            }

            _inProgress = true;
            try
            {
                if (_completed)
                {
                    afterInitialization?.Invoke();
                    return;
                }

                initialize();
                _completed = true;
            }
            catch (Exception ex) when (!_completed)
            {
                _failure = ex;
                throw;
            }
            finally
            {
                _inProgress = false;
            }
        }
    }
}
