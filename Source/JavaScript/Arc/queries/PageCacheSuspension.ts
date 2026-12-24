// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { listenTo } from './listenTo.js';

/**
 * Suspends a connection while its page is in the browser's back/forward cache.
 *
 * A page in that cache is frozen, but its open streams still count against the connections the browser allows per
 * origin, which is about six over HTTP/1.1. A few page loads can then block every later request to the origin.
 * The browser raises `pagehide` when the page is left, and `pageshow` when it is shown again.
 */
export class PageCacheSuspension {
    private _isSuspended = false;
    private _stopListening: (() => void)[] = [];

    /**
     * Initializes a new instance of {@link PageCacheSuspension}.
     * @param _suspend Callback that closes the connection and keeps what is needed to open it again.
     * @param _resume Callback that opens the connection again.
     */
    constructor(
        private readonly _suspend: () => void,
        private readonly _resume: () => void,
    ) {}

    /** Gets whether the page has been left, so that nothing should be opened. */
    get isSuspended(): boolean {
        return this._isSuspended;
    }

    /** Starts following the page. Does nothing if it already does. */
    start(): void {
        if (this._stopListening.length > 0 || typeof window === 'undefined') return;
        this._stopListening = [
            listenTo(window, 'pagehide', () => this.suspend()),
            listenTo(window, 'pageshow', () => this.resume()),
        ];
    }

    /** Stops following the page. */
    stop(): void {
        this._isSuspended = false;
        for (const stopListening of this._stopListening) stopListening();
        this._stopListening = [];
    }

    private suspend(): void {
        if (this._isSuspended) return;
        this._isSuspended = true;
        this._suspend();
    }

    /** The first `pageshow` of a page has no `pagehide` before it, and there is nothing to resume. */
    private resume(): void {
        if (!this._isSuspended) return;
        this._isSuspended = false;
        this._resume();
    }
}
