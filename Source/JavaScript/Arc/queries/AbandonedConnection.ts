// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import type { DataReceived } from './ObservableQueryConnection.js';
import { QueryResult } from './QueryResult.js';
import { observableQueryConnectionAbandoned } from './observableQueryConnectionAbandoned.js';

/* eslint-disable @typescript-eslint/no-explicit-any */

/**
 * Tracks that a hub connection has given up reconnecting, and waits for a sign that trying again is worthwhile.
 *
 * The signs are the browser reporting that it is online and the page becoming visible. Outside a browser there are
 * none, and only a new subscription starts the connection again.
 */
export class AbandonedConnection {
    private _isAbandoned = false;

    /**
     * Initializes a new instance of {@link AbandonedConnection}.
     * @param _tryAgain Callback that starts the connection again.
     */
    constructor(private readonly _tryAgain: () => void) {}

    /**
     * Gives every subscription a failed result, and starts waiting for a sign to try again.
     * @param subscriptions The active subscriptions of the connection, by query id.
     */
    abandon(subscriptions: ReadonlyMap<string, { readonly callback: DataReceived<any> }>): void {
        this.clear();
        this._isAbandoned = true;
        if (typeof window !== 'undefined') window.addEventListener?.('online', this.handleOnline);
        if (typeof document !== 'undefined') document.addEventListener?.('visibilitychange', this.handleVisibilityChange);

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
        if (typeof window !== 'undefined') window.removeEventListener?.('online', this.handleOnline);
        if (typeof document !== 'undefined') document.removeEventListener?.('visibilitychange', this.handleVisibilityChange);
        return wasAbandoned;
    }

    private readonly handleOnline = () => this._tryAgain();

    private readonly handleVisibilityChange = () => {
        if (document.visibilityState === 'visible') this._tryAgain();
    };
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
