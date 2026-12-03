// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// @vitest-environment jsdom

import { createElement } from 'react';
import { act, cleanup, render, screen } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { container } from 'tsyringe';
import { Globals } from '@cratis/arc';
import { createLocale, LocaleService } from '@cratis/arc/localization';
import { createCatalogRegistry } from '@cratis/arc/localization/catalog';
import { Arc } from '@cratis/arc.react';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { withViewModel } from '../withViewModel.js';
import { PayInvoice } from './given/PayInvoice.js';

class ViewModel {
    constructor(readonly pay: PayInvoice, readonly language: LocaleService) {}
}

const View = withViewModel<ViewModel, { label: string }>(ViewModel, ({ viewModel, props }) =>
    createElement('button', { onClick: () => void viewModel.pay.execute() }, `${props.label}: ${viewModel.language.t('pay')}`));

afterEach(() => {
    cleanup();
    vi.unstubAllGlobals();
});

describe('when a view model uses a localized Arc root', () => {
    it('inherits application injection and keeps commands and ICU text in their own roots after a switch', async () => {
        container.register(ViewModel, { useFactory: dependencies => new ViewModel(
            dependencies.resolve(PayInvoice), dependencies.resolve(LocaleService),
        ) });
        const fetch = vi.fn<typeof globalThis.fetch>(async () => Response.json({ roles: [], details: {}, isSuccess: true, validationResults: [] }));
        vi.stubGlobal('fetch', fetch);
        const fallbackLocale = Globals.locale;
        const catalogRegistry = createCatalogRegistry({ default: 'en', catalog: [{
            en: () => ({ pay: 'Pay' }),
            fr: () => ({ pay: 'Payer' }),
            nb: () => ({ pay: 'Betal' }),
        }] });
        const store = (initialLocale: string) => createLocale({ supported: ['en', 'fr', 'nb'], initialLocale, catalogRegistry });
        const first = store('en');
        const second = store('nb');
        await Promise.all([first.ready, second.ready]);
        const root = (label: string, locale: typeof first) => createElement(Arc, {
            locale, origin: 'https://example.test', httpHeadersCallback: () => ({ 'X-Root': label }),
            children: createElement(View, { label }),
        });
        render(createElement(MemoryRouter, null, root('first', first), root('second', second)));
        await act(async () => { await first.setLanguage('fr'); });

        await act(async () => {
            screen.getByRole('button', { name: 'first: Payer' }).click();
            screen.getByRole('button', { name: 'second: Betal' }).click();
        });
        const requests = fetch.mock.calls.filter(([url]) => String(url).endsWith('/api/billing/invoices/pay'));
        expect(requests.map(([, init]) => {
            const headers = new Headers(init?.headers);
            return [headers.get('X-Root'), headers.get('Accept-Language')];
        })).toEqual([['first', 'fr'], ['second', 'nb']]);
        expect(Globals.locale).toBe(fallbackLocale);
    });
});
