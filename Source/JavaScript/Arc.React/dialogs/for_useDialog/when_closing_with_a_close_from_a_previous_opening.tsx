// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { act } from '@testing-library/react';
import { CloseDialog } from '../CloseDialog.js';
import { DialogResult } from '../DialogResult.js';
import { DialogResponse } from '../DialogResponse.js';
import { renderDialogHost, track, flush } from './given/a_dialog_host.js';

describe('when closing with a close from a previous opening', () => {
    let host: ReturnType<typeof renderDialogHost>;
    let staleClose: CloseDialog<string>;
    let settledAfterStaleClose: boolean;
    let showingAfterStaleClose: boolean;
    let response: DialogResponse<string>;

    beforeEach(async () => {
        host = renderDialogHost();
        const first = host.show({ name: 'Ada' });
        staleClose = host.dialogContext.closeDialog;
        act(() => staleClose(DialogResult.Cancelled));
        await first;

        const second = host.show({ name: 'Grace' });
        const tracked = track(second);
        act(() => staleClose(DialogResult.Ok, 'stale'));
        await flush();
        showingAfterStaleClose = host.isShowing;
        settledAfterStaleClose = tracked.settled;

        act(() => host.dialogContext.closeDialog(DialogResult.Ok, 'current'));
        response = await second;
    });

    it('should not resolve the current opening', () => settledAfterStaleClose.should.be.false);
    it('should keep the current dialog showing', () => showingAfterStaleClose.should.be.true);
    it('should resolve the current opening with its own close', () => response.should.deep.equal([DialogResult.Ok, 'current']));
});
