// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { cleanup } from '@testing-library/react';
import { afterEach, beforeEach, expect, it, vi } from 'vitest';
import { useLocale } from '../../localization/useLocale.js';
import { renderWithLocale } from '../index.js';

function CheckoutTotal() {
    const preferences = useLocale();
    const amount = new Intl.NumberFormat(preferences?.formatLocale).format(1.5);
    return <p>{preferences?.t?.('checkout.total')}: {amount}</p>;
}

beforeEach(() => {
    vi.stubGlobal('fetch', vi.fn(async () => Response.json({})));
});

afterEach(() => {
    cleanup();
    vi.unstubAllGlobals();
});

it.each([
    { locale: 'nb', formatLocale: 'en-US', label: 'Totalt', expected: 'Totalt: 1.5' },
    { locale: 'en', formatLocale: 'nb-NO', label: 'Total', expected: 'Total: 1,5' },
    { locale: 'nb', formatLocale: undefined, label: 'Totalt', expected: 'Totalt: 1,5' },
])('renders $locale text with $formatLocale formatting', async ({ locale, formatLocale, label, expected }) => {
    const { container } = await renderWithLocale(<CheckoutTotal />, {
        locale,
        formatLocale,
        catalog: { 'checkout.total': label },
    });

    expect(container.textContent).toBe(expected);
});

it('keeps the first render localized when another render chooses different preferences', async () => {
    const first = await renderWithLocale(<CheckoutTotal />, {
        locale: 'nb', formatLocale: 'en-US', catalog: { 'checkout.total': 'Totalt' },
    });
    const second = await renderWithLocale(<CheckoutTotal />, {
        locale: 'en', formatLocale: 'nb-NO', catalog: { 'checkout.total': 'Total' },
    });

    try {
        expect(first.container.textContent).toBe('Totalt: 1.5');
        expect(second.container.textContent).toBe('Total: 1,5');
    } finally {
        second.unmount();
        first.unmount();
    }
});

it('rejects an invalid regional format before rendering', async () => {
    const Checkout = vi.fn(() => <CheckoutTotal />);

    const result = await renderWithLocale(<Checkout />, { locale: 'nb', formatLocale: 'invalid_tag' })
        .catch((reason: unknown) => reason);

    expect(result).toBeInstanceOf(RangeError);
    expect(Checkout).not.toHaveBeenCalled();
});
