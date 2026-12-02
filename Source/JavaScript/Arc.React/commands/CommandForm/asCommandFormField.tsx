// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import type { PropertyDescriptor } from '@cratis/arc/reflection';
import React, { type ComponentType } from 'react';
import { useCommandFormContext } from './CommandFormContext.js';
import { withCommandFormFieldBinding } from './withCommandFormFieldBinding.js';

/**
 * Props that will be injected by CommandFormFields into your wrapped component
 */
export interface InjectedCommandFormFieldProps {
    currentValue?: unknown;
    onValueChange?: (value: unknown) => void;
    onBlur?: () => void;
    propertyDescriptor?: PropertyDescriptor;
    fieldName?: string;
}

/**
 * Props that your field component should accept (excluding the injected ones).
 *
 * The value accessor uses a method declaration so that TypeScript checks it
 * bivariantly.  This lets callers pass `(c: MyCommand) => c.name` even when
 * the generic defaults to `unknown`, while still providing full type safety
 * when an explicit type argument is supplied:
 *
 *   <MyField<MyCommand> value={c => c.name} />
 */
export interface BaseCommandFormFieldProps<TCommand = unknown, TSource = unknown> {
    icon?: React.ReactElement;
    value(instance: TCommand): unknown;
    required?: boolean;
    title?: string;
    /** Id of the rendered control, used to associate the field title with it. */
    id?: string;
    description?: string;

    /**
     * Names the command property this field binds to, instead of letting CommandForm infer it from
     * {@link value}. Supply this when the accessor reads the property dynamically - for example
     * `instance => instance[descriptor.name]` - because inference reads the accessor's source text
     * and cannot resolve a computed member. Omit it for ordinary `command => command.property`
     * accessors, which continue to be inferred.
     */
    fieldName?: string;

    /**
     * Skips this field when a command's initial values are populated from a query or a plain source
     * object - e.g. via {@link CommandFormProps.populateFromQuery}. Has no effect on
     * {@link CommandFormProps.initialValues}/{@link CommandFormProps.currentValues}, which are
     * explicit values a caller already chose to seed.
     */
    noInitialValue?: boolean;

    /**
     * Overrides how this field's initial value is derived from the population source. Accepts either
     * a property accessor matched onto the source by name (mirroring {@link value}), or an arbitrary
     * function that composes a value from the whole source object. Defaults to matching {@link value}'s
     * own property name on the source when omitted.
     */
    initialValue?(source: TSource): unknown;

    /**
     * Identifies the semantics captured by {@link initialValue} that CommandForm cannot infer from
     * the callback itself. Change the key to repopulate this field from the current source with the
     * latest callback. Inline callback identity changes alone intentionally do not repopulate.
     */
    populationKey?: unknown;
}

/**
 * Configuration for the field wrapper
 */
export interface CommandFormFieldConfig<TValue = unknown> {
    /** Default value when currentValue is undefined */
    defaultValue: TValue;
    /** Value extractor from the change event */
    extractValue?: (event: unknown) => TValue;
    /** For multi-input fields, render the title as the accessible name of this group instead of a control label. */
    groupRole?: 'group' | 'radiogroup';
}

/**
 * Props that your wrapped component will receive
 */
export interface WrappedFieldProps<TValue = unknown> {
    value: TValue;
    /** Forward this id to the rendered control so the form title labels it. */
    id?: string;
    onChange: (valueOrEvent: TValue | unknown) => void;
    onBlur?: () => void;
    invalid: boolean;
    required: boolean;
    errors: string[];
}

/**
 * The public props for a field component produced by asCommandFormField.
 * TCommand defaults to unknown; callers should specify the command type
 * explicitly for full type safety on the value accessor.
 */
export type CommandFormFieldComponentProps<
    TComponentProps extends WrappedFieldProps,
    TCommand = unknown,
> = Omit<TComponentProps, keyof WrappedFieldProps> &
    BaseCommandFormFieldProps<TCommand> &
    InjectedCommandFormFieldProps;

/**
 * Wraps a field component to work with CommandForm, handling all integration automatically.
 * The returned component is generic in TCommand, providing type safety for the value accessor
 * while defaulting to any so explicit type arguments aren't required.
 *
 * @example
 * ```typescript
 * interface MyInputProps extends WrappedFieldProps<string> {
 *     placeholder?: string;
 * }
 *
 * export const MyInputField = asCommandFormField<MyInputProps>(
 *     (props) => (
 *         <div>
 *             <input
 *                 value={props.value}
 *                 onChange={props.onChange}
 *                 placeholder={props.placeholder}
 *                 className={props.invalid ? 'invalid' : ''}
 *             />
 *             {props.errors.length > 0 && (
 *                 <div className="error-messages">
 *                     {props.errors.map((error, idx) => (
 *                         <small key={idx} className="p-error">{error}</small>
 *                     ))}
 *                 </div>
 *             )}
 *         </div>
 *     ),
 *     {
 *         defaultValue: '',
 *         extractValue: (e) => e.target.value
 *     }
 * );
 *
 * // Usage with explicit type (full type safety):
 * <MyInputField<SimpleCommand> value={c => c.name} placeholder="Name" />
 * ```
 */
export function asCommandFormField<TComponentProps extends WrappedFieldProps<unknown>>(
    component:
        | ComponentType<TComponentProps>
        | ((props: TComponentProps) => React.ReactElement),
    config: CommandFormFieldConfig<TComponentProps['value']>,
) {
    const { defaultValue, extractValue, groupRole } = config;
    const Component =
        typeof component === 'function' && !component.prototype?.render
            ? component
            : (component as ComponentType<TComponentProps>);
    const BoundField = <TCommand = unknown,>(
        props: CommandFormFieldComponentProps<TComponentProps, TCommand>,
    ): React.ReactElement => {
        const {
            currentValue,
            onValueChange,
            onBlur,
            fieldName,
            propertyDescriptor,
            required,
            ...componentProps
        } = props;

        const { getFieldError, customFieldErrors } = useCommandFormContext();

        // Determine if field is required based on PropertyDescriptor or explicit prop
        const isRequired =
            required ?? (propertyDescriptor ? !propertyDescriptor.isOptional : true);

        const serverError = fieldName ? getFieldError(fieldName, componentProps.title) : undefined;
        const customError = fieldName && Object.hasOwn(customFieldErrors, fieldName)
            ? customFieldErrors[fieldName] : undefined;

        const errors: string[] = [];
        if (serverError) errors.push(serverError);
        // getFieldError already yields a custom error first, so only add it when it is a distinct message.
        if (customError && customError !== serverError) errors.push(customError);

        const isInvalid = errors.length > 0;

        const handleChange = (valueOrEvent: unknown) => {
            const newValue = extractValue ? extractValue(valueOrEvent) : valueOrEvent;
            onValueChange?.(newValue);
        };

        const displayValue = currentValue === undefined ? defaultValue : currentValue;

        const wrappedProps = {
            ...componentProps,
            value: displayValue,
            onChange: handleChange,
            onBlur,
            invalid: isInvalid,
            required: isRequired,
            errors,
        } as TComponentProps;

        return <Component {...wrappedProps} />;
    };

    const wrappedField = withCommandFormFieldBinding(BoundField);
    wrappedField.commandFormFieldGroupRole = groupRole;
    wrappedField.commandFormFieldName =
        (component as ComponentType<TComponentProps>).displayName ||
        component.name ||
        'CommandFormField';
    return wrappedField;
}
