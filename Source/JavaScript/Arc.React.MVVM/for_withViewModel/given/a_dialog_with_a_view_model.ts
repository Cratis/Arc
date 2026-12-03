// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { createElement } from 'react';
import { render, act } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { inject, injectable } from 'tsyringe';
import { ArcContext } from '@cratis/arc.react';
import { DialogContextContent, DialogResponse, DialogResult } from '@cratis/arc.react/dialogs';
import { DialogMediator } from '../../dialogs/DialogMediator.js';
import { DialogMediatorHandler } from '../../dialogs/DialogMediatorHandler.js';
import { useDialog } from '../../dialogs/useDialog.js';
import { withViewModel } from '../../withViewModel.js';

export class NameRequest {
    constructor(readonly name: string) {
    }
}

/**
 * Renders a host that registers a dialog for {@link NameRequest}, where the dialog has a view model that
 * closes it through the dialog context it had injected.
 * @returns The handles a spec needs to request the dialog and close it from its view model.
 */
export function renderDialogWithViewModel() {
    const viewModels: NameDialogViewModel[] = [];
    const handler = new DialogMediatorHandler();

    @injectable()
    class NameDialogViewModel {
        constructor(@inject(DialogContextContent) readonly context: DialogContextContent<NameRequest, string>) {
            viewModels.push(this);
        }

        close(result: DialogResult, value?: string) {
            this.context.closeDialog(result, value);
        }
    }

    const NameDialog = withViewModel<NameDialogViewModel, NameRequest>(
        NameDialogViewModel,
        () => createElement('span', { 'data-testid': 'dialog' }));

    const Host = () => {
        const [Dialog] = useDialog<NameRequest, string>(NameRequest, NameDialog);
        return createElement(Dialog);
    };

    const rendered = render(createElement(MemoryRouter, null,
        createElement(ArcContext.Provider, { value: { microservice: '', development: false } },
            createElement(DialogMediator, { handler }, createElement(Host)))));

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
        /** The view model of the dialog that is showing. */
        get viewModel() { return viewModels[viewModels.length - 1]; },
        get isShowing() { return rendered.queryByTestId('dialog') !== null; }
    };
}

/**
 * Captures how a promise settled, without awaiting it.
 * @param promise The promise to capture.
 * @returns An object holding the value once the promise has settled.
 */
export function capture<T>(promise: Promise<T>) {
    const captured: { value?: T } = {};
    promise.then(value => captured.value = value);
    return captured;
}

/**
 * Lets pending promise continuations run.
 */
export async function flush() {
    await act(async () => {
        await new Promise(resolve => setTimeout(resolve, 0));
    });
}
