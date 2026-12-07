// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import type { PublicFailureFeedback } from '../resultFeedback.js';
import { ValidationResult } from '../validation/ValidationResult.js';
import { PagingInfo } from './PagingInfo.js';
import { ChangeSet } from './ChangeSet.js';

/**
 * Defines the result from executing a query.
 */
export interface IQueryResult<TDataType> {
    /**
     * Gets the data result from the query.
     */
    readonly data: TDataType;

    /**
     * Gets the paging information.
     */
    readonly paging: PagingInfo;

    /**
     * Gets whether or not the query executed successfully.
     */
    readonly isSuccess: boolean;

    /**
     * Gets whether the query has produced a result.
     * A false value is a transient observable-query state, not a failure.
     *
     * Optional for source compatibility with older servers and third-party structural results that
     * predate readiness. Arc normalizes transport results that omit it to true, while SDK-produced
     * result classes always expose a concrete boolean.
     */
    readonly isReady?: boolean;

    /**
     * Gets a hint for a plain HTTP caller when the observable query is not ready, naming the query-string
     * key that waits for the first result. Only present on a not-ready response.
     */
    readonly notReadyHint?: string;

    /**
     * Gets whether or not the query was authorized to execute.
     */
    readonly isAuthorized: boolean;

    /**
     * Gets the reason for authorization failure, if any. {@link NotAvailable} means the part of the application
     * is not available to the caller, which is not the same as being forbidden.
     */
    readonly authorizationFailureReason?: string;

    /**
     * Gets whether the failure is temporary and the same query can succeed when retried. It is never a denial.
     * Servers that do not report it are read as false.
     */
    readonly isRetryable?: boolean;

    /** Gets the stable public failure code, if the server mapped the exception. */
    readonly errorCode?: string;

    /** Gets the optional catalog feedback explicitly supplied for the mapped failure. */
    readonly feedback?: PublicFailureFeedback;

    /**
     * Gets whether or not the query is valid.
     */
    readonly isValid: boolean;

    /**
     * Gets whether or not there are any exceptions that occurred.
     */
    readonly hasExceptions: boolean;

    /**
     * Gets any validation errors. If this collection is empty, there are errors.
     */
    readonly validationResults: ValidationResult[];

    /**
     * Gets any exception messages that might have occurred.
     */
    readonly exceptionMessages: string[];

    /**
     * Gets the stack trace if there was an exception.
     */
    readonly exceptionStackTrace: string;

    /**
     * Gets the optional change set describing what changed since the previous update.
     * When present (server-side delta mode), clients apply the delta to local state instead
     * of replacing the full dataset.
     */
    readonly changeSet?: ChangeSet<unknown>;

    /**
     * Gets whether or not the query has data.
     */
    readonly hasData: boolean;
}
