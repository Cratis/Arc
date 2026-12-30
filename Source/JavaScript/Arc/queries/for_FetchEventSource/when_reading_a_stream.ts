// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import sinon from 'sinon';
import { FetchEventSource } from '../FetchEventSource.js';

/* eslint-disable @typescript-eslint/no-explicit-any */

describe('when reading a stream', () => {
    let fetchStub: sinon.SinonStub;
    let messages: string[];
    let errors: (number | undefined)[];
    let opened: boolean;
    let originalFetch: typeof fetch;

    function answer(status: number, chunks: string[]): void {
        const encoder = new TextEncoder();
        const body = new ReadableStream<Uint8Array>({
            start(controller) {
                for (const chunk of chunks) controller.enqueue(encoder.encode(chunk));
                controller.close();
            },
        });
        fetchStub.resolves({ ok: status >= 200 && status < 300, status, body });
    }

    async function open(): Promise<FetchEventSource> {
        // The hub hands over header names in lower case, as Headers gives them.
        const source = new FetchEventSource('http://localhost/.cratis/queries/sse', { 'tenant-id': 'ours', 'content-type': 'application/json', 'accept': 'application/json' }, '{"subscriptions":[]}');
        source.onopen = () => opened = true;
        source.onmessage = data => messages.push(data);
        source.onerror = status => errors.push(status);
        await new Promise(resolve => setTimeout(resolve, 10));
        return source;
    }

    beforeEach(() => {
        originalFetch = globalThis.fetch;
        fetchStub = sinon.stub();
        (globalThis as any).fetch = fetchStub;
        messages = [];
        errors = [];
        opened = false;
    });

    afterEach(() => {
        (globalThis as any).fetch = originalFetch;
        sinon.restore();
    });

    describe('that the server answers', () => {
        beforeEach(async () => {
            answer(200, ['data: {"type":0}\n\nda', 'ta: {"type":1}\r', '\n\r\n: comment\n\ndata: first\ndata: second\n\n']);
            await open();
        });

        it('should post the body', () => fetchStub.firstCall.args[1].body.should.equal('{"subscriptions":[]}'));
        it('should send its headers', () => fetchStub.firstCall.args[1].headers.get('Tenant-ID').should.equal('ours'));
        it('should ask for an event stream, once', () => fetchStub.firstCall.args[1].headers.get('Accept').should.equal('text/event-stream'));
        it('should send one JSON content type', () => fetchStub.firstCall.args[1].headers.get('Content-Type').should.equal('application/json'));
        it('should say it opened', () => opened.should.be.true);
        it('should raise each event once, even when it spans chunks', () => messages.should.deep.equal(['{"type":0}', '{"type":1}', 'first\nsecond']));
        it('should raise an error without a status when the stream ends', () => errors.should.deep.equal([undefined]));
    });

    describe('that the server refuses', () => {
        beforeEach(async () => {
            answer(405, []);
            await open();
        });

        it('should not say it opened', () => opened.should.be.false);
        it('should raise an error with the status', () => errors.should.deep.equal([405]));
    });

    describe('that is closed', () => {
        beforeEach(async () => {
            fetchStub.returns(new Promise(() => {}));
            const source = await open();
            source.close();
        });

        it('should raise nothing', () => errors.should.be.empty);
    });
});
