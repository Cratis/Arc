// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { CommandResult } from '../CommandResult.js';

describe('when the failure is retryable with a delay', () => {
    const result = new CommandResult({
        correlationId: '00000000-0000-0000-0000-000000000000',
        isSuccess: false,
        isAuthorized: true,
        isValid: true,
        hasExceptions: true,
        validationResults: [],
        exceptionMessages: ['The append was temporarily refused.'],
        exceptionStackTrace: '',
        authorizationFailureReason: '',
        isRetryable: true,
        retryAfter: '00:00:01.5000000',
        response: null
    }, Object, false);

    it('should read the delay in milliseconds', () => result.retryAfter!.totalMilliseconds.should.equal(1500));
    it('should still be retryable', () => result.isRetryable.should.be.true);
});
