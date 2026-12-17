// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import type { Command } from './Command.js';

/** The execution state of a command instance. */
export interface CommandExecutionState {
    /** Whether any executions of this command instance are still in flight. */
    readonly isExecuting: boolean;
}

type Execution = {
    count: number;
    listeners: Set<() => void>;
};

const executions = new WeakMap<Command<unknown, unknown>, Execution>();
const idle: CommandExecutionState = Object.freeze({ isExecuting: false });
const executing: CommandExecutionState = Object.freeze({ isExecuting: true });

/**
 * Gets the current execution state of a command. Validation without execution does not affect this state.
 * @param command The command instance to read.
 * @returns A readonly snapshot that keeps the same identity while the execution state is unchanged.
 */
export function getCommandExecutionState(command: Command<unknown, unknown>): CommandExecutionState {
    return (executions.get(command)?.count ?? 0) > 0 ? executing : idle;
}

/**
 * Subscribes to execution state changes when the first execution starts or the last one settles.
 * @param command The command instance to observe.
 * @param onChange The callback to invoke when the state changes.
 * @returns A function that removes this subscription.
 */
export function subscribeToCommandExecutionState(command: Command<unknown, unknown>, onChange: () => void): () => void {
    const { listeners } = getOrCreateExecution(command);
    const listener = () => onChange();
    listeners.add(listener);
    return () => {
        listeners.delete(listener);
    };
}

export function beginCommandExecution(command: Command<unknown, unknown>): () => void {
    const execution = getOrCreateExecution(command);
    if (++execution.count === 1) {
        notify(execution);
    }

    return () => {
        if (--execution.count === 0) {
            notify(execution);
        }
    };
}

function getOrCreateExecution(command: Command<unknown, unknown>): Execution {
    let execution = executions.get(command);
    if (!execution) {
        execution = { count: 0, listeners: new Set() };
        executions.set(command, execution);
    }
    return execution;
}

function notify(execution: Execution): void {
    // A subscriber must not interrupt the command, replace its result or hide the change from other subscribers.
    for (const listener of [...execution.listeners]) {
        try {
            listener();
        } catch (error) {
            report(error);
        }
    }
}

function report(error: unknown): void {
    // Reporting is best effort: formatting an arbitrary thrown value can itself throw.
    try {
        console.error('Command execution state subscriber failed', error);
    } catch {
        try {
            console.error('Command execution state subscriber failed');
        } catch {
            // Nothing left to report through.
        }
    }
}
