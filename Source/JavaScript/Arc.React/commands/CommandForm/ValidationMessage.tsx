// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import React from 'react';
import { useCommandFormContext } from './CommandForm.js';
import { readFieldFeedback } from './commandFormFeedback.js';

export interface ValidationMessageProps<TCommand> {
    value: (command: TCommand) => unknown;
}

export const ValidationMessage = <TCommand,>(props: ValidationMessageProps<TCommand>) => {
    const context = useCommandFormContext<TCommand>();
    const propertyAccessor = props.value;
    
    // Get the property name from the accessor function
    const getPropertyName = (accessor: (obj: TCommand) => unknown): string => {
        const fnStr = accessor.toString();
        const match = fnStr.match(/\.([a-zA-Z_$][a-zA-Z0-9_$]*)/);
        return match ? match[1] : '';
    };
    
    const propertyName = getPropertyName(propertyAccessor);
    const feedback = readFieldFeedback(context, propertyName);
    
    if (!feedback?.text) {
        return null;
    }
    
    return (
        <small lang={feedback.lang} style={{ display: 'block', marginTop: '0.25rem', color: 'var(--color-error, #c00)', fontSize: '0.875rem' }}>{feedback.text}</small>
    );
};

ValidationMessage.displayName = 'ValidationMessage';
