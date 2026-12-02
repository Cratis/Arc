// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { useCallback, useSyncExternalStore } from 'react';
import { getCommandExecutionState, subscribeToCommandExecutionState } from '@cratis/arc/commands';
import type { Command, CommandExecutionState } from '@cratis/arc/commands';

/**
 * Observe a command instance's execution state in a React component.
 * @param command The command instance to observe.
 * @returns The execution state, which remains executing until the last in-flight execution settles.
 */
export function useCommandExecutionState(command: Command<unknown, unknown>): CommandExecutionState {
    const subscribe = useCallback((onChange: () => void) => subscribeToCommandExecutionState(command, onChange), [command]);
    const getSnapshot = useCallback(() => getCommandExecutionState(command), [command]);
    return useSyncExternalStore(subscribe, getSnapshot, getSnapshot);
}
