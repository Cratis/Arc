// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { ConnectionProof } from '../ConnectionProof.js';
import { a_server_that_accepts, connections } from './given/a_server_that_accepts.js';

for (const [name, createServer] of connections) describe(`when a server accepts and closes a ${name} connection`, () => {
    let context: a_server_that_accepts;
    const failed = { isSuccess: false, isAuthorized: true, isValid: true, hasExceptions: true };
    const successful = { isSuccess: true, isAuthorized: true, isValid: true, hasExceptions: false, data: ['item'] };
    const fail = () => context.server.push(failed);
    const succeed = () => context.server.push(successful);

    beforeEach(() => context = new a_server_that_accepts(createServer));
    afterEach(() => context.dispose());

    it('should wait longer each time when the query fails', () =>
        [fail, fail, fail].map(_ => context.round(_)).should.deep.equal([1000, 1500, 2000]));

    it('should wait longer each time when nothing is received', () =>
        [1, 2, 3].map(() => context.round(() => undefined)).should.deep.equal([1000, 1500, 2000]));

    it('should give up after the last attempt', () => {
        for (let attempt = 0; attempt < 100; attempt++) context.round(fail);
        (context.round(fail) === undefined).should.be.true;
    });

    it('should start over after a successful result', () =>
        [fail, fail, succeed, fail].map(_ => context.round(_)).should.deep.equal([1000, 1500, 1000, 1500]));

    it('should start over after a quiet connection that lasted', () => {
        const lastQuietly = () => context.clock.tick(ConnectionProof.QuietPeriodMs);
        [fail, fail, lastQuietly].map(_ => context.round(_)).should.deep.equal([1000, 1500, 1000]);
    });
});
