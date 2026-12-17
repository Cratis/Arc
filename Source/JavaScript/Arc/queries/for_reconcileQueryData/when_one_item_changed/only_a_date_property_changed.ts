// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { reconcileQueryData } from '../../reconcileQueryData.js';

describe('when reconciling a snapshot in which only a date property changed', () => {
    const previous = [{ id: 1, value: 5, recordedAt: new Date(0) }];
    const next = [{ id: 1, value: 5, recordedAt: new Date(60000) }];

    const result = reconcileQueryData(previous, next);

    it('should not discard the update', () => result.should.not.equal(previous));
    it('should take the new item', () => result[0].should.equal(next[0]));
    it('should carry the new time', () => result[0].recordedAt.getTime().should.equal(60000));
});
