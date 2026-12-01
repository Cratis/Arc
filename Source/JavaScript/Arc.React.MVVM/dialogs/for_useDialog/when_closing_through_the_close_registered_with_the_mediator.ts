// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

// @vitest-environment jsdom

import { act } from '@testing-library/react';
import { CloseDialog, DialogResult, DialogResponse } from '@cratis/arc.react/dialogs';
import { renderMediatedDialogHost, NameRequest } from './given/a_mediated_dialog_host.js';

describe('when closing through the close registered with the mediator', () => {
    let host: ReturnType<typeof renderMediatedDialogHost>;
    let closeCapturedBeforeAnyOpening: CloseDialog<string>;
    let firstResponse: DialogResponse<string>;
    let secondResponse: DialogResponse<string>;

    beforeEach(async () => {
        host = renderMediatedDialogHost();
        closeCapturedBeforeAnyOpening = host.registeredClose;

        const first = host.show(new NameRequest('Ada'));
        act(() => closeCapturedBeforeAnyOpening(DialogResult.Ok, 'first'));
        firstResponse = await first;

        const second = host.show(new NameRequest('Grace'));
        act(() => closeCapturedBeforeAnyOpening(DialogResult.Ok, 'second'));
        secondResponse = await second;
    });

    it('should close the first opening', () => firstResponse.should.deep.equal([DialogResult.Ok, 'first']));
    it('should close the second opening', () => secondResponse.should.deep.equal([DialogResult.Ok, 'second']));
    it('should hide the dialog', () => host.isShowing.should.be.false);
});
