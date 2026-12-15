// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { Globals } from '../../../Globals.js';
import { a_command } from '../given/a_command.js';

describe('when executing with an expected rehearsal', () => {
    let context: a_command;

    beforeEach(() => {
        context = new a_command();
        Globals.expectedRehearsal = 'staging';
    });

    afterEach(() => {
        Globals.expectedRehearsal = undefined;
        context.fetchHelper.restore();
    });

    it('should send the expected rehearsal', async () => {
        context.fetchStub.resolves(Response.json({ isSuccess: true, isValid: true, isAuthorized: true, validationResults: [] }));
        await context.command.execute();
        new Headers(context.fetchStub.firstCall.args[1].headers).get('x-cratis-expected-rehearsal')!.should.equal('staging');
    });

    it('should fail with a reload hint and not parse the refusal as a result when the server reports a mismatch', async () => {
        context.fetchStub.resolves(Response.json({ refusal: 'rehearsal-mismatch', effective: 'production' }, { status: 409 }));
        const result = await context.command.execute();
        result.isSuccess.should.be.false;
        result.exceptionMessages[0].should.contain('Reload the page');
    });
});
