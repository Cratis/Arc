// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

// @vitest-environment jsdom

import { act } from '@testing-library/react';
import { DialogContextContent, DialogResult, DialogResponse } from '@cratis/arc.react/dialogs';
import { renderMediatedDialogHost, NameRequest } from './given/a_mediated_dialog_host.js';

describe('when reopening in the same batch with an equal request', () => {
    let host: ReturnType<typeof renderMediatedDialogHost>;
    let before: DialogContextContent<NameRequest, string>;
    let after: DialogContextContent<NameRequest, string>;
    let firstResponse: DialogResponse<string>;
    let secondResponse: DialogResponse<string>;

    beforeEach(async () => {
        host = renderMediatedDialogHost();
        const request = new NameRequest('Ada');
        const first = host.show(request);
        before = host.dialogContext;

        let second: Promise<DialogResponse<string>>;
        act(() => {
            before.closeDialog(DialogResult.Cancelled);
            second = host.showWithinBatch(request);
        });
        after = host.dialogContext;
        firstResponse = await first;

        act(() => after.closeDialog(DialogResult.Ok, 'Grace'));
        secondResponse = await second!;
    });

    it('should mount a new dialog component for the new opening', () => host.mounts.should.equal(2));
    it('should hand the dialog the same request', () => after.request.should.equal(before.request));
    it('should identify a new opening to the dialog', () => after.opening!.should.not.equal(before.opening));
    it('should give the new opening its own id', () => after.opening!.id.should.not.equal(before.opening!.id));
    it('should mark the previous opening as no longer open', () => before.opening!.isOpen.should.be.false);
    it('should resolve the first opening with its own close', () => firstResponse.should.deep.equal([DialogResult.Cancelled, undefined]));
    it('should resolve the second opening with its own close', () => secondResponse.should.deep.equal([DialogResult.Ok, 'Grace']));
});
