// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { act } from '@testing-library/react';
import { CloseDialog } from '../CloseDialog.js';
import { DialogResult } from '../DialogResult.js';
import { DialogResponse } from '../DialogResponse.js';
import { renderDialogHost } from './given/a_dialog_host.js';

describe('when closing through the context returned to the host', () => {
    let host: ReturnType<typeof renderDialogHost>;
    let closeCapturedBeforeAnyOpening: CloseDialog<string>;
    let firstResponse: DialogResponse<string>;
    let secondResponse: DialogResponse<string>;

    beforeEach(async () => {
        host = renderDialogHost();
        closeCapturedBeforeAnyOpening = host.hostContext.closeDialog;

        const first = host.show({ name: 'Ada' });
        act(() => closeCapturedBeforeAnyOpening(DialogResult.Ok, 'first'));
        firstResponse = await first;

        const second = host.show({ name: 'Grace' });
        act(() => closeCapturedBeforeAnyOpening(DialogResult.Ok, 'second'));
        secondResponse = await second;
    });

    it('should close the first opening', () => firstResponse.should.deep.equal([DialogResult.Ok, 'first']));
    it('should close the second opening', () => secondResponse.should.deep.equal([DialogResult.Ok, 'second']));
    it('should hide the dialog', () => host.isShowing.should.be.false);
});
