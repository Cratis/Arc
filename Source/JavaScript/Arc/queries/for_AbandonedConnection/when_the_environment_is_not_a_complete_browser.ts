// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import sinon from 'sinon';
import { AbandonedConnection } from '../AbandonedConnection.js';

describe('when the environment is not a complete browser', () => {
    let tryAgain: sinon.SinonStub;
    let connection: AbandonedConnection;

    beforeEach(() => {
        tryAgain = sinon.stub();
        connection = new AbandonedConnection(tryAgain);
    });

    afterEach(() => vi.unstubAllGlobals());

    for (const [description, value] of [['null', null], ['without events', {}]] as const) it(`should abandon and clear with globals that are ${description}`, () => {
        vi.stubGlobal('window', value);
        vi.stubGlobal('document', value);
        connection.abandon(new Map());
        connection.clear().should.be.true;
    });

    it('should not listen where it cannot stop listening', () => {
        const addEventListener = sinon.stub();
        vi.stubGlobal('window', { addEventListener });
        vi.stubGlobal('document', { addEventListener });
        connection.abandon(new Map());
        addEventListener.called.should.be.false;
    });

    it('should stop listening on the window it listened on', () => {
        const original = new EventTarget();
        vi.stubGlobal('window', original);
        connection.abandon(new Map());
        vi.stubGlobal('window', new EventTarget());
        connection.clear();
        original.dispatchEvent(new Event('online'));
        tryAgain.called.should.be.false;
    });

    it('should ignore a listener the environment did not remove', () => {
        const target = Object.assign(new EventTarget(), { removeEventListener: () => undefined });
        vi.stubGlobal('window', target);
        connection.abandon(new Map());
        connection.clear();
        target.dispatchEvent(new Event('online'));
        tryAgain.called.should.be.false;
    });

    it('should use the document it listened on', () => {
        const original = Object.assign(new EventTarget(), { visibilityState: 'visible' });
        vi.stubGlobal('document', original);
        connection.abandon(new Map());
        vi.stubGlobal('document', null);
        original.dispatchEvent(new Event('visibilitychange'));
        tryAgain.calledOnce.should.be.true;
    });
});
