---
title: CommandResult
description: "Read a CommandResult: success, authorization, validation, exception details, and response values, and chain handlers per outcome."
---

Executing a Cratis Arc command returns a `CommandResult<TResponse>` with outcome flags, validation results, authorization details, exception information, and optional response data. Use `isSuccess` for the reported outcome, then inspect the other properties to choose the appropriate feedback.

## Structure

The `CommandResult` interface provides the following properties:

```typescript
interface ICommandResult<TResponse = object> {
    readonly correlationId: Guid;
    readonly isSuccess: boolean;
    readonly isAuthorized: boolean;
    readonly isValid: boolean;
    readonly hasExceptions: boolean;
    readonly validationResults: ValidationResult[];
    readonly exceptionMessages: string[];
    readonly authorizationFailureReason: string;
    readonly isRetryable?: boolean;
    readonly retryAfter?: TimeSpan;
    readonly errorCode?: string;
    readonly feedback?: PublicFailureFeedback;
    readonly isMissingHandler?: boolean;
    readonly replyLanguage?: string;
    readonly exceptionStackTrace: string;
    readonly response?: TResponse;
}
```

`authorizationFailureReason` carries the reason a command was not authorized when the server supplies one; it is empty otherwise.

`errorCode` is an optional stable public code supplied by C# [exception response mapping](../../../backend/csharp/exception-response-mapping.md). Older servers and unmapped failures omit it. For example:

```typescript
const result = await command.execute();
if (!result.isSuccess && result.errorCode === 'namespace_recovery_required') {
    // Show operator-recovery guidance rather than retrying the command.
}
```

`feedback` is optional catalog feedback (`messageId` and optional scalar `messageArguments`) that the server mapper deliberately supplied for a mapped failure; it is present only on a mapped exception failure that is not retryable. `isMissingHandler` is `true` when no server handler was registered, so execution or validation did not run, and is read as `false` from older servers. `replyLanguage` is the language of server-authored feedback, taken from `Content-Language` when known; see [localization](../localization.md).

A mapped failure remains a failure and does not automatically set `isRetryable` or retry a command. Mapped exception details remain redacted; use the code for client feedback, not `exceptionMessages`. Query results expose the same optional code, including observable query state, and a later result without a code clears it.

