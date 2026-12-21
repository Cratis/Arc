// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { Guid, TimeSpan } from '@cratis/fundamentals';
import { ICommandResult } from './ICommandResult.js';
import { ValidationResult, type ValidationMessageArguments } from '../validation/ValidationResult.js';
import { readMappedFailureFeedback, readMessageArguments, readMessageId, type PublicFailureFeedback } from '../resultFeedback.js';
import { isNotAvailable } from '../availability/isNotAvailable.js';
import { isSuspended } from '../availability/isSuspended.js';
import { Constructor, JsonSerializer } from '@cratis/fundamentals';

/**
 * Delegate type for the onSuccess callback.
 */
type OnSuccess = (<TResponse>(response: TResponse) => void) | (() => void);

/**
 * Delegate type for the onFailed callback.
 */
type OnFailed<TResponse> = ((commandResult: CommandResult<TResponse>) => void) | (() => void);

/**
 * Delegate type for the onException callback.
 */
type OnException = (messages: string[], stackTrace: string) => void;

/**
 * Delegate type for the onUnauthorized callback.
 */
type OnUnauthorized = () => void;

/**
 * Delegate type for the onNotAvailable callback.
 */
type OnNotAvailable = () => void;

/**
 * Delegate type for the onValidationFailure callback.
 */
type OnValidationFailure = (validationResults: ValidationResult[]) => void;

export type { PublicFailureFeedback } from '../resultFeedback.js';

type ValidationResultData = {
    severity: number;
    message: string;
    members: string[];
    state: object;
    reason?: string;
    reasonDetail?: string;
    messageArguments?: ValidationMessageArguments;
    messageId?: unknown;
};

type ServerCommandResult = {
    correlationId: string;
    isSuccess: boolean;
    isAuthorized: boolean;
    isValid: boolean;
    hasExceptions: boolean;
    validationResults: ValidationResultData[];
    exceptionMessages: string[];
    exceptionStackTrace: string;
    authorizationFailureReason: string;
    isRetryable?: boolean;
    retryAfter?: unknown;
    errorCode?: string;
    feedback?: unknown;
    isMissingHandler?: boolean;

    /* eslint-disable @typescript-eslint/no-explicit-any */
    response: any;
    /* eslint-enable @typescript-eslint/no-explicit-any */
}

const failedResult: ServerCommandResult = {
    correlationId: Guid.empty.toString(),
    isSuccess: false,
    isAuthorized: true,
    isValid: false,
    hasExceptions: false,
    validationResults: [],
    exceptionMessages: [],
    exceptionStackTrace: '',
    authorizationFailureReason: '',
    response: null,
};

function readRetryAfter(value: unknown): TimeSpan | undefined {
    if (value instanceof TimeSpan) {
        return value;
    }
    if (typeof value === 'string') {
        try {
            return TimeSpan.parse(value);
        } catch {
            return undefined;
        }
    }
    return undefined;
}

/**
 * Represents the result from executing a {@link ICommand}.
 */
export class CommandResult<TResponse = object> implements ICommandResult<TResponse> {

    static empty: CommandResult = new CommandResult({
        correlationId: Guid.empty.toString(),
        isSuccess: true,
        isAuthorized: true,
        isValid: true,
        hasExceptions: false,
        validationResults: [],
        exceptionMessages: [],
        exceptionStackTrace: '',
        authorizationFailureReason: '',
        response: null
    }, Object, false);

    static failed = (exceptionMessages: string[], replyLanguage?: string): CommandResult => {
        return new CommandResult({
            ...failedResult,
            isValid: true,
            hasExceptions: true,
            exceptionMessages,
        }, Object, false, replyLanguage);
    };

    static validationFailed = (validationResults: ValidationResult[]): CommandResult => new CommandResult({
        ...failedResult,
        validationResults,
    }, Object, false);

    /** @inheritdoc */
    readonly correlationId: Guid;

    /** @inheritdoc */
    readonly isSuccess: boolean;

    /** @inheritdoc */
    readonly isAuthorized: boolean;

    /** @inheritdoc */
    readonly isValid: boolean;

    /** @inheritdoc */
    readonly hasExceptions: boolean;

    /** @inheritdoc */
    readonly validationResults: ValidationResult[];

    /** @inheritdoc */
    readonly exceptionMessages: string[];

    /** @inheritdoc */
    readonly exceptionStackTrace: string;

    /** @inheritdoc */
    readonly authorizationFailureReason: string;

    /** @inheritdoc */
    readonly isRetryable: boolean;

    /** @inheritdoc */
    readonly retryAfter?: TimeSpan;

    /** @inheritdoc */
    readonly errorCode?: string;

    /** @inheritdoc */
    readonly feedback?: PublicFailureFeedback;

    /** Whether no server handler was registered, so execution or validation did not run. */
    readonly isMissingHandler: boolean;

    /** @inheritdoc */
    readonly response?: TResponse;

