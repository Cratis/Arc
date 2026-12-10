// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { createLocale } from '@cratis/arc/localization';
import { createCatalogRegistry, type MessageCatalog } from '@cratis/arc/localization/catalog';
import { render, type RenderOptions, type RenderResult } from '@testing-library/react';
import type { ReactNode } from 'react';
import { Arc } from '../Arc.js';

/** Locale preferences for a single render. */
export interface RenderWithLocaleOptions {
    readonly locale: string;
    /** Defaults to the UI locale. */
    readonly formatLocale?: string;
    /** Inline ICU messages for the specified UI locale. */
    readonly catalog?: MessageCatalog;
}

/** Renders under an independent Arc locale store after its initial catalog is ready. */
export async function renderWithLocale(
    ui: ReactNode,
    { locale, formatLocale, catalog }: RenderWithLocaleOptions
): Promise<RenderResult> {
    const catalogRegistry = catalog && createCatalogRegistry({ default: locale, catalog: [{ [locale]: () => catalog }] });
    const store = createLocale({ defaultLocale: locale, formatLocale, catalogRegistry });
    if (!await store.ready) throw new Error(`Could not load the test catalog for ${locale}.`);
    const options: RenderOptions = { wrapper: ({ children }) => <Arc locale={store}>{children}</Arc> };
    return render(ui, options);
}
