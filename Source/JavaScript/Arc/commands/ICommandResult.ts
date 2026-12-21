// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { Guid, TimeSpan } from '@cratis/fundamentals';
import type { PublicFailureFeedback } from '../resultFeedback.js';
import { ValidationResult } from '../validation/ValidationResult.js';

/**
 * Defines the result from executing commands.
 */
 export interface ICommandResult<TResponse = object> {
    /**
     * Gets the correlation identifier associated with the executed command.
     */
     readonly correlationId: Guid;

     /**
      * Gets whether or not the command executed successfully.
      */
     readonly isSuccess: boolean;

     /**
      * Gets whether or not the command was authorized to execute.
      */
     readonly isAuthorized: boolean;

     /**
      * Gets whether or not the command is valid.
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
      * Gets the reason for authorization failure, if any.
      */
     readonly authorizationFailureReason: string;

     /**
      * Gets whether the failure is temporary and the same command can succeed when retried. It is never a denial.
      * Servers that do not report it are read as false.
      */
     readonly isRetryable?: boolean;

     /**
      * Gets the server's hint for the minimum wait before retrying the same request.
      * Only present on retryable results with a delay; older servers omit it.
      */
     readonly retryAfter?: TimeSpan;

     /** Gets the stable public failure code, if the server mapped the exception. */
     readonly errorCode?: string;

     /** Gets the optional catalog feedback explicitly supplied for the mapped failure. */
     readonly feedback?: PublicFailureFeedback;

    /** Gets whether the command has no registered server handler. Servers that do not report it are read as false. */
    readonly isMissingHandler?: boolean;

    /** Language of server-authored feedback, when known. */
    readonly replyLanguage?: string;

     /**
      * Gets the stack trace if there was an exception.
      */
     readonly exceptionStackTrace: string;

    /**
     * Gets the response from the command, if any.
     */
     readonly response?: TResponse;
}
