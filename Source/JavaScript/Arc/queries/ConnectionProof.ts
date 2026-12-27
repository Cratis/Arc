// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import type { IReconnectPolicy } from './IReconnectPolicy.js';
import type { QueryResult } from './QueryResult.js';

/**
 * Decides when a connection has proved useful, and starts the reconnect policy over when it has.
 *
 * Opening proves nothing: a server can accept a connection, fail the query and close again. Starting over at that
 * point would repeat the shortest delay without end. A successful result is proof, and so is staying connected for
 * a while, since a query can be quiet.
 */
export class ConnectionProof {
    /** How long a connection has to last to count as useful without a successful result. */
    static readonly QuietPeriodMs = 30000;

    private _isAwaited = false;
    private _timer?: ReturnType<typeof setTimeout>;

    /**
     * Initializes a new instance of {@link ConnectionProof}.
     * @param _policy The reconnect policy to start over.
     */
    constructor(private readonly _policy: IReconnectPolicy) {}

    /** Starts waiting for proof from a connection that has just opened. */
    begin(): void {
        this.end();
        this._isAwaited = true;
        this._timer = setTimeout(() => this.accept(), ConnectionProof.QuietPeriodMs);
    }

    /**
     * Considers a result received on the connection.
     * @param result The result.
     */
    consider(result: Pick<QueryResult<unknown>, 'isSuccess' | 'hasExceptions'> | undefined): void {
        if (this._isAwaited && result && result.isSuccess !== false && result.hasExceptions !== true) this.accept();
    }

    /**
     * Stops waiting, because the connection is gone.
     * @returns True if the connection had opened without ever proving useful.
     */
    end(): boolean {
        const wasAwaited = this._isAwaited;
        this._isAwaited = false;
        clearTimeout(this._timer);
        this._timer = undefined;
        return wasAwaited;
    }

    private accept(): void {
        this.end();
        this._policy.reset();
    }
}
