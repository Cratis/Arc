// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import React from 'react';
import { act, cleanup, render, screen } from '@testing-library/react';
import { afterEach, expect, it, vi } from 'vitest';
import { createLocale, defineTranslations } from '@cratis/arc/localization';
import { createCatalogRegistry } from '@cratis/arc/localization/catalog';
import { Arc } from '../../../../Arc.js';
import { CommandForm } from '../../CommandForm.js';
import type { CommandFormHandle } from '../../CommandFormContext.js';
import { TestCommand } from '../TestCommand.js';

const registry = createCatalogRegistry({ default: 'en', catalog: [{
    en: () => ({ 'storage.temporarilyUnavailable': 'Storage is busy (attempt {attempts, number}).' }),
    nb: () => ({ 'storage.temporarilyUnavailable': 'Lagringen er opptatt (forsøk {attempts, number}).' }),
}] });
const catalogue = defineTranslations('en', { name: 'Name' }, { nb: { name: 'Navn' } });
const privateDiagnostic = 'Private storage diagnostic';

afterEach(() => {
    cleanup();
    vi.unstubAllGlobals();
});

it.each([
    { messageId: 'storage.temporarilyUnavailable', override: undefined, english: 'Storage is busy (attempt 2).', norwegian: 'Lagringen er opptatt (forsøk 2).' },
    { messageId: 'storage.untranslated', override: undefined, english: undefined, norwegian: undefined },
    { messageId: 'storage.temporarilyUnavailable', override: 'Contact the help desk.', english: 'Contact the help desk.', norwegian: 'Contact the help desk.' },
])('renders $messageId with override $override without sending the command again', async ({ messageId, override, english, norwegian }) => {
    const requests = vi.fn(() => Response.json({
        correlationId: '00000000-0000-0000-0000-000000000000',
        isSuccess: false, isAuthorized: true, isValid: true, hasExceptions: true,
        validationResults: [], exceptionMessages: [privateDiagnostic], exceptionStackTrace: '', authorizationFailureReason: '',
        response: null, errorCode: 'namespace_closing', feedback: { messageId, messageArguments: { attempts: 2 } },
    }, { status: 503 }));
    vi.stubGlobal('fetch', vi.fn(async url => String(url).endsWith('/api/test-command')
        ? requests() : Response.json({ id: '', name: '', roles: [], details: {} })));
    const store = createLocale({ catalogue, catalogRegistry: registry });
    await store.ready;
    const formRef = React.createRef<CommandFormHandle>();
    render(<Arc locale={store}><CommandForm command={TestCommand} formRef={formRef} exceptionMessage={override} /></Arc>);

    await act(async () => { await formRef.current!.execute(); });
    expect(screen.getByRole('alert').textContent).toBe(english ?? store.getSnapshot().t?.('arc.commands.failed'));
    await act(async () => { await store.setLanguage!('nb'); });

    expect(screen.getByRole('alert').textContent).toBe(norwegian ?? store.getSnapshot().t?.('arc.commands.failed'));
    expect(screen.queryByText(privateDiagnostic)).toBeNull();
    expect(requests).toHaveBeenCalledTimes(1);
});
