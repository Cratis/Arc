// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import type { DataReceived } from './ObservableQueryConnection.js';
import { QueryResult } from './QueryResult.js';
import type { UnavailableRetry } from './UnavailableRetry.js';
import { observableQueryConnectionAbandoned } from './observableQueryConnectionAbandoned.js';

/* eslint-disable @typescript-eslint/no-explicit-any */

interface AffectedSubscription {
    readonly callback: DataReceived<any>;
    readonly unavailableRetry: UnavailableRetry;
}

/**
 * Tracks that a hub connection has given up reconnecting, and waits for a sign that trying again is worthwhile.
 *
 * The signs are the browser reporting that it is online and the page becoming visible. Outside a browser there are
 * none, and only a new subscription starts the connection again.
 */
export class AbandonedConnection {
    private _isAbandoned = false;
    private _stopListening: (() => void)[] = [];

    /**
     * Initializes a new instance of {@link AbandonedConnection}.
     * @param _tryAgain Callback that starts the connection again.
     */
    constructor(private readonly _tryAgain: () => void) {}

    /**
     * Gives every subscription a failed result, and starts waiting for a sign to try again.
     *
     * A retry a subscription was waiting for belongs to the lost connection. It is cancelled, since it could
     * otherwise tear down the connection that replaces it.
     * @param subscriptions The active subscriptions of the connection, by query id.
     */
    abandon(subscriptions: ReadonlyMap<string, AffectedSubscription>): void {
        this.clear();
        this._isAbandoned = true;
        if (typeof window !== 'undefined') this.listen(window, 'online', () => true);
        if (typeof document !== 'undefined') {
            const page = document;
            this.listen(page, 'visibilitychange', () => page.visibilityState === 'visible');
        }
        for (const subscription of subscriptions.values()) subscription.unavailableRetry.cancel();

        // A callback can subscribe or unsubscribe, so go through a copy and skip what is no longer active.
        for (const [queryId, subscription] of [...subscriptions]) {
            if (subscriptions.get(queryId) !== subscription) continue;
            try {
                subscription.callback(createResult());
            } catch (error) {
                console.error('Hub: error notifying query of an abandoned connection', queryId, error);
            }
        }
    }

    /**
     * Stops waiting.
     * @returns True if the connection was abandoned.
     */
    clear(): boolean {
        const wasAbandoned = this._isAbandoned;
        this._isAbandoned = false;
        for (const stopListening of this._stopListening) stopListening();
        this._stopListening = [];
        return wasAbandoned;
    }

    /** Some environments define a partial window or document, so listen only where listening can also be stopped. */
    private listen(target: Partial<EventTarget> | null, type: string, isReasonToTryAgain: () => boolean): void {
        if (!target?.addEventListener || !target.removeEventListener) return;
        const listener = () => {
            if (this._isAbandoned && isReasonToTryAgain()) this._tryAgain();
        };
        target.addEventListener(type, listener);
        this._stopListening.push(() => target.removeEventListener!(type, listener));
    }
}

function createResult(): QueryResult<any> {
    return new QueryResult(
        {
            data: undefined,
            isSuccess: false,
            isReady: true,
            isAuthorized: true,
            isValid: true,
            hasExceptions: true,
            validationResults: [],
            exceptionMessages: ['The connection to the server was lost and could not be established again.'],
            exceptionStackTrace: '',
            isRetryable: true,
            errorCode: observableQueryConnectionAbandoned,
            paging: { totalItems: 0, totalPages: 0, page: 0, size: 0 },
        },
        Object,
        false,
    );
}
