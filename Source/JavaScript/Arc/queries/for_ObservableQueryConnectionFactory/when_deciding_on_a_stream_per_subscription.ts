// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { it } from 'vitest';
import { servedOverMultiplexedHttp } from '../ObservableQueryConnectionFactory.js';

describe('when deciding on a stream per subscription by how the page was served', () => {
    const servedOver = (protocol: string) =>
        vi.spyOn(performance, 'getEntriesByType').mockReturnValue([{ nextHopProtocol: protocol } as PerformanceNavigationTiming]);

    beforeEach(() => vi.stubGlobal('location', new URL('https://app.example.com/page')));
    afterEach(() => {
        vi.restoreAllMocks();
        vi.unstubAllGlobals();
    });

    it.each(['h2', 'h3'])('should open one for a page served over %s', protocol => {
        servedOver(protocol);
        expect(servedOverMultiplexedHttp('')).toBe(true);
    });

    it('should open one for queries sent to the page\'s own origin', () => {
        servedOver('h2');
        expect(servedOverMultiplexedHttp('https://app.example.com')).toBe(true);
    });

    it('should share the pooled stream for a page served over HTTP/1.1', () => {
        servedOver('http/1.1');
        expect(servedOverMultiplexedHttp('')).toBe(false);
    });

    it('should open one for a page served over HTTPS by a browser that does not report the protocol', () => {
        servedOver('');
        expect(servedOverMultiplexedHttp('')).toBe(true);
    });

    it('should share the pooled stream for a page served over plain HTTP by a browser that does not report the protocol', () => {
        vi.stubGlobal('location', new URL('http://localhost:9000/page'));
        servedOver('');
        expect(servedOverMultiplexedHttp('')).toBe(false);
    });

    it('should share the pooled stream for a page served over plain HTTP when it cannot tell', () => {
        vi.stubGlobal('location', new URL('http://localhost:9000/page'));
        vi.spyOn(performance, 'getEntriesByType').mockReturnValue([]);
        expect(servedOverMultiplexedHttp('')).toBe(false);
    });

    it('should share the pooled stream for queries sent to another origin, whose protocol the page does not know', () => {
        servedOver('h2');
        expect(servedOverMultiplexedHttp('https://api.example.com')).toBe(false);
    });
});
