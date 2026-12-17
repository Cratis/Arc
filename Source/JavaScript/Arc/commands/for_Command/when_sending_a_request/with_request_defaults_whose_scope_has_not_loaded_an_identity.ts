// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { Globals } from '../../../Globals.js';
import { a_command } from '../given/a_command.js';

describe('when executing with request defaults whose scope has not loaded an identity', () => {
    let context: a_command;

    beforeEach(() => {
        context = new a_command();
        Globals.expectedRehearsal = 'production';
        context.command.setRequestDefaults({ expectedRehearsal: () => undefined });
    });

    afterEach(() => {
        Globals.expectedRehearsal = undefined;
        context.fetchHelper.restore();
    });

    it('should not send the global expectation', async () => {
        context.fetchStub.resolves(Response.json({ isSuccess: true, isValid: true, isAuthorized: true, validationResults: [] }));
        await context.command.execute();
        new Headers(context.fetchStub.firstCall.args[1].headers).has('x-cratis-expected-rehearsal').should.be.false;
    });
});
