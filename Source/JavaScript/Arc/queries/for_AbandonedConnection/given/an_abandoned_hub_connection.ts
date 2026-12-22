// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import sinon from 'sinon';
import { a_server_sent_event_hub_connection } from '../../for_ServerSentEventHubConnection/given/a_server_sent_event_hub_connection.js';
import { a_web_socket_hub_connection } from '../../for_WebSocketHubConnection/given/a_web_socket_hub_connection.js';
import type { IObservableQueryHubConnection } from '../../IObservableQueryHubConnection.js';
import type { QueryResult } from '../../QueryResult.js';

type Hub = {
    connection: IObservableQueryHubConnection;
    policy: { schedule: sinon.SinonStub; reset: sinon.SinonStub };
    announce: () => void;
    push: (payload: object) => void;
    lose: () => void;
    openedConnections: () => number;
};

function webSocketHub(): Hub {
    const context = new a_web_socket_hub_connection();
    return {
        connection: context.connection,
        policy: context.policy,
        announce: () => context.simulateOpen(),
        push: (payload) => context.simulateMessage({ type: 'QueryResult', queryId: 'q1', payload }),
        lose: () => context.simulateClose(),
        openedConnections: () => context.WebSocketStub.callCount,
    };
}

function serverSentEventHub(): Hub {
    const context = new a_server_sent_event_hub_connection();
    return {
        connection: context.connection,
        policy: context.policy,
        announce: () => {
            context.simulateOpen();
            context.simulateMessage({ type: 'Connected', payload: 'connection' });
        },
        push: (payload) => context.simulateMessage({ type: 'QueryResult', queryId: 'q1', payload }),
        lose: () => context.simulateError(),
        openedConnections: () => context.eventSources.length,
    };
}

export const transports = [
    ['WebSocket', webSocketHub],
    ['SSE', serverSentEventHub],
] as const;

/** A hub connection with one subscription, in a page whose browser events the spec controls. */
export class an_abandoned_hub_connection {
    readonly hub: Hub;
    readonly window = new EventTarget();
    readonly document = Object.assign(new EventTarget(), { visibilityState: 'visible' });
    readonly results: QueryResult<unknown>[] = [];
    private readonly _globals: Record<string, PropertyDescriptor | undefined> = {};

    constructor(createHub: () => Hub) {
        sinon.stub(console, 'log');
        sinon.stub(console, 'warn');
        this.replaceGlobal('window', this.window);
        this.replaceGlobal('document', this.document);
        this.hub = createHub();
        this.hub.connection.subscribe('q1', { queryName: 'MyQuery' }, (result) => this.results.push(result));
    }

    abandon(): void {
        this.hub.policy.schedule.returns(false);
        this.hub.lose();
    }

    dispose(): void {
        this.hub.connection.dispose();
        for (const [name, descriptor] of Object.entries(this._globals)) {
            if (descriptor) Object.defineProperty(globalThis, name, descriptor);
            else Reflect.deleteProperty(globalThis, name);
        }
        sinon.restore();
    }

    private replaceGlobal(name: string, value: unknown): void {
        this._globals[name] = Object.getOwnPropertyDescriptor(globalThis, name);
        Object.defineProperty(globalThis, name, { value, configurable: true, writable: true });
    }
}