The `CommandResult` class also exposes `isNotAvailable` and `isSuspended`, both derived from `isAuthorized` and `authorizationFailureReason`, with matching `onNotAvailable` and `onSuspended` callbacks. See [isNotAvailable](#isnotavailable) and [availability](../../react/availability.md).

## Status Properties

Use the status properties to distinguish these outcomes:

### isSuccess

Reports the overall outcome. The TypeScript result copies this flag from the returned payload rather than calculating it from the other properties.

- `true`: The result reports success. For the C# command result, this means authorized, no validation results, and no exception messages.
- `false`: The result reports failure; inspect authorization, validation results, and exception information for the cause.

`validate()` and `validateClientSide()` also return command results. Success from either means that validation reported no blocking failure, not that the command handler executed.

**Use this when:**

- You want to know if the overall operation succeeded
- You need a single boolean check for success/failure
- You're implementing simple success/failure UI feedback

```typescript
const result = await command.execute();
if (result.isSuccess) {
    // Show success message
} else {
    // Handle failure (check other properties for details)
}
```

### isAuthorized

Indicates whether Arc's command pipeline authorized this command.

- `true`: The result reports no authorization failure. A client-validation short circuit can produce this without running server authorization; it is not an access grant.
- `false`: The generated command endpoint returned an authorization failure, typically HTTP 403. An upstream authentication challenge can return HTTP 401 before a `CommandResult` payload is produced.

**Use this when:**

- You need to distinguish authorization failures from other errors
- You want to show specific "access denied" messages
- You need to redirect users to login or show permission requests

```typescript
const result = await command.execute();
if (!result.isAuthorized) {
    // Show "Access Denied" message
    // Redirect to login or request permissions
}
```

### isValid

Reports validation status; it does not prove every rule ran. For example, an authorization failure or a client-side request failure can carry `isValid: true` without server validation completing.

- `true`: The result reports no validation failure. The C# command result uses this value when `validationResults` is empty.
- `false`: Inspect `validationResults` and each result's `reason`. The cause can be an authored rule, a malformed request, an unavailable dependency, or another framework-composed rejection.

**Use this when:**

- You need to display validation errors to users
- You want to highlight invalid form fields
- You're implementing client-side validation feedback

```typescript
const result = await command.execute();
if (!result.isValid) {
    // Display validation errors from result.validationResults
    result.validationResults.forEach((error) => {
        console.log(`${error.members.join('.')}: ${error.message}`);
    });
}
```

### hasExceptions

Reports exception information in the result, including failures composed by the client.

- `true`: The result carries an exception failure. A missing route (HTTP 404), a network error, or an unreadable response also produces this flag through the client's failure result; it does not necessarily mean the handler threw.
- `false`: The result reports no exception failure; validation or authorization can still have failed.

**Use this when:**

- You need to catch unexpected server errors
- You want to log errors for debugging
- You need to show generic error messages for system failures

```typescript
const result = await command.execute();
if (result.hasExceptions) {
    // Log exception details
    console.error('Exceptions:', result.exceptionMessages);
    console.error('Stack trace:', result.exceptionStackTrace);

    // Show user-friendly error message
    showErrorMessage('An unexpected error occurred. Please try again.');
}
```

### isRetryable

Reports a temporary failure: the same command can succeed when sent again later. The `CommandResult` class reads it from the payload and defaults it to `false` when the server omits it.

- `true`: The server could not complete the command for now, for example because an availability decision or a context value the command needs was unavailable. The C# host answers HTTP 503, and the result also carries exception messages. A retryable result is never a denial: `isAuthorized` stays `true`.
- `false`: The failure, if any, is not reported as temporary.

```typescript
const result = await command.execute();
if (result.isRetryable) {
    // Offer the user to try again, or retry with backoff
}
```

A retryable result can carry `retryAfter`, the server's minimum wait before resending
the same request. It is a `TimeSpan` and is absent when the server sends no delay (including
older servers). To schedule a retry, use your retry callback and a fallback delay in milliseconds:

```typescript
if (result.isRetryable) {
    setTimeout(retry, result.retryAfter?.totalMilliseconds ?? fallback);
}
```

### isNotAvailable

Reports that the command was refused because its part of the application is not available to the caller. It is `true` when `isAuthorized` is `false` and `authorizationFailureReason` is `NotAvailable`. This differs from a forbidden result: the caller is not told whether it would have been allowed. See [availability](../../react/availability.md).

```typescript
const result = await command.execute();
if (result.isNotAvailable) {
    // Hide or disable the part of the UI that sent the command
}
```

The same check is available as a function for any command or query result: `isNotAvailable(result)` from `@cratis/arc/availability`.

## Understanding the Relationship

These examples show common flag combinations, not proof that each pipeline stage ran. TypeScript copies the flags independently from the payload; it does not recompute them:

```typescript
// Scenario 1: Complete success
// isSuccess = true, isAuthorized = true, isValid = true, hasExceptions = false

// Scenario 2: Authorization failure
// isSuccess = false, isAuthorized = false, isValid = true, hasExceptions = false

// Scenario 3: Validation failure
// isSuccess = false, isAuthorized = true, isValid = false, hasExceptions = false

// Scenario 4: Exception occurred
// isSuccess = false, isAuthorized = true, isValid = true, hasExceptions = true

// Scenario 5: Multiple failures (validation + exception)
// isSuccess = false, isAuthorized = true, isValid = false, hasExceptions = true
```

**Key principle:** If `isSuccess` is `false`, check the other properties to determine **why** it failed.

## Accessing Data

### Response Data

When the command returns data, access it through the `response` property:

```typescript
interface CreateAccountResponse {
    accountId: string;
    accountNumber: string;
}

const result = await createAccountCommand.execute();
if (result.isSuccess && result.response) {
    const { accountId, accountNumber } = result.response;
    console.log(`Account created: ${accountNumber}`);
}
```

The response is typed according to the command's generic parameter, providing full type safety.

Generated proxies preserve collection responses. A C# command returning `IEnumerable<ProjectSummary>` generates `Command<IYourCommand, ProjectSummary[]>` and uses `ProjectSummary[]` as the response type in its React `useCommand` hook. Calling `execute()` returns `CommandResult<ProjectSummary[]>`, so you can iterate or map `result.response` after checking that it is present, without casting it. An `IEnumerable<object>` response becomes `Record<string, unknown>[]`; a scalar `ProjectSummary` response remains `ProjectSummary`. Commands without response data omit the response generic and retain the default `object` type.

### Validation Results

Access detailed validation errors through the `validationResults` array:

```typescript
const result = await command.execute();
if (!result.isValid) {
    result.validationResults.forEach((error) => {
        console.log(`Severity: ${error.severity}`);
        console.log(`Message: ${error.message}`);
        console.log(`Members: ${error.members.join('.')}`);
        console.log(`State: ${JSON.stringify(error.state)}`);
        console.log(`Reason: ${error.reason}`);
    });
}
```

Each `ValidationResult` contains:

- `severity`: The severity level of the validation error
- `message`: A developer-facing message. Authored `rule` messages may be shown to a user; client-generated `rule` / `Required` messages should be mapped to your own copy
- `members`: Array of property names that failed validation
- `state`: Additional context, set by whoever authored the rule (FluentValidation's `WithState`)
- `reason`: What composed the result — see below
- `reasonDetail`: Which specific thing within `reason` produced the result — the violated constraint for `constraintViolation`, or `ReadChanged` / `ReadIncomplete` for read-protection `concurrencyViolation` results. `undefined` when the reason carries no finer identity

### Telling one kind of rejection from another

A rejection your own rules produced and one the framework composed on your behalf arrive in the same array, in the same shape. `reason` is what separates them, so you never have to match the message text:

| `reason`                | What happened                                                                 | What to do                                             |
| ----------------------- | ----------------------------------------------------------------------------- | ------------------------------------------------------ |
| `rule`                  | A rule you authored rejected the input. The default.                          | Show `message` — it is your copy                       |
| `concurrencyViolation`  | Optional Chronicle integration: the event source moved on                     | Re-read and offer a deliberate retry                   |
| `constraintViolation`   | Optional Chronicle integration: an event-store constraint rejected the append | Map the constraint name to your own copy               |
| `validatorFailed`       | A validator threw; nothing the author wrote survives                          | Show your own generic copy, and check the server log   |
| `dependencyUnavailable` | A dependency needed to evaluate the command was unavailable                   | Do not imply the input passed or failed its rules      |
| `malformedRequest`      | The request body or a bound value could not be read; C# supplies a normalized member when available | Correct the request; rules were not reached. Ordinary parser details stay private; explicit-offset refusals have a showable message. |
| `frameworkFailure`      | The framework could not fulfill a command contract or complete its effects    | Use your own copy; this framework-composed message is not meant for end users |

For missing required command properties, the client returns `reason: 'rule'` and `reasonDetail: 'Required'` without contacting the server. Import `ValidationResultReasonDetail` from `@cratis/arc/validation` and match `ValidationResultReasonDetail.Required` alongside `ValidationResultReason.Rule` rather than matching the message. Unlike authored rule messages, this message is framework-authored English. See [Validation Results](../validation/results.md).

### Optional Chronicle rejection handling

The next two fragments apply only when using the [Chronicle command integration](../../../backend/csharp/chronicle/commands/index.md). Standalone Arc has no event-store dependency. Commands can call ordinary services and return DTOs or `Guid` responses without any event-sourcing semantics. `reloadCurrentState`, `offerResubmit`, and `setFieldError` below represent application-owned actions, not Arc APIs.

```typescript
import { ValidationResultReason } from '@cratis/arc/validation';

const result = await command.execute();

const conflict = result.validationResults.find(
    (_) => _.reason === ValidationResultReason.ConcurrencyViolation,
);

if (conflict) {
    if (conflict.reasonDetail === 'ReadChanged' || conflict.reasonDetail === 'ReadIncomplete') {
        // Keep the user's input. Nothing from this command was written.
        await reloadCurrentState();
        return offerResubmit();
    }

    // Other concurrency violations also need fresh state and a deliberate retry.
    await reloadCurrentState();
    return offerResubmit();
}
```

`ReadChanged` is retryable: a matching event arrived after the decision read. `ReadIncomplete` is also retryable: the read could not finish after the fold's retries. Keep the draft, re-read, and let the user review fresh state before resubmitting; do not clear the form or label the input invalid. Arc and Chronicle do not re-run the command. A `ReadChanged` result's `state` includes only `{ readModel }`. Neither its message nor its state exposes resolved keys, conflicting event type identifiers, event type names or sequence numbers: authorization to execute the command does not grant access to those reads or events. There is no TypeScript constant for these detail strings.

### Telling one constraint from another

`reason` says a constraint on the event store rejected the append; `reasonDetail` says **which** one. Two uniqueness constraints on the same command produce the same `reason`, so branching on it alone cannot pick the copy that belongs to each — and the message is developer text you should not be matching on either. Branch on the constraint name:

```typescript
const result = await command.execute();

const rejectedBy = (constraint: string) =>
    result.validationResults.some(
        (_) =>
            _.reason === ValidationResultReason.ConstraintViolation &&
            _.reasonDetail === constraint,
    );

if (rejectedBy('UniqueOrganizationNumber')) {
    return setFieldError(
        'organizationNumber',
        'That organization number is already registered.',
    );
}
```

The value is the constraint's own name as Chronicle reports it on the violation — the same name a backend spec asserts with `ShouldHaveConstraintViolationFor`.

:::note[Treat reason values as extensible]
`reason` is an open set, not an enum — Arc, Chronicle and your own code can all mint values. Accept unfamiliar values without an exhaustive enum assumption. Decide explicitly whether your application recognizes their messages as safe user-facing copy; otherwise use a generic fallback.

Authored `rule` messages are yours to show. The client's `rule` / `Required` results and other reasons are Cratis-authored developer text: it is in English, it is not localized, and it describes framework state rather than the user's situation. Map those to your own copy.
:::

### Exception Details

Access exception information when `hasExceptions` is `true`:

```typescript
const result = await command.execute();
if (result.hasExceptions) {
    // Array of exception messages
    result.exceptionMessages.forEach((msg) => {
        console.error('Exception:', msg);
    });

    // Stack trace, when the server exposes exception detail
    console.error('Stack trace:', result.exceptionStackTrace);
}
```

For model-bound and controller-based commands, exception detail is exposed only when `ArcOptions.ExposeExceptionDetails` is `true`, which is the default in Development only. Elsewhere the server replaces the messages with a generic message, leaves `exceptionStackTrace` empty, and logs the full detail server-side; use `correlationId` to find it in the logs. See the [command result envelope](../../../http-contract.md#command-result-envelope).

## Chaining Callbacks

`CommandResult` supports a fluent API for handling different outcomes:

```typescript
const result = await command.execute();

result
    .onSuccess((response) => {
        console.log('Success!', response);
    })
    .onFailed((commandResult) => {
        console.log('Failed:', commandResult);
    })
    .onUnauthorized(() => {
        console.log('Not authorized');
    })
    .onNotAvailable(() => {
        console.log('Not available to this caller');
    })
    .onValidationFailure((validationResults) => {
        console.log('Validation errors:', validationResults);
    })
    .onException((messages, stackTrace) => {
        console.error('Exception:', messages, stackTrace);
    });
```

Each callback method checks its corresponding flag immediately and returns the `CommandResult` instance. These are independent checks, not an exclusive choice: a failed result can invoke `onFailed` as well as one or more specific failure callbacks.

## Best Practices

### 1. Check isSuccess First

Always start by checking `isSuccess` for the overall outcome:

```typescript
const result = await command.execute();
if (result.isSuccess) {
    // Handle success
} else {
    // Check specific failure reasons
    if (!result.isAuthorized) {
        /* ... */
    }
    if (!result.isValid) {
        /* ... */
    }
    if (result.hasExceptions) {
        /* ... */
    }
}
```

### 2. Provide Specific Error Messages

Use the specific status properties to give users meaningful feedback:

```typescript
const result = await command.execute();
if (!result.isSuccess) {
    if (!result.isAuthorized) {
        showMessage('You do not have permission to perform this action.');
    } else if (!result.isValid) {
        showValidationErrors(result.validationResults);
    } else if (result.hasExceptions) {
        showMessage('An unexpected error occurred. Please contact support.');
    }
}
```

### 3. Log Exceptions for Debugging

Always log exception details when `hasExceptions` is `true`:

```typescript
if (result.hasExceptions) {
    logger.error('Command execution failed', {
        messages: result.exceptionMessages,
        stackTrace: result.exceptionStackTrace,
        correlationId: result.correlationId,
    });
}
```

### 4. Use Correlation ID for Tracking

The `correlationId` helps track command executions across the system:

```typescript
console.log(`Command executed with correlation ID: ${result.correlationId}`);
```

This is especially useful for debugging and support scenarios.

## Related Topics

- [Commands](./index.md) - Core command concepts and usage
- [React Commands](../../react/commands/index.mdx) - Using commands in React components
- [Validation](../../../backend/csharp/commands/validation.md) - Understanding validation rules
