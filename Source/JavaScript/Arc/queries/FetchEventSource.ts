// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

/** What a stream opened by {@link FetchEventSource} sends. */
export interface FetchEventSourceRequest {
    /** The HTTP method. */
    readonly method: 'POST';
    /** The headers. */
    readonly headers: HeadersInit;
    /** The body. */
    readonly body: string;
}

/**
 * The subset of the EventSource interface the SSE hub uses, read from a fetch response so the request can carry a method,
 * headers and a body. The browser's EventSource can only send a GET with its own headers.
 */
export class FetchEventSource {
    static readonly CONNECTING = 0;
    static readonly OPEN = 1;
    static readonly CLOSED = 2;

    readyState: number = FetchEventSource.CONNECTING;
    onopen: ((event: Event) => void) | null = null;
    onmessage: ((event: MessageEvent) => void) | null = null;
    onerror: ((event: Event) => void) | null = null;

    /** The status of the response, or undefined when none arrived. */
    status?: number;

    private readonly _abort = new AbortController();

    /**
     * Opens the stream.
     * @param {string} url The URL.
     * @param {FetchEventSourceRequest} request What the request sends.
     */
    constructor(readonly url: string, request: FetchEventSourceRequest) {
        void this.read(request);
    }

    /** Closes the stream; nothing is raised afterwards. */
    close(): void {
        if (this.readyState === FetchEventSource.CLOSED) return;
        this.readyState = FetchEventSource.CLOSED;
        this._abort.abort();
    }

    private async read(request: FetchEventSourceRequest): Promise<void> {
        try {
            const headers = new Headers(request.headers);
            headers.set('Accept', 'text/event-stream');
            headers.set('Content-Type', 'application/json');
            const response = await fetch(this.url, {
                method: request.method,
                headers,
                body: request.body,
                cache: 'no-store',
                credentials: 'same-origin',
                signal: this._abort.signal,
            });
            this.status = response.status;
            if (!response.ok || !response.body) {
                this.fail();
                return;
            }

            if (this.readyState === FetchEventSource.CLOSED) return;
            this.readyState = FetchEventSource.OPEN;
            this.onopen?.(new Event('open'));
            await this.dispatch(response.body);
        } catch {
            // A network error or an abort. An abort is a close, which raises nothing.
        }
        this.fail();
    }

    private async dispatch(body: ReadableStream<Uint8Array>): Promise<void> {
        const reader = body.getReader();
        const decoder = new TextDecoder();
        let buffered = '';
        let data: string[] = [];
        for (;;) {
            const { value, done } = await reader.read();
            if (done || this.readyState === FetchEventSource.CLOSED) return;
            buffered += decoder.decode(value, { stream: true });
            const lines = buffered.split(/\r\n|\r|\n/);
            buffered = lines.pop() ?? '';
            for (const line of lines) {
                if (line.length === 0) {
                    if (data.length > 0) this.onmessage?.(new MessageEvent('message', { data: data.join('\n') }));
                    data = [];
                    if (this.readyState === FetchEventSource.CLOSED) return;
                } else if (line.startsWith('data:')) {
                    data.push(line.slice(line.startsWith('data: ') ? 6 : 5));
                }
            }
        }
    }

    private fail(): void {
        if (this.readyState === FetchEventSource.CLOSED) return;
        this.readyState = FetchEventSource.CLOSED;
        this.onerror?.(new Event('error'));
    }
}
