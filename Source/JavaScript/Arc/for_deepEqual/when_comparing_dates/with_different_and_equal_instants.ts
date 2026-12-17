// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { deepEqual } from '../../deepEqual.js';

describe('when comparing dates', () => {
    const sameInstant = deepEqual(new Date(1000), new Date(1000));
    const differentInstant = deepEqual(new Date(0), new Date(3600000));
    const dateAgainstEmptyObject = deepEqual(new Date(0), {});
    const nestedDifferentInstant = deepEqual({ recordedAt: new Date(0) }, { recordedAt: new Date(60000) });
    const bothInvalid = deepEqual(new Date(NaN), new Date(NaN));
    const differentSet = deepEqual(new Set([1]), new Set([2]));
    const differentMapValue = deepEqual(new Map([['a', new Date(0)]]), new Map([['a', new Date(1)]]));
    const equalMap = deepEqual(new Map([['a', 1]]), new Map([['a', 1]]));
    const differentRegExp = deepEqual(/a/g, /a/i);

    it('should be equal for the same instant', () => sameInstant.should.be.true);
    it('should not be equal for different instants', () => differentInstant.should.be.false);
    it('should not be equal to a plain empty object', () => dateAgainstEmptyObject.should.be.false);
    it('should not be equal when a nested date differs', () => nestedDifferentInstant.should.be.false);
    it('should treat two invalid dates as equal', () => bothInvalid.should.be.true);
    it('should not be equal for different sets', () => differentSet.should.be.false);
    it('should not be equal for maps with a different date value', () => differentMapValue.should.be.false);
    it('should be equal for equal maps', () => equalMap.should.be.true);
    it('should not be equal for regular expressions with different flags', () => differentRegExp.should.be.false);
});
