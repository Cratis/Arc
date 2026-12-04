// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import React from 'react';
import { act, cleanup, render } from '@testing-library/react';
import { afterEach, expect, it, vi } from 'vitest';
import { createLocale } from '@cratis/arc/localization';
import { Arc } from '../Arc.js';
import type { ArcLocale } from '../index.js';
import { useLocale } from '../localization/useLocale.js';

afterEach(() => {
    cleanup();
    vi.unstubAllGlobals();
});

it('re-renders with the new regional format and the same language', () => {
    vi.stubGlobal('fetch', vi.fn(async () => Response.json({})));
    let current: ArcLocale | undefined;
    const Probe = () => {
        current = useLocale();
        return null;
    };
    render(<Arc locale={createLocale({ supported: ['en', 'nb'] })}><Probe /></Arc>);
    expect(current?.formatLocale).toBe('en');

    act(() => current?.setFormatLocale?.('nb-NO'));

    expect(current).toMatchObject({ locale: 'en', formatLocale: 'nb-NO' });
});
