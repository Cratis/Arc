// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { expect } from 'chai';
import { ValidationResultSeverity } from '../../validation/ValidationResultSeverity.js';
import { CommandResult } from '../CommandResult.js';

describe('when receiving a mapped command failure', () => {
    const serverResult = {
        correlationId: '0c0ee8c8-b5a6-4999-b030-6e6a0c931b91',
        isSuccess: false,
        isAuthorized: true,
        isValid: true,
        hasExceptions: true,
        validationResults: [],
        exceptionMessages: ['An unexpected error occurred.'],
        exceptionStackTrace: '',
        authorizationFailureReason: '',
        response: null,
    };

    it('should carry the stable public code', () => {
        const result = new CommandResult({ ...serverResult, errorCode: 'namespace_closing' }, Object, false);
        result.errorCode!.should.equal('namespace_closing');
        result.isRetryable.should.be.false;
    });

    it('should preserve public scalars without retaining unsupported data', () => {
        const feedback = { messageId: 'storage.temporarilyUnavailable', messageArguments: { attempts: 2, canRecover: true, private: { trace: 'private' } } };
        const result = new CommandResult({ ...serverResult, errorCode: 'namespace_closing', feedback }, Object, false);
        feedback.messageArguments.attempts = 9;

        expect(result.feedback).to.deep.equal({ messageId: 'storage.temporarilyUnavailable', messageArguments: { attempts: 2, canRecover: true } });
        expect(result.isRetryable).to.equal(false);
    });

    it('should keep authored validation metadata and reply language without changing the refusal', () => {
        const validation = {
            severity: ValidationResultSeverity.Error, message: 'Only three seats remain.', members: ['seats'], state: {},
            reason: 'rule', reasonDetail: 'SeatLimit', messageId: 'booking.seatsRemaining',
            messageArguments: { count: 3, kind: 'balcony', available: true, nonFinite: Infinity, unsafe: 2 ** 53 },
        };
        const result = new CommandResult({ ...serverResult, isValid: false, hasExceptions: false, validationResults: [validation] }, Object, false, 'en');

        expect(result.isValid).to.equal(false);
        expect(result.validationResults[0]).to.include({ message: validation.message, reasonDetail: 'SeatLimit', messageId: 'booking.seatsRemaining', replyLanguage: 'en' });
        expect(result.validationResults[0].messageArguments).to.deep.equal({ count: 3, kind: 'balcony', available: true });
    });

    it('should ignore malformed descriptors without changing the failure', () => {
        for (const feedback of [[], { messageId: ' storage.temporarilyUnavailable' }, { messageId: 42 }]) {
            const result = new CommandResult({ ...serverResult, errorCode: 'namespace_closing', feedback }, Object, false);
            expect(result.feedback).to.be.undefined;
            expect(result.errorCode).to.equal('namespace_closing');
            expect(result.hasExceptions).to.equal(true);
        }
    });

    it('should tolerate an older server without a code', () =>
        expect(new CommandResult(serverResult, Object, false).errorCode).to.be.undefined);

    it('should not carry the code into a later successful result', () =>
        expect(new CommandResult({ ...serverResult, isSuccess: true, hasExceptions: false, exceptionMessages: [] }, Object, false).errorCode).to.be.undefined);
});
