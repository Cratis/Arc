// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

/**
 * A server-sent event stream read from a POST, so the request can carry headers and a body. The browser's EventSource can only send a
 * GET with its own headers.
 */
export class FetchEventSource {
    static readonly CONNECTING = 0;
    static readonly OPEN = 1;
    static readonly CLOSED = 2;

    readyState: number = FetchEventSource.CONNECTING;

    /** Raised once the server answered with a stream. */
    onopen: (() => void) | null = null;

    /** Raised for each event, with its data. */
    onmessage: ((data: string) => void) | null = null;

    /** Raised once when the stream could not be opened or ended, with the status of a refusal; none when the request failed or the stream ended. */
    onerror: ((status: number | undefined) => void) | null = null;

    private readonly _abort = new AbortController();

    /**
     * Opens the stream.
     * @param {string} url The URL.
     * @param {Record<string, string>} headers The headers of the request.
     * @param {string} body The JSON body of the request.
     */
    constructor(readonly url: string, headers: Record<string, string>, body: string) {
        void this.read(headers, body);
    }

    /** Closes the stream; nothing is raised afterwards. */
    close(): void {
        if (this.readyState === FetchEventSource.CLOSED) return;
        this.readyState = FetchEventSource.CLOSED;
        this._abort.abort();
    }

    private async read(headers: Record<string, string>, body: string): Promise<void> {
        try {
            // Header names are case-insensitive: set them on Headers, so a caller's `content-type` is replaced rather than sent twice,
            // which a server reads as `application/json, application/json` and refuses.
            const requestHeaders = new Headers(headers);
            requestHeaders.set('Accept', 'text/event-stream');
            requestHeaders.set('Content-Type', 'application/json');
            const response = await fetch(this.url, {
                method: 'POST',
                headers: requestHeaders,
                body,
                cache: 'no-store',
                credentials: 'same-origin',
                signal: this._abort.signal,
            });
            if (!response.ok || !response.body) {
                this.fail(response.status);
                return;
            }

            if (this.readyState === FetchEventSource.CLOSED) return;
            this.readyState = FetchEventSource.OPEN;
            this.onopen?.();
            await this.dispatch(response.body);
        } catch {
            // A network error or an abort. An abort is a close, which raises nothing.
        }
        this.fail(undefined);
    }

    private async dispatch(body: ReadableStream<Uint8Array>): Promise<void> {
        const reader = body.getReader();
        const decoder = new TextDecoder();
        let buffered = '';
        let data: string[] = [];
        try {
            for (;;) {
                const { value, done } = await reader.read();
                if (done || this.readyState === FetchEventSource.CLOSED) return;
                buffered += decoder.decode(value, { stream: true });

                // A line ends at a line feed; a carriage return before it is dropped. A lone carriage return at the end of a chunk
                // waits for the next one, so a line break split across chunks is not read as two.
                let end = buffered.indexOf('\n');
                while (end >= 0) {
                    const line = buffered.slice(0, end > 0 && buffered[end - 1] === '\r' ? end - 1 : end);
                    buffered = buffered.slice(end + 1);
                    if (line.length === 0) {
                        if (data.length > 0) this.onmessage?.(data.join('\n'));
                        data = [];
                        if (this.readyState === FetchEventSource.CLOSED) return;
                    } else if (line.startsWith('data:')) {
                        data.push(line.slice(line.startsWith('data: ') ? 6 : 5));
                    }
                    end = buffered.indexOf('\n');
                }
            }
        } finally {
            reader.releaseLock();
        }
    }

    private fail(status: number | undefined): void {
        if (this.readyState === FetchEventSource.CLOSED) return;
        this.readyState = FetchEventSource.CLOSED;
        this.onerror?.(status);
    }
}
