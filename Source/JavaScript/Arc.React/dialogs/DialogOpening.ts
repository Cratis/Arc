// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

/**
 * Identifies one opening of a dialog; every call to `showDialog` starts a new one.
 *
 * The same instance is handed to the dialog for as long as that opening lasts, and a later opening always gets
 * a different instance - also when it follows a close in the same React batch with an equal request. Hold on to
 * the instance to bind work a dialog starts, such as a submission, to the opening that started it: compare it
 * with the opening in the dialog context, key state by it, or check {@link DialogOpening.isOpen} after awaiting.
 */
export interface DialogOpening {
    /**
     * A number that is unique to this opening across every dialog in the application, usable as a React key.
     */
    readonly id: number;

    /**
     * Whether the opening is still waiting for a result. Becomes false once it is closed or replaced by a newer opening.
     */
    readonly isOpen: boolean;
}
