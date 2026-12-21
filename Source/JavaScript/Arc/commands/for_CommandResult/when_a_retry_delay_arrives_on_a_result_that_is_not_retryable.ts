// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { expect } from 'chai';
import { CommandResult } from '../CommandResult.js';

describe('when a retry delay arrives on a result that is not retryable', () => {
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
        isRetryable: false,
        retryAfter: '00:00:01.5000000',
        response: null
    }, Object, false);

    it('should ignore the retry delay', () => expect(result.retryAfter).to.be.undefined);
});
