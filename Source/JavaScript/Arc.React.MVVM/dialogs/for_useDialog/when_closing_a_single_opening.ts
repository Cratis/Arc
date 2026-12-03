// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

// @vitest-environment jsdom

import { act } from '@testing-library/react';
import { DialogResult, DialogResponse } from '@cratis/arc.react/dialogs';
import { renderMediatedDialogHost, NameRequest } from './given/a_mediated_dialog_host.js';

describe('when closing a single opening', () => {
    let host: ReturnType<typeof renderMediatedDialogHost>;
    let request: NameRequest;
    let observedRequest: NameRequest;
    let wasOpen: boolean;
    let response: DialogResponse<string>;

    beforeEach(async () => {
        host = renderMediatedDialogHost();
        request = new NameRequest('Ada');
        const promise = host.show(request);
        const context = host.dialogContext;
        observedRequest = context.request;
        wasOpen = context.opening!.isOpen;
        act(() => context.closeDialog(DialogResult.Ok, 'Grace'));
        response = await promise;
    });

    it('should hand the request to the dialog', () => observedRequest.should.equal(request));
    it('should identify the opening to the dialog while it is open', () => wasOpen.should.be.true);
    it('should resolve with the result and value', () => response.should.deep.equal([DialogResult.Ok, 'Grace']));
    it('should hide the dialog', () => host.isShowing.should.be.false);
    it('should mark the opening as no longer open', () => host.dialogContext.opening!.isOpen.should.be.false);
});
