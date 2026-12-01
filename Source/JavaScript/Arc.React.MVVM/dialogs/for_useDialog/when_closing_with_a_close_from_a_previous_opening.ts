// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

// @vitest-environment jsdom

import { act } from '@testing-library/react';
import { CloseDialog, DialogResult, DialogResponse } from '@cratis/arc.react/dialogs';
import { renderMediatedDialogHost, track, flush, NameRequest } from './given/a_mediated_dialog_host.js';

describe('when closing with a close from a previous opening', () => {
    let host: ReturnType<typeof renderMediatedDialogHost>;
    let staleClose: CloseDialog<string>;
    let settledAfterStaleClose: boolean;
    let showingAfterStaleClose: boolean;
    let response: DialogResponse<string>;

    beforeEach(async () => {
        host = renderMediatedDialogHost();
        const first = host.show(new NameRequest('Ada'));
        staleClose = host.dialogContext.closeDialog;
        act(() => staleClose(DialogResult.Cancelled));
        await first;

        const second = host.show(new NameRequest('Grace'));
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
