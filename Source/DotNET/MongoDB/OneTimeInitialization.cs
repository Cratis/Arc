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
    bool _completed;
    bool _inProgress;
    Exception? _failure;

    /// <summary>
    /// Runs the initialization unless it has already completed.
    /// </summary>
    /// <param name="initialize">The initialization to run.</param>
    /// <exception cref="MongoDBDefaultsInitializationFailed">An earlier call failed.</exception>
    /// <exception cref="MongoDBDefaultsInitializationReentered">The initialization called back into itself.</exception>
    public void Run(Action initialize)
    {
        lock (_lock)
        {
            // The lock lets the thread that holds it in again, so it does not stop an initialization from calling itself.
            if (_inProgress)
            {
                throw new MongoDBDefaultsInitializationReentered();
            }
            if (_failure is not null)
            {
                throw new MongoDBDefaultsInitializationFailed(_failure);
            }
            if (_completed)
            {
                return;
            }

            _inProgress = true;
            try
            {
                initialize();
            }
            catch (Exception ex)
            {
                _failure = ex;
                throw;
            }
            finally
            {
                _inProgress = false;
            }
            _completed = true;
        }
    }
}
