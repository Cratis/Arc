// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { CommandFormFields, CommandFormFieldWrapper } from './CommandFormFields.js';
import {
    CommandFormContext,
    useCommandFormContext,
    type BeforeExecuteCallback,
    type CommandFormContextValue,
    type CommandFormHandle,
    type CommandFormState,
    type FieldValidationInfo,
} from './CommandFormContext.js';
import type { Constructor } from '@cratis/fundamentals';
import { useCommand, type SetCommandValues } from '../useCommand.js';
import { CommandResult, type ICommandResult } from '@cratis/arc/commands';
import type { Command } from '@cratis/arc/commands';
import { formatMappedFailureFeedback } from '@cratis/arc/localization/catalog';
import { ValidationResult, ValidationResultSeverity } from '@cratis/arc/validation';
import type { IObservableQueryFor, IQueryFor } from '@cratis/arc/queries';
import React, { useMemo, useState, useCallback, useImperativeHandle } from 'react';
import { useSilentValidation } from './useSilentValidation.js';
import { useCommandFormValidationState } from './useCommandFormValidationState.js';
import { useInitialValueSync } from './useInitialValueSync.js';
import { useCommandFormFieldRegistry } from './useCommandFormFieldRegistry.js';
import { useCommandFormPopulation } from './useCommandFormPopulation.js';
import { renderCommandFormDescendants } from './renderCommandFormDescendants.js';
import { CommandFormFieldRegistrationContext } from './CommandFormFieldRegistrationContext.js';
import { CommandFormNativeResultContext } from './CommandFormNativeResultContext.js';
import { useIdentity } from '../../identity/index.js';
import { useCommandFeedbackFormatter } from '../useCommandFeedbackFormatter.js';
import { FeedbackAnnouncement } from '../FeedbackAnnouncement.js';
import { useLocale } from '../../localization/useLocale.js';
import { markAsCommandFormColumn } from './commandFormMarkers.js';
import { useCommandPopulationQuery } from './usePopulateFromQuery.js';
import { withoutUndefinedValues } from './withoutUndefinedValues.js';
import type { CommandFormSettings } from './CommandFormSettings.js';
import { useCommandFormDefaults } from './CommandFormDefaults.js';
import { ValidationSummary } from './ValidationSummary.js';
import { fieldFeedback, summaryFeedback, validationDisplay } from './commandFormFeedback.js';

// Re-export for backwards compatibility
export { useCommandFormContext } from './CommandFormContext.js';

export interface CommandFormProps<TCommand extends object, TResponse = object> extends CommandFormSettings {
    command: Constructor<TCommand>;

    /**
     * The synchronous baseline the form starts from, and what change tracking measures against.
     *
     * This is a *seed*: it supplies values, it does not clear them. A key holding `undefined`
     * supplies nothing, so whatever {@link CommandFormProps.currentValues} resolved - or the command
     * class's own default - stays in place. That matters because these values are usually written
     * out by the caller as a fixed object literal, where a property that has no value yet reads as
     * `undefined` on every render, including the ones after an asynchronous lookup has answered.
     * A field's `currentValue` prop is the same layer and follows the same rule.
     *
     * Reach for {@link CommandFormProps.currentValues} to clear a property, or to supply one whose
     * value arrives late.
     */
    initialValues?: Partial<TCommand>;

    /**
     * The reactive overlay for values owned elsewhere - typically a query that answers after the
     * form has already rendered. Every change to it is written to the command.
     *
     * Unlike {@link CommandFormProps.initialValues} this layer carries presence semantics: a key it
     * holds is written whatever it holds, so both `null` and an explicitly present `undefined`
     * clear the property. Only a key that is absent altogether is left alone.
     */
    currentValues?: Partial<TCommand> | undefined;

    /**
     * A single-instance query whose result seeds the form's initial values once it resolves, matched
     * onto the command's properties by name - override per field with a {@link BaseCommandFormFieldProps.initialValue}
     * accessor, or opt a field out entirely with {@link BaseCommandFormFieldProps.noInitialValue}.
     *
     * This feeds the same baseline {@link CommandFormProps.initialValues} does - via the command's
     * change tracking - so a field an editor has not touched yet reports no change, and validation
     * only reruns once the resolved data actually differs from what was seeded before. Optional: omit
     * it when initial values come from {@link CommandFormProps.initialValues}/{@link CommandFormProps.currentValues}
     * instead. Must be a single-instance (non-enumerable) query - a query returning multiple instances
     * throws. For an observable query, use {@link CommandFormProps.populateFromObservableQuery} instead.
     */
    populateFromQuery?: Constructor<IQueryFor<Partial<TCommand>>>;

