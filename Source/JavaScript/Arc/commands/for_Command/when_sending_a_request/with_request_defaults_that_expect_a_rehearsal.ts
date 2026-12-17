// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { Globals } from '../../../Globals.js';
import { a_command } from '../given/a_command.js';

describe('when executing with request defaults that expect a rehearsal', () => {
    let context: a_command;
    let expectedRehearsal: string;

    beforeEach(() => {
        context = new a_command();
        Globals.expectedRehearsal = 'production';
        expectedRehearsal = 'staging';
        context.command.setRequestDefaults({ expectedRehearsal: () => expectedRehearsal });
    });

    afterEach(() => {
        Globals.expectedRehearsal = undefined;
        context.fetchHelper.restore();
    });

    it('should send the scoped expectation rather than the global one', async () => {
        context.fetchStub.resolves(Response.json({ isSuccess: true, isValid: true, isAuthorized: true, validationResults: [] }));
        await context.command.execute();
        new Headers(context.fetchStub.firstCall.args[1].headers).get('x-cratis-expected-rehearsal')!.should.equal('staging');
    });

    it('should name the rehearsal sent with the command when the server reports a mismatch', async () => {
        context.fetchStub.callsFake(async () => {
            expectedRehearsal = 'preview';
            return Response.json({ refusal: 'rehearsal-mismatch', effective: 'production' }, { status: 409 });
        });
        const result = await context.command.execute();
        result.isSuccess.should.be.false;
        result.exceptionMessages[0].should.contain('staging');
    });
});
