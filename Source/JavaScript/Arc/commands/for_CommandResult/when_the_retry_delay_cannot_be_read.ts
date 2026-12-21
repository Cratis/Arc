// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { expect } from 'chai';
import { CommandResult } from '../CommandResult.js';

describe('when the retry delay cannot be read', () => {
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
        retryAfter: 'soon',
        response: null
    }, Object, false);

    it('should construct the result without a retry delay', () => expect(result.retryAfter).to.be.undefined);
});
