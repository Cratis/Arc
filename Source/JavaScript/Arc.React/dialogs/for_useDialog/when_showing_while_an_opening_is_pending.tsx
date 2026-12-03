// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { act } from '@testing-library/react';
import { CloseDialog } from '../CloseDialog.js';
import { DialogResult } from '../DialogResult.js';
import { DialogResponse } from '../DialogResponse.js';
import { DialogOpening } from '../DialogOpening.js';
import { renderDialogHost, track, flush } from './given/a_dialog_host.js';

describe('when showing while an opening is pending', () => {
    let host: ReturnType<typeof renderDialogHost>;
    let replacedOpening: DialogOpening;
    let replacedClose: CloseDialog<string>;
    let replacedSettled: boolean;
    let replacedResponse: DialogResponse<string> | undefined;
    let currentAfterReplacedClose: boolean;
    let showingAfterReplacedClose: boolean;
    let response: DialogResponse<string>;

    beforeEach(async () => {
        host = renderDialogHost();
        const first = host.show({ name: 'Ada' });
        const replaced = track(first);
        first.then(value => replacedResponse = value);
        replacedOpening = host.dialogContext.opening!;
        replacedClose = host.dialogContext.closeDialog;

        const second = host.show({ name: 'Grace' });
        const current = track(second);
        await flush();
        replacedSettled = replaced.settled;

        act(() => replacedClose(DialogResult.Ok, 'stale'));
        await flush();
        currentAfterReplacedClose = current.settled;
        showingAfterReplacedClose = host.isShowing;

        act(() => host.dialogContext.closeDialog(DialogResult.Ok, 'current'));
        response = await second;
    });

    it('should settle the replaced opening', () => replacedSettled.should.be.true);
    it('should settle the replaced opening as cancelled', () => replacedResponse!.should.deep.equal([DialogResult.Cancelled, undefined]));
    it('should mark the replaced opening as no longer open', () => replacedOpening.isOpen.should.be.false);
    it('should hand the dialog the newest request', () => host.dialogContext.request.name.should.equal('Grace'));
    it('should not resolve the current opening from the replaced close', () => currentAfterReplacedClose.should.be.false);
    it('should keep the dialog showing after the replaced close', () => showingAfterReplacedClose.should.be.true);
    it('should resolve the current opening with its own close', () => response.should.deep.equal([DialogResult.Ok, 'current']));
});
