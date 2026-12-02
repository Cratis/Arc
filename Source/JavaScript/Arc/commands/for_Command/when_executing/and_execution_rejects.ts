// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { given } from '../../../given.js';
import { getCommandExecutionState } from '../../index.js';
import { a_command } from '../given/a_command.js';

describe('when executing a command and execution rejects', given(a_command, context => {
    const error = new Error('Could not build request headers');
    let rejection: unknown;

    beforeEach(async () => {
        rejection = undefined;
        context.fetchHelper.stubFetch();
        context.command.setHttpHeadersCallback(() => { throw error; });
        try {
            await context.command.execute();
        } catch (caught) {
            rejection = caught;
        }
    });

    afterEach(() => context.fetchStub.restore());

    it('should reject with the original error', () => expect(rejection).to.equal(error));
    it('should be idle after rejection', () => getCommandExecutionState(context.command).isExecuting.should.be.false);
}));