    /** The observable-query counterpart to {@link CommandFormProps.populateFromQuery}. */
    populateFromObservableQuery?: Constructor<IObservableQueryFor<Partial<TCommand>>>;

    /**
     * Arguments for {@link CommandFormProps.populateFromQuery}/{@link CommandFormProps.populateFromObservableQuery},
     * when either needs them.
     */
    populateFromQueryArgs?: object;

    onFieldValidate?: (
        command: TCommand,
        fieldName: string,
        oldValue: unknown,
        newValue: unknown,
    ) => string | undefined;
    onFieldChange?: (
        command: TCommand,
        fieldName: string,
        oldValue: unknown,
        newValue: unknown,
        validationInfo?: FieldValidationInfo,
    ) => void;
    onBeforeExecute?: BeforeExecuteCallback<TCommand>;
    onSuccess?: (response: TResponse) => void;
    onFailed?: (commandResult: ICommandResult<TResponse>) => void;
    onException?: (messages: string[], stackTrace: string) => void;
    onUnauthorized?: () => void;
    onValidationFailure?: (validationResults: ValidationResult[]) => void;
    /**
     * Receives the imperative handle for the form, letting a parent outside the form execute it and
     * read its state. Named rather than taken through `forwardRef`, because forwarding erases the
     * generic arguments and callers write `<CommandForm<TCommand, TResponse> ... />`.
     *
     * The handle object is created once for the lifetime of the form, so it never changes identity.
     * React still re-attaches whenever the ref itself changes identity, though - so a *stable* ref
     * (an object ref, or a callback wrapped in `useCallback` with no dependencies) attaches once on
     * mount and detaches once on unmount however often the parent re-renders, while an inline
     * `ref={h => ...}` is a new function every render and re-attaches every render. Prefer a stable
     * ref; an inline one still works but does redundant attach/detach.
     *
     * Its state members are getters over live values and are therefore never stale - but reading
     * them does not re-render the parent. Use {@link CommandFormProps.onStateChange} for that.
     */
    formRef?: React.Ref<CommandFormHandle>;

    /**
     * Called whenever the form's execution, validity or authorization state changes - the reactive
     * counterpart to {@link CommandFormProps.formRef}. An inline arrow function is safe here: the
     * callback is read through a ref, so re-creating it on every render does not re-fire it.
     */
    onStateChange?: (state: CommandFormState) => void;
    children?: React.ReactNode;
}

// Hook to get just the command instance for easier access
export const useCommandInstance = <TCommand = unknown,>() => {
    const { commandInstance } = useCommandFormContext<TCommand>();
    return commandInstance as TCommand;
};

// Hook to get setCommandResult for easier access
export const useSetCommandResult = () => {
    const { setCommandResult } = useCommandFormContext();
    return setCommandResult;
};

const getOrderedCommandFormChildren = (
    children?: React.ReactNode,
    keyPrefix = '',
): Array<{
    type: 'other';
    content: React.ReactNode;
    index: number;
    key: string;
}> =>
    React.Children.toArray(children).flatMap((child, index) => {
        const childKey =
            React.isValidElement(child) && child.key !== null
                ? String(child.key)
                : String(index);
        const key = `${keyPrefix}${childKey}`;
        if (React.isValidElement(child) && child.type === React.Fragment) {
            return getOrderedCommandFormChildren(
                (child.props as { children?: React.ReactNode }).children,
                `${key}/`,
            );
        }
        return [{ type: 'other' as const, content: child, index, key }];
    });

const hasCustomFieldErrors = (errors: Record<string, string>) =>
    Object.values(errors).some(Boolean);

const createCustomValidationResult = (errors: Record<string, string>) => {
    const results = Object.entries(errors)
        .filter(([, message]) => !!message)
        .map(([member, message]) => new ValidationResult(
            ValidationResultSeverity.Error, message, [member], undefined,
        ));
    return results.length > 0 ? CommandResult.validationFailed(results) : undefined;
};

