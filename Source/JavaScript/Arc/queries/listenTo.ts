// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

/**
 * Listens for an event on a browser object.
 *
 * Some environments define a partial window or document, so this listens only where listening can also be stopped.
 * @param target The browser object, if there is one.
 * @param type The type of event.
 * @param listener Callback for the event.
 * @returns Function that stops listening.
 */
export function listenTo(target: Partial<EventTarget> | null | undefined, type: string, listener: () => void): () => void {
    if (!target?.addEventListener || !target.removeEventListener) return () => undefined;
    target.addEventListener(type, listener);
    return () => target.removeEventListener!(type, listener);
}
