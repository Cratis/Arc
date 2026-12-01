// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

// @vitest-environment jsdom

import { act } from '@testing-library/react';
import { DialogResponse, DialogResult } from '@cratis/arc.react/dialogs';
import { renderDialogWithViewModel, NameRequest, capture, flush } from './given/a_dialog_with_a_view_model.js';

describe('when its view model closes a dialog that replaced a pending opening', () => {
    let dialog: ReturnType<typeof renderDialogWithViewModel>;
    let replaced: { value?: DialogResponse<string> };
    let current: { value?: DialogResponse<string> };
    let requestSeenByViewModel: NameRequest;

    beforeEach(async () => {
        dialog = renderDialogWithViewModel();
        replaced = capture(dialog.show(new NameRequest('Ada')));
        current = capture(dialog.show(new NameRequest('Grace')));
        await flush();

        requestSeenByViewModel = dialog.viewModel.context.request;
        act(() => dialog.viewModel.close(DialogResult.Ok, 'done'));
        await flush();
    });

    it('should resolve the replaced request as cancelled', () => replaced.value!.should.deep.equal([DialogResult.Cancelled, undefined]));
    it('should give the view model the current request', () => requestSeenByViewModel.name.should.equal('Grace'));
    it('should resolve the current request with what the view model closed with', () => current.value!.should.deep.equal([DialogResult.Ok, 'done']));
    it('should hide the dialog', () => dialog.isShowing.should.be.false);
});
