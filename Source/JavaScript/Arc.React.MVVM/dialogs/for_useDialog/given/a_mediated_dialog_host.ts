// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { createElement, useState } from 'react';
import { render, act } from '@testing-library/react';
import { DialogContextContent, DialogResponse, useDialogContext } from '@cratis/arc.react/dialogs';
import { DialogMediator } from '../../DialogMediator.js';
import { DialogMediatorHandler } from '../../DialogMediatorHandler.js';
import { useDialog } from '../../useDialog.js';

export class NameRequest {
    constructor(readonly name: string) {
    }
}

/**
 * Renders a host that registers a dialog for {@link NameRequest} with the dialog mediator, with a dialog
 * component that records what it observes.
 * @returns The handles a spec needs to request the dialog as a view model would and inspect what the dialog component saw.
 */
export function renderMediatedDialogHost() {
    const observed: DialogContextContent<NameRequest, string>[] = [];
    const handler = new DialogMediatorHandler();
    let mounts = 0;

    const NameDialog = () => {
        observed.push(useDialogContext<NameRequest, string>());
        const [mounted] = useState(() => ++mounts);
        return createElement('span', { 'data-testid': 'dialog' }, mounted);
    };

    const Host = () => {
        const [Dialog] = useDialog<NameRequest, string>(NameRequest, NameDialog);
        return createElement(Dialog);
    };

    const rendered = render(createElement(DialogMediator, { handler }, createElement(Host)));

    return {
        rendered,
        /** Requests the dialog through the mediator and commits the resulting render. */
        show: (request: NameRequest) => {
            let promise: Promise<DialogResponse<string>>;
            act(() => {
                promise = handler.show<NameRequest, string>(request);
            });
            return promise!;
        },
        /** Requests the dialog without committing; for use inside a batch the spec controls. */
        showWithinBatch: (request: NameRequest) => handler.show<NameRequest, string>(request),
        /** The close function the mediator hands to view models, as used by the busy indicator. */
        get registeredClose() { return handler.getRegistration<NameRequest, string>(NameRequest).resolver; },
        /** The context the dialog component saw in its latest render. */
        get dialogContext() { return observed[observed.length - 1]; },
        get mounts() { return mounts; },
        get isShowing() { return rendered.queryByTestId('dialog') !== null; }
    };
}

/**
 * Tracks whether a promise has settled, without awaiting it.
 * @param promise The promise to track.
 * @returns An object telling whether the promise has settled.
 */
export function track<T>(promise: Promise<T>) {
    const tracked = { settled: false };
    promise.then(() => tracked.settled = true);
    return tracked;
}

/**
 * Lets pending promise continuations run.
 */
export async function flush() {
    await act(async () => {
        await new Promise(resolve => setTimeout(resolve, 0));
    });
}
