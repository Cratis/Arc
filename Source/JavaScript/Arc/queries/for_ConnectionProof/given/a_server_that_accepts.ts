// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import sinon from 'sinon';
import { a_direct_connection, transports as directTransports } from '../../for_AbandonedConnection/given/a_direct_connection.js';
import { an_abandoned_hub_connection, transports as hubTransports } from '../../for_AbandonedConnection/given/an_abandoned_hub_connection.js';
import { ReconnectPolicy } from '../../ReconnectPolicy.js';

type Server = {
    policy: { schedule: sinon.SinonStub; reset: sinon.SinonStub; cancel?: sinon.SinonStub };
    accept: () => void;
    push: (result: object) => void;
    close: () => void;
    openedConnections: () => number;
    dispose: () => void;
};

function direct(transport: (typeof directTransports)[number][1]): Server {
    const context = new a_direct_connection(transport);
    return {
        policy: context.policy,
        accept: () => context.opened.at(-1)!.onopen!(),
        push: (result) => context.opened.at(-1)!.onmessage!({ data: JSON.stringify(result) }),
        close: () => context.lose(),
        openedConnections: () => context.opened.length,
        dispose: () => context.dispose(),
    };
}

function hub(createHub: (typeof hubTransports)[number][1]): Server {
    const context = new an_abandoned_hub_connection(createHub);
    return {
        policy: context.hub.policy,
        accept: () => context.hub.announce(),
        push: (result) => context.hub.push(result),
        close: () => context.hub.lose(),
        openedConnections: () => context.hub.openedConnections(),
        dispose: () => context.dispose(),
    };
}

export const connections: [string, () => Server][] = [
    ...directTransports.map(([name, transport]): [string, () => Server] => [`direct ${name}`, () => direct(transport)]),
    ...hubTransports.map(([name, createHub]): [string, () => Server] => [`hub ${name}`, () => hub(createHub)]),
];

/** A connection with the default reconnect policy, to a server that accepts every connection. */
export class a_server_that_accepts {
    readonly clock = sinon.useFakeTimers();
    readonly server: Server;

    constructor(createServer: () => Server) {
        sinon.stub(console, 'error');
        this.server = createServer();
        const policy = new ReconnectPolicy();
        this.server.policy.schedule.callsFake((callback: () => void, label: string) => policy.schedule(callback, label));
        this.server.policy.reset.callsFake(() => policy.reset());
        this.server.policy.cancel?.callsFake(() => policy.cancel());
    }

    /**
     * Accepts the connection, does something on it, closes it and waits for the next one.
     * @param whileOpen What happens on the connection before it closes.
     * @returns How long it took before the next connection was opened, or undefined if none was.
     */
    round(whileOpen: () => void): number | undefined {
        this.server.accept();
        whileOpen();
        this.server.close();
        const opened = this.server.openedConnections();
        for (let waited = 0; waited <= 20000; waited += 500) {
            if (this.server.openedConnections() > opened) return waited;
            this.clock.tick(500);
        }
        return undefined;
    }

    dispose(): void {
        this.server.dispose();
        sinon.restore();
    }
}
