// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

// @vitest-environment jsdom

import { act } from '@testing-library/react';
import { DialogResponse, DialogResult } from '@cratis/arc.react/dialogs';
import { renderDialogWithViewModel, NameRequest, capture, flush } from './given/a_dialog_with_a_view_model.js';

describe('when its view model closes a dialog reopened in the same batch', () => {
    let dialog: ReturnType<typeof renderDialogWithViewModel>;
    let first: { value?: DialogResponse<string> };
    let second: { value?: DialogResponse<string> };
    let requestSeenByViewModel: NameRequest;

    beforeEach(async () => {
        dialog = renderDialogWithViewModel();
        first = capture(dialog.show(new NameRequest('Ada')));
        await flush();

        act(() => {
            dialog.viewModel.close(DialogResult.Cancelled);
            second = capture(dialog.showWithinBatch(new NameRequest('Grace')));
        });
        await flush();

        requestSeenByViewModel = dialog.viewModel.context.request;
        act(() => dialog.viewModel.close(DialogResult.Ok, 'done'));
        await flush();
    });

    it('should resolve the first request with what its view model closed with', () => first.value!.should.deep.equal([DialogResult.Cancelled, undefined]));
    it('should give the view model the reopened request', () => requestSeenByViewModel.name.should.equal('Grace'));
    it('should resolve the reopened request with what the view model closed with', () => second.value!.should.deep.equal([DialogResult.Ok, 'done']));
    it('should hide the dialog', () => dialog.isShowing.should.be.false);
});