const CommandFormComponent = <TCommand extends object = object, TResponse = object>(
    props: CommandFormProps<TCommand, TResponse>,
) => {
    const orderedChildren = useMemo(
        () => getOrderedCommandFormChildren(props.children),
        [props.children],
    );

    // Resolve a population source independently of field registration. A query result may already be
    // warm when a conditional field first mounts, so newly registered metadata is evaluated against
    // the latest source rather than treating source arrival as the only population trigger.
    const population = useCommandPopulationQuery(props.populateFromQuery, props.populateFromObservableQuery, props.populateFromQueryArgs);
    const locale = useLocale();
    const populationCommand = React.useRef<Command>(undefined);
    const populatedSource = useCommandFormPopulation(population, locale?.locale, props, populationCommand.current?.hasChanges ?? false);

    const { fieldRegistration, registeredFields, registeredFieldNames, initialValuesFromFields, populatedValues } =
        useCommandFormFieldRegistry<TCommand>(populatedSource);

    // Extract matching properties from currentValues
    const valuesFromCurrentValues = useMemo(() => {
        const currentValues = props.currentValues;
        if (!currentValues) return {};

        const tempCommand = new props.command() as Command;
        const commandProperties = tempCommand.propertyDescriptors.map(
            (propertyDescriptor) => propertyDescriptor.name,
        );
        const extracted: Partial<TCommand> = {};

        commandProperties.forEach((propertyName: string) => {
            if (Object.hasOwn(currentValues, propertyName)) {
                (extracted as Record<string, unknown>)[propertyName] = (
                    currentValues as Record<string, unknown>
                )[propertyName];
            }
        });

        return extracted;
    }, [props.currentValues, props.command]);

    // Merge initialValues prop with values extracted from field currentValue props, currentValues and
    // a populate query's result. The seed layers skip undefined, the reactive ones do not - see
    // CommandFormProps. A field's currentValue is skipped where it is extracted (nothing to seed), and
    // props.initialValues here, so neither of them spreads an undefined over a value currentValues or
    // a populate query has already resolved.
    const mergedInitialValues = useMemo(
        () => ({
            ...valuesFromCurrentValues,
            ...populatedValues,
            ...initialValuesFromFields,
            ...withoutUndefinedValues(props.initialValues),
        }),
        [
            valuesFromCurrentValues,
            populatedValues,
            initialValuesFromFields,
            props.initialValues,
        ],
    );

    // useCommand returns [instance, setter, clearer] for the typed command. Provide generics so commandInstance is TCommand.
    // SAFETY: TCommand is the same constructor type supplied to useCommand; its generic constraint cannot express that relationship.
    const useCommandResult = useCommand(
        props.command as unknown as Constructor<Command<Partial<TCommand>, object>>,
        mergedInitialValues,
    );
    // SAFETY: useCommand constructs the command from props.command, whose instance type is TCommand.
    const commandInstance = useCommandResult[0] as unknown as TCommand;
    React.useLayoutEffect(() => {
        populationCommand.current = commandInstance as unknown as Command;
    }, [commandInstance]);
    const setCommandValuesInternal = useCommandResult[1] as SetCommandValues<TCommand>;
    const [commandVersion, setCommandVersion] = useState(0);
    const {
        validation,
        invalidate: invalidateValidation,
        schedule: scheduleServerValidation,
        tracker: validationTracker,
    } = useCommandFormValidationState(commandInstance, props.autoServerValidate);
    const setCommandValues = useCallback(
        (values: TCommand) => {
            setCommandValuesInternal(values);
            invalidateValidation();
            setCommandVersion((version) => version + 1);
        },
        [setCommandValuesInternal, invalidateValidation],
    );
    const setCommandInitialValues = useCallback(
        (values: Partial<TCommand>) => {
            // SAFETY: Arc-generated command types extend Command even though CommandForm's public generic accepts object.
            (commandInstance as unknown as Command).setInitialValues(values as object);
            invalidateValidation();
            setCommandVersion((version) => version + 1);
        },
        [commandInstance, invalidateValidation],
    );
    const [nativeCommandResult, setNativeCommandResult] = useState<
        ICommandResult<unknown> | undefined
    >(undefined);
    const [customValidationResult, setCustomValidationResult] = useState<CommandResult>();
    // A blocked attempt is the public result, without overwriting native feedback. Editing its
    // errors updates that failure; clearing the last one restores the retained native result.
    const commandResult = customValidationResult ?? nativeCommandResult;
    const nativeResultContext = useMemo(() => ({ result: nativeCommandResult }), [nativeCommandResult]);
    const setCommandResult = useCallback((result: ICommandResult<unknown>) => {
        setNativeCommandResult(result);
        setCustomValidationResult(undefined);
    }, []);
    const [customFieldErrors, setCustomFieldErrors] = useState<Record<string, string>>(
        {},
    );

    // Write through before scheduling a render: a field can reject input and execute through a
    // previously captured context/handle in the same event. Empty messages mean no error, matching
    // getFieldError's display policy. Keep these results separate from native validation so clearing
    // a custom error cannot leave a stale copy in the native result or silent validity state.
    const customFieldErrorsRef = React.useRef(customFieldErrors);
    const getCustomValidationResult = useCallback(
        () => createCustomValidationResult(customFieldErrorsRef.current), [],
    );

    // Executions are counted, not flagged. Nothing stops a form from being submitted again while the
    // previous submission is still in flight - a second click, a submit button and a keyboard submit
    // racing - and a flag would be cleared by whichever execution settles first, reporting the form as
    // idle while the other is still running. The count goes 0 -> 1 -> 2 -> 1 -> 0 instead, so the form
    // keeps reporting executing until the last one settles. The ref is the source of truth, mirrored
    // into state so that the render path reacts to it.
    const executionCountRef = React.useRef(0);
    const [executionCount, setExecutionCount] = useState(0);
    const isExecuting = executionCount > 0;
    const lastServerValidateVersion = React.useRef<number>(-1);
    const serverValidateThrottleTimer = React.useRef<NodeJS.Timeout | null>(null);

    const {
        silentValidationResult,
        beginSilentValidation,
        applySilentValidationResult,
        validateSilently,
    } = useSilentValidation(
        commandInstance,
        props.autoServerValidate,
        setCommandResult,
        validationTracker,
    );

    useInitialValueSync<TCommand>({
        mergedInitialValues,
        populatedValues,
        initialValuesFromFields,
        valuesFromCurrentValues,
        validateOnInit: props.validateOnInit,
        setCommandValues,
        setCommandInitialValues,
        validateSilently,
    });

    // Custom errors independently veto validity; an in-flight native validation cannot clear them.
    // Default to false until the first silent validation completes.
    const isCommandValid = silentValidationResult?.isValid ?? false;
    const isValid = isCommandValid && !hasCustomFieldErrors(customFieldErrors);

    // isAuthorized checks if the current user has at least one of the roles required by the command.
    // If the command has no roles defined, all users are considered authorized.
    const identity = useIdentity();
    // SAFETY: Arc-generated command instances expose Command authorization metadata.
    const commandRoles = (commandInstance as unknown as Command).roles ?? [];
    const isAuthorized =
        commandRoles.length === 0 || commandRoles.some((role) => identity.isInRole(role));

    // Auto server validate when all client validations pass
    React.useEffect(() => {
        if (!props.autoServerValidate) {
            return;
        }

        // Clear any pending throttle timer
        if (serverValidateThrottleTimer.current) {
            clearTimeout(serverValidateThrottleTimer.current);
            serverValidateThrottleTimer.current = null;
        }

        // Only call server validate if silent validation has run and all fields are valid
        const allFieldsValid = silentValidationResult !== undefined && isValid;

        // Check if we've already validated this command version
        const alreadyValidatedThisVersion =
            lastServerValidateVersion.current === commandVersion;

        // Must have all fields valid and not already validated this version
        if (
            allFieldsValid &&
            !alreadyValidatedThisVersion &&
            commandInstance &&
            typeof (commandInstance as Record<string, unknown>).validate === 'function'
        ) {
            const performValidation = () => {
                lastServerValidateVersion.current = commandVersion;
                scheduleServerValidation(false);
                const issue = beginSilentValidation('server');
                void (async () => {
                    try {
                        const validationResult = await (
                            (commandInstance as Record<string, unknown>)
                                .validate as () => Promise<ICommandResult<unknown>>
                        )();
                        if (validationResult) {
                            // This is the only server round trip a typing burst makes, so its verdict has to
                            // reach isValid too. The per-keystroke validation in CommandFormFields is
                            // client-side only; without this, a rule the client cannot express - a uniqueness
                            // check, anything reading a read model - would leave the form reading as valid
                            // right up until submit failed. It is also the slowest run there is, so it is the
                            // one most likely to be overtaken - hence the token.
                            if (!applySilentValidationResult(validationResult, issue))
                                return;
                            setCommandResult(validationResult);
                        }
                    } catch (error) {
                        // Silently handle validation errors - they'll be in the result
                        validationTracker.fail(issue);
                        console.error('Server validation error:', error);
                    }
                })();
            };

            // Apply throttle if specified
            const throttleMs = props.autoServerValidateThrottle ?? 500;
            if (throttleMs > 0) {
                scheduleServerValidation(true);
                serverValidateThrottleTimer.current = setTimeout(
                    performValidation,
                    throttleMs,
                );
            } else {
                performValidation();
            }
        }

        return () => {
            if (serverValidateThrottleTimer.current) {
                clearTimeout(serverValidateThrottleTimer.current);
                serverValidateThrottleTimer.current = null;
                scheduleServerValidation(false);
            }
        };
    }, [
        props.autoServerValidate,
        props.autoServerValidateThrottle,
        commandInstance,
        commandVersion,
        isValid,
        silentValidationResult,
        beginSilentValidation,
        applySilentValidationResult,
        setCommandResult,
        scheduleServerValidation,
        validationTracker,
    ]);

    const setCustomFieldError = useCallback(
        (fieldName: string, error: string | undefined) => {
            // Computed insertion creates an own property even for '__proto__'. Assignment to a
            // plain object's inherited setter would silently lose that field's string message.
            const errors = { ...customFieldErrorsRef.current, [fieldName]: error ?? '' };
            if (!error) delete errors[fieldName];
            customFieldErrorsRef.current = errors;
            setCustomFieldErrors(errors);
            setCustomValidationResult((previous) => previous ? createCustomValidationResult(errors) : undefined);
        },
        [],
    );

    const formatter = useCommandFeedbackFormatter(props.validationDescriptors);
    const formatForDisplay = validationDisplay(formatter, locale !== undefined, props.formatValidationResult);
    const getFieldFeedback = fieldFeedback(registeredFields, () => customFieldErrorsRef.current, nativeCommandResult, formatForDisplay);

    // The custom-error step of an execution on its own. handleExecute runs it before and after the
    // transformation; a wrapper that owns its submission calls it through the handle or the context.
    const validateCustomFieldErrors = useCallback((): ICommandResult<unknown> | undefined => {
        const result = getCustomValidationResult();
        if (!result) return undefined;
        // Publish the same result returned to the caller and callbacks, but keep native field
        // feedback and silent validity separate so clearing custom errors cannot erase them.
        setCustomValidationResult(result);
        // A local validation failure has no response, just like Command's native validation gate.
        props.onFailed?.(result as ICommandResult<TResponse>);
        props.onValidationFailure?.(result.validationResults);
        return result;
    }, [props, getCustomValidationResult]);

    const handleExecute = useCallback(async (): Promise<ICommandResult<unknown>> => {
        const customFailure = validateCustomFieldErrors();
        if (customFailure) return customFailure;

        let finalValues = commandInstance;

        // Apply onBeforeExecute transformation if provided
        if (props.onBeforeExecute) {
            finalValues = props.onBeforeExecute(commandInstance);
            setCommandValues(finalValues);
        }

        // A transformation can synchronously set custom errors too. Re-read before execution;
        // never retry automatically if a failure callback subsequently clears the error.
        const failureAfterTransformation = validateCustomFieldErrors();
        if (failureAfterTransformation) return failureAfterTransformation;

        // Execute the command
        // SAFETY: Arc-generated command instances extend Command; the runtime guard preserves compatibility with plain objects.
        const executableCommand = finalValues as unknown as Command;
        if (typeof executableCommand.execute === 'function') {
            // Counted strictly inside this guard, so the throw below can never leak a count that is
            // never given back. The decrement is in a finally rather than a catch, so a rejection
            // restores the count and still propagates unchanged.
            executionCountRef.current += 1;
            setExecutionCount(executionCountRef.current);
            try {
                // SAFETY: The guarded execute method is the Command operation that returns ICommandResult<TResponse>.
                const result = (await executableCommand.execute()) as ICommandResult<TResponse>;
                setCommandResult(result);

                // Invoke callbacks based on result state
                if (result.isSuccess && props.onSuccess) {
                    props.onSuccess(result.response as TResponse);
                }
                if (!result.isSuccess && props.onFailed) {
                    props.onFailed(result);
                }
                if (result.hasExceptions && props.onException) {
                    props.onException(
                        result.exceptionMessages,
                        result.exceptionStackTrace,
                    );
                }
                if (!result.isAuthorized && props.onUnauthorized) {
                    props.onUnauthorized();
                }
                if (!result.isValid && props.onValidationFailure) {
                    props.onValidationFailure(result.validationResults);
                }

                return result;
            } finally {
                executionCountRef.current -= 1;
                setExecutionCount(executionCountRef.current);
            }
        }

        throw new Error('Command instance does not have an execute method');
    }, [commandInstance, props, setCommandValues, setCommandResult, validateCustomFieldErrors]);

    // handleExecute is re-created on every render - its dependencies include props, and CommandForm
    // renders <CommandFormComponent {...props} />, so props is a fresh object each time. That cannot be
    // stabilized, because parents legitimately pass inline arrow callbacks. So the handle below does not
    // depend on it: everything it needs is parked in a ref, refreshed after every commit, and the handle
    // itself is built once. A handle rebuilt per render would re-attach a callback ref on every parent
    // render, which is a re-attach loop when the parent re-renders in response to being handed the ref.
    const latestRef = React.useRef({ handleExecute, validateCustomFieldErrors, isCommandValid, isAuthorized, validation });
    const onStateChangeRef = React.useRef(props.onStateChange);
    React.useLayoutEffect(() => {
        latestRef.current = { handleExecute, validateCustomFieldErrors, isCommandValid, isAuthorized, validation };
        onStateChangeRef.current = props.onStateChange;
    });

    useImperativeHandle(
        props.formRef,
        () => ({
            execute: () => latestRef.current.handleExecute(),
            validateCustomFieldErrors: () => latestRef.current.validateCustomFieldErrors(),
            get isExecuting() {
                return executionCountRef.current > 0;
            },
            get isValid() {
                return latestRef.current.isCommandValid && !hasCustomFieldErrors(customFieldErrorsRef.current);
            },
            get isAuthorized() {
                return latestRef.current.isAuthorized;
            },
            get validation() {
                return latestRef.current.validation;
            },
        }),
        [],
    );

    // An imperative handle is not reactive - reading it cannot re-render the parent. This is the other
    // half: the parent is told when the state changes so its own submit button can follow along. The
    // dependencies are the three booleans and the validation snapshot, which keeps its identity until a
    // channel actually changes; the callback is read through a ref so an inline arrow cannot re-fire it.
    React.useEffect(() => {
        onStateChangeRef.current?.({ isExecuting, isValid, isAuthorized, validation });
    }, [isExecuting, isValid, isAuthorized, validation]);

    const handleFormSubmit = useCallback(
        (e: React.FormEvent) => {
            e.preventDefault();
            e.stopPropagation();
            void handleExecute();
        },
        [handleExecute],
    );

    const hasExceptions =
        commandResult?.hasExceptions || (commandResult?.exceptionMessages?.length ?? 0) > 0;
    const mappedException = props.exceptionMessage === undefined && commandResult && locale
        ? formatMappedFailureFeedback(locale, commandResult) : undefined;
    const exceptionMessage = props.exceptionMessage ?? mappedException?.text
        ?? (locale ? formatter.refusalSummary : 'An unexpected error occurred. Please try again.');
    const exceptionLanguage = props.exceptionMessage === undefined
        ? (mappedException ? mappedException.lang : formatter.refusalSummaryLanguage) : undefined;
    const ExceptionDisplay = props.exceptionDisplayComponent;

    const contextValue: CommandFormContextValue<TCommand> = {
        command: props.command,
        commandInstance,
        commandVersion,
        setCommandValues,
        commandResult,
        setCommandResult,
        getFieldError: (propertyName, fieldTitle) => getFieldFeedback(propertyName, fieldTitle)?.text,
        getFieldFeedback,
        refusalSummary: formatter.refusalSummary,
        refusalSummaryLanguage: formatter.refusalSummaryLanguage,
        get isValid() {
            return isCommandValid && !hasCustomFieldErrors(customFieldErrorsRef.current);
        },
        isAuthorized,
        validation,
        isExecuting,
        beginSilentValidation,
        setSilentValidationResult: applySilentValidationResult,
        failSilentValidation: validationTracker.fail,
        onFieldValidate: props.onFieldValidate,
        onFieldChange: props.onFieldChange,
        onBeforeExecute: props.onBeforeExecute,
        onExecute: handleExecute,
        validateCustomFieldErrors,
        customFieldErrors,
        setCustomFieldError,
        showTitles: props.showTitles ?? true,
        showErrors: props.showErrors ?? true,
        validateOn: props.validateOn ?? 'blur',
        validateAllFieldsOnChange: props.validateAllFieldsOnChange ?? false,
        validateOnInit: props.validateOnInit ?? false,
        autoServerValidate: props.autoServerValidate ?? false,
        autoServerValidateThrottle: props.autoServerValidateThrottle ?? 500,
        fieldContainerComponent: props.fieldContainerComponent,
        fieldDecoratorComponent: props.fieldDecoratorComponent,
        errorDisplayComponent: props.errorDisplayComponent,
        tooltipComponent: props.tooltipComponent,
        errorClassName: props.errorClassName,
        iconAddonClassName: props.iconAddonClassName,
    };

    const summary = summaryFeedback(contextValue.showErrors ? commandResult : undefined, registeredFieldNames, formatForDisplay, !!customValidationResult);
    const Summary = props.validationSummaryComponent ?? ValidationSummary;

    return (
        <CommandFormFieldRegistrationContext.Provider value={fieldRegistration}>
            <CommandFormContext.Provider
                value={contextValue as CommandFormContextValue<unknown>}
            >
                <form onSubmit={handleFormSubmit} noValidate>
                    {summary.feedback.some(message => message.text.trim()) && (
                        <Summary validationResults={summary.validationResults} {...(summary.feedback.some(message => message.lang) && {
                            feedback: summary.feedback, refusalSummary: formatter.refusalSummary,
                            ...(formatter.refusalSummaryLanguage && { refusalSummaryLanguage: formatter.refusalSummaryLanguage }),
                        })} />
                    )}
                    {contextValue.showErrors && !props.onUnauthorized && commandResult?.isAuthorized === false && (
                        <FeedbackAnnouncement messages={formatter.formatCommandFeedback(commandResult)} />
                    )}
                    <CommandFormNativeResultContext.Provider value={nativeResultContext}>
                        <CommandFormFields orderedChildren={orderedChildren} />
                    </CommandFormNativeResultContext.Provider>
                    {(props.showErrors ?? true) && hasExceptions && (
                        ExceptionDisplay ? (
                            <ExceptionDisplay message={exceptionMessage} {...(exceptionLanguage && { lang: exceptionLanguage })} />
                        ) : (
                            <div
                                role='alert'
                                lang={exceptionLanguage}
                                style={{
                                    marginTop: '1rem',
                                    padding: '1rem',
                                    border: '1px solid var(--color-border)',
                                    borderRadius: 'var(--radius-md)',
                                    backgroundColor: 'var(--color-error-bg, #fee)',
                                    color: 'var(--color-error, #c00)',
                                }}
                            >
                                {exceptionMessage}
                            </div>
                        )
                    )}
                </form>
            </CommandFormContext.Provider>
        </CommandFormFieldRegistrationContext.Provider>
    );
};

interface CommandFormColumnProps {
    children: React.ReactNode;
}

const CommandFormColumnComponent = (props: CommandFormColumnProps) => (
    <div style={{ display: 'flex', flexDirection: 'column', width: '100%' }}>
        {renderCommandFormDescendants(props.children, (field) => (
            <CommandFormFieldWrapper field={field} />
        ))}
    </div>
);

markAsCommandFormColumn(CommandFormColumnComponent);

// Export as function to enable proper type inference from command prop
export function CommandForm<TCommand extends object = object, TResponse = object>(
    props: CommandFormProps<TCommand, TResponse>,
): React.ReactElement {
    const resolvedProps = useCommandFormDefaults(props);
    return <CommandFormComponent<TCommand, TResponse> {...resolvedProps} />;
}

// Attach static members
CommandForm.Column = CommandFormColumnComponent;
