// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { expect, it, vi } from 'vitest';
import { given } from '../../given.js';
import { a_command } from './given/a_command.js';
import { setLocalizationDiagnosticsForTesting } from '../../localization/localizationDiagnostics.js';

describe('when the server replies in another language', given(a_command, context => {
    let warn: ReturnType<typeof vi.spyOn>;

    beforeEach(() => {
        context.fetchStub = context.fetchHelper.stubFetch();
        setLocalizationDiagnosticsForTesting(true);
        warn = vi.spyOn(console, 'warn').mockImplementation(() => undefined);
    });
    afterEach(() => {
        warn.mockRestore();
        setLocalizationDiagnosticsForTesting(undefined);
        context.fetchStub.restore();
    });

    it('warns once in development', async () => {
        context.command.setHttpHeadersCallback(() => ({ 'accept-language': 'fr' }));
        context.fetchStub.callsFake(async () => Response.json({
            correlationId: '12345678-1234-1234-1234-123456789012',
            isSuccess: true, isAuthorized: true, isValid: true, hasExceptions: false,
            validationResults: [], exceptionMessages: [], exceptionStackTrace: '', authorizationFailureReason: '', response: null,
        }, { headers: { 'Content-Language': 'en' } }));

        await context.command.execute();
        await context.command.execute();

        expect(warn).toHaveBeenCalledTimes(1);
    });
}));
