// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import sinon from 'sinon';
import type { ObservableQueryRequestOptions } from '../../../RequestDefaults.js';
import type { IObservableQueryConnection } from '../../IObservableQueryConnection.js';
import { ObservableQueryConnection } from '../../ObservableQueryConnection.js';
import type { QueryResult } from '../../QueryResult.js';
import { ServerSentEventQueryConnection } from '../../ServerSentEventQueryConnection.js';

type Transport = {
    onopen?: () => void;
    onclose?: () => void;
    onerror?: (error?: unknown) => void;
    onmessage?: (event: { data: string }) => void;
    close: () => void;
    readyState: number;
};

type DirectConnection = {
    create: (policy: Policy, options: ObservableQueryRequestOptions) => IObservableQueryConnection<unknown>;
    lose: (transport: Transport) => void;
};

type Policy = { attempt: number; schedule: sinon.SinonStub; reset: sinon.SinonStub; cancel: sinon.SinonStub };

const url = new URL('https://example.com/api/test');

export const transports: [string, DirectConnection][] = [
    ['WebSocket', {
        create: (policy) => new ObservableQueryConnection<unknown>(url, '', 10000, policy),
        // A browser raises both events for a socket that fails to connect.
        lose: (transport) => {
            transport.onerror?.();
            transport.onclose?.();
        },
    }],
    ['SSE', {
        create: (policy, options) => new ServerSentEventQueryConnection<unknown>(url, options, policy),
        lose: (transport) => {
            transport.readyState = 2;
            transport.onerror?.();
        },
    }],
];

/** A direct connection for one query, in a page whose browser events the spec controls. */
export class a_direct_connection {
    readonly window = new EventTarget();
    readonly document = Object.assign(new EventTarget(), { visibilityState: 'visible' });
    readonly results: QueryResult<unknown>[] = [];
    readonly opened: Transport[] = [];
    readonly policy: Policy = { attempt: 0, schedule: sinon.stub().returns(true), reset: sinon.stub(), cancel: sinon.stub() };
    readonly connection: IObservableQueryConnection<unknown>;
    onResult: () => void = () => undefined;
    private readonly _globals: Record<string, PropertyDescriptor | undefined> = {};

    constructor(private readonly _direct: DirectConnection) {
        sinon.stub(console, 'log');
        sinon.stub(console, 'warn');
        this.replaceGlobal('window', this.window);
        this.replaceGlobal('document', this.document);
        const open = () => {
            const transport: Transport = { close: sinon.stub(), readyState: 1 };
            this.opened.push(transport);
            return transport;
        };
        this.replaceGlobal('WebSocket', function () { return open(); });
        this.connection = _direct.create(this.policy, { eventSourceFactory: () => open() as unknown as EventSource } as unknown as ObservableQueryRequestOptions);
        this.connection.connect((result) => {
            this.results.push(result);
            this.onResult();
        });
    }

    lose(): void {
        this._direct.lose(this.opened.at(-1)!);
    }

    abandon(): void {
        this.policy.schedule.returns(false);
        this.lose();
    }

    dispose(): void {
        this.connection.disconnect();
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
