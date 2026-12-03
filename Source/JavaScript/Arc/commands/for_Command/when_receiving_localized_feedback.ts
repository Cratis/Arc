// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { expect, it } from 'vitest';
import { createLocale } from '../../localization/index.js';
import { given } from '../../given.js';
import { a_command } from './given/a_command.js';

describe('when receiving localized feedback', given(a_command, context => {
    beforeEach(() => { context.fetchStub = context.fetchHelper.stubFetch(); });
    afterEach(() => context.fetchStub.restore());

    it.each([
        ['execute', 'fr-CA', 'fr-CA'],
        ['execute', undefined, 'nb'],
        ['validate', 'fr-CA', 'fr-CA'],
        ['validate', undefined, 'nb'],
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
