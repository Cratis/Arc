// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { useState } from 'react';
import { render, act } from '@testing-library/react';
import { useDialog } from '../../useDialog.js';
import { DialogContextContent, useDialogContext } from '../../DialogContext.js';
import { DialogResponse } from '../../DialogResponse.js';
import { ShowDialog } from '../../ShowDialog.js';

export type NameRequest = { name: string };

/**
 * Renders a host that owns a dialog through useDialog, with a dialog component that records what it observes.
 * @returns The handles a spec needs to open the dialog and inspect what the dialog component saw.
 */
export function renderDialogHost() {
    const observed: DialogContextContent<NameRequest, string>[] = [];
    let mounts = 0;
    let showDialog: ShowDialog<NameRequest, string>;
    let hostContext: DialogContextContent<NameRequest, string>;

    const NameDialog = () => {
        observed.push(useDialogContext<NameRequest, string>());
        const [mounted] = useState(() => ++mounts);
        return <span data-testid="dialog">{mounted}</span>;
    };

    const Host = () => {
        const [Dialog, show, context] = useDialog<string, NameRequest>(NameDialog);
        showDialog = show;
        hostContext = context;
        return <Dialog />;
    };

    const rendered = render(<Host />);

    return {
        rendered,
        /** Opens the dialog and commits the resulting render. */
        show: (request: NameRequest) => {
            let promise: Promise<DialogResponse<string>>;
            act(() => {
                promise = showDialog(request);
            });
            return promise!;
        },
        /** Opens the dialog without committing; for use inside a batch the spec controls. */
        showWithinBatch: (request: NameRequest) => showDialog(request),
        /** The context the dialog component saw in its latest render. */
        get dialogContext() { return observed[observed.length - 1]; },
        /** The context useDialog returned to the host in its latest render. */
        get hostContext() { return hostContext; },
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
        await Promise.resolve();
    });
}
