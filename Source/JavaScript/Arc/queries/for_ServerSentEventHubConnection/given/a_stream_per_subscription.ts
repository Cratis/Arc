// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import sinon from 'sinon';
import type { ObservableQueryRequestOptions } from '../../../RequestDefaults.js';
import { ServerSentEventHubConnection } from '../../ServerSentEventHubConnection.js';
import { a_server_sent_event_hub_connection } from './a_server_sent_event_hub_connection.js';

/** One response to a POST that opens a stream: the stream the test writes frames into. */
export class a_posted_stream {
    readonly response: Response;
    private _controller!: ReadableStreamDefaultController<Uint8Array>;
    private readonly _encoder = new TextEncoder();

    constructor(status: number = 200) {
        const body = new ReadableStream<Uint8Array>({ start: controller => { this._controller = controller; } });
        this.response = new Response(status === 200 ? body : null, { status });
    }

    /**
     * Writes a frame, split in two chunks as a network might deliver it.
     * @param {Record<string, unknown>} message The message.
     */
    send(message: Record<string, unknown>): void {
        const frame = this._encoder.encode(`data: ${JSON.stringify(message)}\n\n`);
        const middle = Math.floor(frame.length / 2);
        this._controller.enqueue(frame.slice(0, middle));
        this._controller.enqueue(frame.slice(middle));
    }

    /** Ends the stream, as when the server instance goes away. */
    end(): void {
        this._controller.close();
    }
}

/** A hub connection that opens a stream per subscription with a POST, and the streams it opened. */
export class a_stream_per_subscription extends a_server_sent_event_hub_connection {
    streams!: a_posted_stream[];
    callback!: sinon.SinonStub;

    /**
     * Creates the connection. Every POST to the hub is answered with the next status, then 200.
     * @param {number[]} statuses The statuses of the first POSTs.
     */
    open(...statuses: number[]): void {
        this.setup();
        this.streams = [];
        this.callback = sinon.stub();
        this.fetchStub.callsFake(async (url: string) => {
            if (!String(url).split('?')[0].endsWith('/.cratis/queries/sse')) return { ok: true };
            const stream = new a_posted_stream(statuses.shift() ?? 200);
            this.streams.push(stream);
            return stream.response;
        });
        const options = { querySingleRequestSubscribe: true } as ObservableQueryRequestOptions;
        this.connection = new ServerSentEventHubConnection(
            'http://localhost/.cratis/queries/sse',
            'http://localhost/.cratis/queries/sse/subscribe',
            'http://localhost/.cratis/queries/sse/unsubscribe',
            '',
            undefined,
            undefined,
            this.policy,
            () => ({ 'Content-Type': 'application/json', 'x-tenant': 'acme' }),
            options,
        );
    }

    /** Lets the fetch and the stream reads run. */
    async settle(): Promise<void> {
        for (let i = 0; i < 10; i++) await new Promise(resolve => setTimeout(resolve, 0));
    }

    /**
     * The calls of the stub that went to the given URL suffix.
     * @param {string} suffix The end of the URL.
     * @returns {sinon.SinonSpyCall[]} The calls.
     */
    callsTo(suffix: string): sinon.SinonSpyCall[] {
        return this.fetchStub.getCalls().filter(call => String(call.args[0]).split('?')[0].endsWith(suffix));
    }
}
