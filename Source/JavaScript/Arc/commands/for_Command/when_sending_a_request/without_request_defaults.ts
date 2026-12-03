// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { Globals } from '../../../Globals.js';
import { createLocale } from '../../../localization/index.js';
import { a_command } from '../given/a_command.js';

for (const action of ['execute', 'validate'] as const) {
    for (const override of [false, true]) {
        describe(`when calling ${action} without request defaults${override ? ' and overriding a global header' : ''}`, () => {
            let context: a_command;
            let originalHeaders: typeof Globals.httpHeadersCallback;
            let originalLocale: typeof Globals.locale;

            beforeEach(async () => {
                context = new a_command();
                context.fetchStub.resolves(Response.json({ isSuccess: true, isValid: true, isAuthorized: true, validationResults: [] }));
                originalHeaders = Globals.httpHeadersCallback;
                originalLocale = Globals.locale;
                Globals.locale = createLocale({ defaultLocale: 'nb', supported: ['nb'] });
                Globals.httpHeadersCallback = () => ({ 'X-Global': 'global', 'X-Custom': 'global', accept: 'text/plain' });
                if (override) {
                    context.command.setHttpHeadersCallback(() => ({ 'x-custom': 'command', 'content-type': 'text/plain' }));
                }

                await context.command[action]();
            });

            afterEach(() => {
                Globals.httpHeadersCallback = originalHeaders;
                Globals.locale = originalLocale;
                context.fetchHelper.restore();
            });

            it('should send the locale and global headers with command and transport precedence', () => {
                const headers = new Headers(context.fetchStub.firstCall.args[1].headers);
                Object.fromEntries(headers).should.deep.equal({
                    accept: 'application/json',
                    'accept-language': 'nb',
                    'content-type': 'application/json',
                    'x-custom': override ? 'command' : 'global',
                    'x-global': 'global'
                });
            });
        });
    }
}