    /**
     * Creates an instance of command result.
     * @param {*} result The JSON/any representation of the command result;
     * @param {Constructor} responseInstanceType The {@see Constructor} that represents the type of response, if any. Defaults to {@see Object}.
     * @param {boolean} isResponseTypeEnumerable Whether or not the response type is an enumerable or not.
     * @param replyLanguage The language selected for the reply, if known.
     */
    constructor(result: ServerCommandResult, responseInstanceType: Constructor = Object, isResponseTypeEnumerable: boolean, readonly replyLanguage?: string) {
        this.correlationId = Guid.parse(result.correlationId);
        this.isSuccess = result.isSuccess;
        this.isAuthorized = result.isAuthorized;
        this.isValid = result.isValid;
        this.hasExceptions = result.hasExceptions;
        this.validationResults = result.validationResults.map(failure => {
            const messageId = readMessageId(failure.messageId);
            return new ValidationResult(
                failure.severity, failure.message, failure.members, failure.state, failure.reason, failure.reasonDetail,
                messageId ? readMessageArguments(failure.messageArguments) : failure.messageArguments,
                replyLanguage ?? (failure instanceof ValidationResult ? failure.replyLanguage : undefined),
                messageId,
            );
        });
        this.exceptionMessages = result.exceptionMessages;
        this.exceptionStackTrace = result.exceptionStackTrace;
        this.authorizationFailureReason = result.authorizationFailureReason;
        // Older servers do not report retryable failures; none of their results are.
        this.isRetryable = result.isRetryable ?? false;
        // Older servers send no delay.
        this.retryAfter = this.isRetryable ? readRetryAfter(result.retryAfter) : undefined;
        this.errorCode = result.errorCode;
        this.feedback = readMappedFailureFeedback(result);

        // Older servers do not identify missing handlers.
        this.isMissingHandler = result.isMissingHandler ?? false;
        this.response = this.deserializeResponse(result, responseInstanceType, isResponseTypeEnumerable);
    }

    /**
     * Set up a callback for when the command was successful.
     * @param {OnSuccess} callback The callback to call when the command was successful.
     * @returns {CommandResult} The instance of the command result.
     */
    onSuccess(callback: OnSuccess): CommandResult<TResponse> {
        if (this.isSuccess) {
            callback(this.response as TResponse);
        }
        return this;
    }

    /**
     * Set up a callback for when the command failed.
     * @param {OnFailed} callback The callback to call when the command failed.
     * @returns {CommandResult} The instance of the command result.
     */
    onFailed(callback: OnFailed<TResponse>): CommandResult<TResponse> {
        if (!this.isSuccess) {
            callback(this);
        }
        return this;
    }

    /**
     * Set up a callback for when the command failed with an exception.
     * @param {OnException} callback The callback to call when the command had an exception.
     * @returns {CommandResult} The instance of the command result.
     */
    onException(callback: OnException): CommandResult<TResponse> {
        if (this.hasExceptions) {
            callback(this.exceptionMessages, this.exceptionStackTrace);
        }
        return this;
    }

    /**
     * Set up a callback for when the command was unauthorized.
     * @param {OnUnauthorized} callback The callback to call when the command was unauthorized.
     * @returns {CommandResult} The instance of the command result.
     */
    onUnauthorized(callback: OnUnauthorized): CommandResult<TResponse> {
        if (!this.isAuthorized) {
            callback();
        }
        return this;
    }

    /**
     * Gets whether the command was refused because its part of the application is not available to the caller.
     * This is not the same as being forbidden: the caller is not told whether it would have been allowed.
     */
    get isNotAvailable(): boolean {
        return isNotAvailable(this);
    }

    /**
     * Set up a callback for when the command was refused because its part of the application is not available.
     * @param {OnNotAvailable} callback The callback to call when the command was not available.
     * @returns {CommandResult} The instance of the command result.
     */
    onNotAvailable(callback: OnNotAvailable): CommandResult<TResponse> {
        if (this.isNotAvailable) {
            callback();
        }
        return this;
    }

    /**
     * Gets whether the command was refused because an operator has suspended its part of the application.
     * It is not the same as {@link isNotAvailable}: a suspended part comes back when the suspension is lifted.
     */
    get isSuspended(): boolean {
        return isSuspended(this);
    }

    /**
     * Set up a callback for when the command was refused because its part of the application is suspended.
     * @param {OnNotAvailable} callback The callback to call when the part was suspended.
     * @returns {CommandResult} The instance of the command result.
     */
    onSuspended(callback: OnNotAvailable): CommandResult<TResponse> {
        if (this.isSuspended) {
            callback();
        }
        return this;
    }

    /**
     * Set up a callback for when the command had validation errors.
     * @param {OnSuccess} callback The callback to call when the command was invalid.
     * @returns {CommandResult} The instance of the command result.
     */
    onValidationFailure(callback: OnValidationFailure): CommandResult<TResponse> {
        if (!this.isValid) {
            callback(this.validationResults);
        }
        return this;
    }

    private deserializeResponse(result: ServerCommandResult, responseInstanceType: Constructor, isResponseTypeEnumerable: boolean): TResponse | undefined {
        if (result.response === undefined || result.response === null) {
            return undefined;
        }
        const isPrimitive = responseInstanceType === String || responseInstanceType === Number || responseInstanceType === Boolean;
        if (isResponseTypeEnumerable) {
            return (Array.isArray(result.response)
                ? (isPrimitive
                    ? Array.from(result.response)
                    : JsonSerializer.deserializeArrayFromInstance(responseInstanceType, result.response))
                : []) as TResponse;
        }
        return (isPrimitive
            ? result.response
            : JsonSerializer.deserializeFromInstance(responseInstanceType, result.response)) as TResponse;
    }
}
