// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import type { ValidationMessageArguments } from './validation/ValidationResult.js';

/** Catalog feedback deliberately authored by a public exception response mapper. */
export interface PublicFailureFeedback {
    readonly messageId: string;
    readonly messageArguments?: ValidationMessageArguments;
}

export interface FailureFeedbackResult {
    readonly isAuthorized: boolean;
    readonly isSuccess: boolean;
    readonly isValid?: boolean;
    readonly hasExceptions?: boolean;
    readonly isReady?: boolean;
    readonly isRetryable?: boolean;
    readonly errorCode?: string;
    readonly feedback?: unknown;
}

export function readMessageId(value: unknown): string | undefined {
    const hasUntrimmedWhitespace = typeof value === 'string' && (value.trim() !== value || value.startsWith('\u0085') || value.endsWith('\u0085'));
    return typeof value === 'string' && value && !hasUntrimmedWhitespace ? value : undefined;
}

export function isMessageScalar(value: unknown): value is string | number | boolean {
    return typeof value === 'string' || typeof value === 'boolean'
        || (typeof value === 'number' && (Number.isSafeInteger(value) || (Number.isFinite(value) && !Number.isInteger(value))));
}

export function readMessageArguments(value: unknown): ValidationMessageArguments | undefined {
    if (!isObject(value)) return undefined;
    const scalars: Record<string, string | number | boolean> = Object.create(null);
    for (const [name, argument] of Object.entries(value)) {
        if (isMessageScalar(argument)) scalars[name] = argument;
    }
    return Object.freeze(scalars);
}

/**
 * Tells whether a result is a failure deliberately mapped by a public exception response mapper: an authorized, valid,
 * settled, non-retryable failure that carries a stable error code. Catalog feedback is optional for such a failure.
 * @param result The result to inspect.
 * @returns True if the result is a mapped failure.
 */
export function isMappedFailure(result: FailureFeedbackResult): boolean {
    return result.isAuthorized === true && result.isSuccess === false && result.isValid === true
        && result.hasExceptions === true && result.isReady !== false && !result.isRetryable
        && typeof result.errorCode === 'string' && result.errorCode !== '';
}

export function readMappedFailureFeedback(result: FailureFeedbackResult): PublicFailureFeedback | undefined {
    const { feedback } = result;
    if (!isObject(feedback) || !isMappedFailure(result)) return undefined;
    const messageId = readMessageId(feedback.messageId);
    if (messageId === undefined) return undefined;
    const messageArguments = readMessageArguments(feedback.messageArguments);
    return Object.freeze(messageArguments === undefined ? { messageId } : { messageId, messageArguments });
}

function isObject(value: unknown): value is Record<string, unknown> {
    return typeof value === 'object' && value !== null && !Array.isArray(value);
}
