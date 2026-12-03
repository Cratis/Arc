// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { expect, it, vi } from 'vitest';
import { createLocale } from '../../localization/index.js';
import { given } from '../../given.js';
import { a_command } from './given/a_command.js';

describe('when receiving localized feedback', given(a_command, context => {
    beforeEach(() => { context.fetchStub = context.fetchHelper.stubFetch(); });
    afterEach(() => context.fetchStub.restore());

    it('keeps an old server response when no language or text encoder is available', async () => {
        context.fetchStub.resolves({ status: 200, json: async () => ({
            correlationId: '12345678-1234-1234-1234-123456789012',
            isSuccess: true, isAuthorized: true, isValid: true, hasExceptions: false,
            validationResults: [], exceptionMessages: [], exceptionStackTrace: '', authorizationFailureReason: '', response: null,
        }) });
        vi.stubGlobal('TextEncoder', undefined);
        try {
            const result = await context.command.execute();

            expect(result.isSuccess).toBe(true);
            expect(result.replyLanguage).toBeUndefined();
        } finally {
            vi.unstubAllGlobals();
        }
    });

    it.each(['execute', 'validate'] as const)('does not tag client-generated 404 feedback for %s', async operation => {
        context.fetchStub.resolves(new Response(null, { status: 404, headers: { 'Content-Language': 'fr-CA' } }));

        const result = await context.command[operation]();

        expect(result.hasExceptions).toBe(true);
        expect(result.replyLanguage).toBeUndefined();
    });

    it.each([
        ['execute', 'fr-CA', 'fr-CA'],
        ['execute', undefined, undefined],
        ['validate', 'fr-CA', 'fr-CA'],
        ['validate', undefined, undefined],
    ] as const)('keeps the reply language for %s with Content-Language %s', async (operation, contentLanguage, language) => {
        const store = createLocale({ supported: ['en', 'nb'] });
        context.command.setRequestDefaults({ locale: store });
        context.command.setHttpHeadersCallback(() => ({ 'accept-language': 'nb, en;q=0.5' }));
        const failure = { severity: 1, message: 'Specific authored failure.', members: ['someProperty'], reason: 'rule', reasonDetail: 'App.Rule' };
        const body = {
            correlationId: '12345678-1234-1234-1234-123456789012',
            isSuccess: false, isAuthorized: true, isValid: false, hasExceptions: false,
            validationResults: [failure], exceptionMessages: [], exceptionStackTrace: '', authorizationFailureReason: '', response: {},
        };
        context.fetchStub.resolves(Response.json(body, { headers: contentLanguage ? { 'Content-Language': contentLanguage } : undefined }));

        const result = await context.command[operation]();

        expect(result.replyLanguage).toBe(language);
        expect(result.validationResults).toMatchObject([{ ...failure, replyLanguage: language }]);
    });
}));
