// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { expect, it, vi } from 'vitest';
import { playwrightLocaleFixture } from '../playwright.js';

it('leaves request headers to Playwright when only the browser locale is set', () => {
    const fixtures = playwrightLocaleFixture('nb-NO');

    expect(fixtures.locale).toBe('nb-NO');
    expect(fixtures.extraHTTPHeaders).toBeUndefined();
});

it.each([undefined, { 'accept-language': 'en-GB', 'X-Test': '1' }])('overrides only Accept-Language when given %j', async inherited => {
    const fixtures = playwrightLocaleFixture('nb-NO', 'nb, en;q=0.8');
    const use = vi.fn(async () => undefined);

    await fixtures.extraHTTPHeaders!({ extraHTTPHeaders: inherited }, use);

    expect(fixtures.locale).toBe('nb-NO');
    expect(use).toHaveBeenCalledExactlyOnceWith({
        ...(inherited && { 'X-Test': '1' }),
        'Accept-Language': 'nb, en;q=0.8',
    });
});
