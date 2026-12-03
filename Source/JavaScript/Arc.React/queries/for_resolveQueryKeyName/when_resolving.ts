// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { resolveQueryKeyName } from '../resolveQueryKeyName.js';

describe('when resolving the key name of a query', () => {
    const name = 'Specs.Resolving';
    let first: string;
    let sameRouteAgain: string;
    let otherRoute: string;
    let otherRouteAgain: string;
    let thirdRoute: string;
    let otherName: string;

    beforeEach(() => {
        first = resolveQueryKeyName(name, '/first');
        sameRouteAgain = resolveQueryKeyName(name, '/first');
        otherRoute = resolveQueryKeyName(name, '/second');
        otherRouteAgain = resolveQueryKeyName(name, '/second');
        thirdRoute = resolveQueryKeyName(name, '/third');
        otherName = resolveQueryKeyName('Specs.ResolvingOther', '/second');
    });

    it('should keep the name for the first route', () => first.should.equal(name));
    it('should resolve the same name and route to the same key name', () => sameRouteAgain.should.equal(first));
    it('should give another route with the same name a key name of its own', () => otherRoute.should.not.equal(first));
    it('should resolve the other route to the same key name every time', () => otherRouteAgain.should.equal(otherRoute));
    it('should give each route a key name of its own', () => thirdRoute.should.not.equal(otherRoute));
    it('should keep the name that is the first for its own name', () => otherName.should.equal('Specs.ResolvingOther'));
});
