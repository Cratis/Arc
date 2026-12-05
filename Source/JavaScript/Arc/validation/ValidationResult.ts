// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { ValidationResultReason } from './ValidationResultReason.js';
import { ValidationResultSeverity } from './ValidationResultSeverity.js';

/* eslint-disable @typescript-eslint/no-explicit-any */

/** Named scalar values used by a validation message descriptor. */
export type ValidationMessageArguments = Readonly<Record<string, string | number | boolean>>;

/**
 * Represents a validation error with a message for one or more members.
 * Client-generated missing required properties use `rule` with `ValidationResultReasonDetail.Required`.
 * Their messages are framework diagnostics, not application-authored user-facing copy.
 */
export class ValidationResult {
    /**
     * Initializes a new instance of the {@link ValidationResult} class.
     * @param severity The severity of the result.
     * @param message The message. A developer diagnostic when {@link reason} is anything but `rule`,
     * or when the client supplies the `Required` reasonDetail.
     * @param members The members the result is attributed to.
     * @param state State associated with the result - the rule author's, carried straight through.
     * @param reason What composed the result. Defaults to `rule`, meaning an authored rule rejected the input.
     * @param reasonDetail Which specific thing within {@link reason} produced the result - the name of the violated
     * constraint for `constraintViolation`, for instance. Undefined when the reason carries no finer identity.
     * Branch on this rather than matching {@link message}, which is prose and free to change.
     * @param messageArguments Named values for the message descriptor, when available.
     * @param replyLanguage Language of server-authored text, when known.
     * @param messageId Explicit catalog message ID, independent of the reason for the rejection.
     */
    constructor(
        readonly severity: ValidationResultSeverity,
        readonly message: string,
        readonly members: string[],
        readonly state: any,
        readonly reason: ValidationResultReason = ValidationResultReason.Rule,
        readonly reasonDetail?: string,
        readonly messageArguments?: ValidationMessageArguments,
        readonly replyLanguage?: string,
        readonly messageId?: string) {
    }
}
