// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import React from 'react';
import { act, cleanup, render, screen } from '@testing-library/react';
import { afterEach, expect, it, vi } from 'vitest';
import { CommandResult } from '@cratis/arc/commands';
import { CommandForm } from '../CommandForm.js';
import type { CommandFormHandle } from '../CommandFormContext.js';
import { TestCommand } from './TestCommand.js';

const refusal = () => new CommandResult({
    correlationId: '00000000-0000-0000-0000-000000000000',
    isSuccess: false, isAuthorized: false, isValid: true, hasExceptions: false,
    response: null, exceptionMessages: [], exceptionStackTrace: '', authorizationFailureReason: '', validationResults: [],
}, Object, false);

afterEach(() => {
    cleanup();
    vi.restoreAllMocks();
});

it.each([false, true])('uses the built-in unauthorized alert only without a callback (callback provided: %s)', async hasCallback => {
    const onUnauthorized = vi.fn();
    vi.spyOn(TestCommand.prototype, 'execute').mockResolvedValue(refusal());
    const formRef = React.createRef<CommandFormHandle>();
    render(<CommandForm command={TestCommand} formRef={formRef} onUnauthorized={hasCallback ? onUnauthorized : undefined} />);

    await act(async () => { await formRef.current!.execute(); });

    expect(onUnauthorized).toHaveBeenCalledTimes(hasCallback ? 1 : 0);
    expect(screen.queryAllByRole('alert')).toHaveLength(hasCallback ? 0 : 1);
});
