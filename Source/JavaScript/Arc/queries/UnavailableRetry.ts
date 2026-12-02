// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import type { QueryResult } from './QueryResult.js';

/** Backoff for an explicitly retryable emission check. */
export class UnavailableRetry {
    private _attempt = 0;
    private _timer?: ReturnType<typeof setTimeout>;

    get pending(): boolean {
        return this._timer !== undefined;
    }

    nextDelay(minimumMs = 1000): number {
        // Reserve jitter even for a hint at or above the cap (an exact 30s floor would synchronize clients).
        const floor = Math.min(29000, Math.max(1000, minimumMs));
        const ceiling = Math.min(30000, Math.max(floor + 1000, 2000 * 2 ** this._attempt));
        this._attempt = Math.min(4, this._attempt + 1);
        return floor + Math.random() * (ceiling - floor);
    }

    schedule(retry: () => void): void {
        if (this.pending) return;
        this._timer = setTimeout(() => {
            this._timer = undefined;
            retry();
        }, this.nextDelay());
    }

    cancel(): void {
        clearTimeout(this._timer);
        this._timer = undefined;
    }

    accepts(result: Pick<QueryResult<unknown>, 'isValid' | 'data' | 'isSuccess'>): boolean {
        if (result?.isValid === false) {
            this.cancel();
            return true;
        }
        if (this.pending) return false;
        this.resetOnData(result);
        return true;
    }

    resetOnData(result: Pick<QueryResult<unknown>, 'data' | 'isSuccess'> | undefined): void {
        if (result?.data !== undefined && result.isSuccess !== false) this._attempt = 0;
    }
}
