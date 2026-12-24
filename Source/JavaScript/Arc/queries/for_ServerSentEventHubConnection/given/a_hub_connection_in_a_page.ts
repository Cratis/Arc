// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import sinon from 'sinon';
import type { QueryResult } from '../../QueryResult.js';
import { a_server_sent_event_hub_connection } from './a_server_sent_event_hub_connection.js';

/** A connected hub connection with two subscriptions, in a page whose browser events the spec controls. */
export class a_hub_connection_in_a_page extends a_server_sent_event_hub_connection {
    readonly window = new EventTarget();
    readonly results: QueryResult<unknown>[] = [];
    private readonly _originalWindow = Object.getOwnPropertyDescriptor(globalThis, 'window');

    constructor() {
        super();
        sinon.stub(console, 'log');
        sinon.stub(console, 'warn');
        Object.defineProperty(globalThis, 'window', { value: this.window, configurable: true, writable: true });
        this.connection.subscribe('q1', { queryName: 'First' }, (result) => this.results.push(result));
        this.connection.subscribe('q2', { queryName: 'Second' }, () => undefined);
        this.connect('first');
        this.fetchStub.resetHistory();
    }

    connect(connectionId: string): void {
        this.simulateOpen();
        this.simulateMessage({ type: 'Connected', payload: connectionId });
    }

    leave(): void {
        this.window.dispatchEvent(new Event('pagehide'));
    }

    goBack(): void {
        this.window.dispatchEvent(new Event('pageshow'));
    }

    /** The queries subscribed to on a connection, in the order they were sent. */
    subscribedOn(connectionId: string): string[] {
        return this.fetchStub.getCalls()
            .filter((call) => String(call.args[0]).endsWith('/subscribe'))
            .map((call) => JSON.parse(call.args[1].body))
            .filter((body) => body.connectionId === connectionId)
            .map((body) => body.queryId);
    }

    dispose(): void {
        this.connection.dispose();
        if (this._originalWindow) Object.defineProperty(globalThis, 'window', this._originalWindow);
        else Reflect.deleteProperty(globalThis, 'window');
        sinon.restore();
    }
}
