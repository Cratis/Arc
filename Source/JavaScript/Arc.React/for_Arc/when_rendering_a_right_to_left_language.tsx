// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import React from 'react';
import { act, cleanup, render } from '@testing-library/react';
import { afterEach, beforeEach, expect, it, vi } from 'vitest';
import { createLocale } from '@cratis/arc/localization';
import { Arc } from '../Arc.js';

const root = document.documentElement;

beforeEach(() => {
    root.removeAttribute('dir');
    vi.stubGlobal('fetch', vi.fn(async () => Response.json({})));
});

afterEach(() => {
    cleanup();
    root.removeAttribute('dir');
    root.removeAttribute('lang');
    vi.unstubAllGlobals();
});

const arabic = () => createLocale({ supported: ['en', 'ar'], defaultLocale: 'ar' });

it('sets the direction from the language and follows a switch', () => {
    const store = arabic();
    render(<Arc locale={store} />);
    expect(root.dir).toBe('rtl');

    act(() => store.setLocale('en'));

    expect(root.dir).toBe('ltr');
});

it('removes the direction on unmount when there was none', () => {
    const view = render(<Arc locale={arabic()} />);

    view.unmount();

    expect(root.hasAttribute('dir')).toBe(false);
});

it('restores the previous direction on unmount', () => {
    root.dir = 'rtl';
    const view = render(<Arc locale={createLocale({ supported: ['en'] })} />);
    expect(root.dir).toBe('ltr');

    view.unmount();

    expect(root.dir).toBe('rtl');
});
