// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { DialogContext, DialogContextContent } from './DialogContext.js';
import { DialogResponse } from './DialogResponse.js';
import { DialogResult } from './DialogResult.js';
import { CloseDialog } from './CloseDialog.js';
import { useCallback, useContext, useId, useRef, useState, ComponentType, FC, ReactElement, useMemo } from 'react';
import { SliceScopeContext } from '../slices/SliceScopeContext.js';
import { DialogSliceScope } from './DialogSliceScope.js';
import { UseDialogOptions } from './UseDialogOptions.js';
import { ShowDialog } from './ShowDialog.js';
import { DialogOpening } from './DialogOpening.js';

/**
 * An opening that is waiting for a result: the identity dialogs see, kept apart from what ends it so a dialog
 * can only end it through `closeDialog`.
 */
type PendingOpening<TResponse> = {
    readonly opening: DialogOpening;
    readonly end: () => void;
    readonly resolve: (value: DialogResponse<TResponse>) => void;
};

let lastOpeningId = 0;

const startOpening = <TResponse,>(resolve: (value: DialogResponse<TResponse>) => void): PendingOpening<TResponse> => {
    let isOpen = true;
    const opening: DialogOpening = Object.freeze({
        id: ++lastOpeningId,
        get isOpen() {
            return isOpen;
        }
    });
    return { opening, resolve, end: () => isOpen = false };
};

/**
 * Tracks the openings of one dialog: which one is waiting for a result, and what may end it.
 * @returns The opening to render, a function starting the next one, a close for whichever opening is waiting
 * and a close bound to the opening to render.
 */
const useDialogOpenings = <TResponse,>() => {
    const [opening, setOpening] = useState<DialogOpening | undefined>();

    // The opening that is waiting for a result. A ref rather than state, so a close and a show in the same
    // React batch both see what the other did.
    const pending = useRef<PendingOpening<TResponse> | undefined>(undefined);

    const settle = useCallback((target: DialogOpening | undefined, result: DialogResult, value?: TResponse) => {
        // Only the opening that is waiting can be settled; a close that belongs to an earlier opening does nothing.
        const waiting = pending.current;
        if (!waiting || waiting.opening !== target) return;
        pending.current = undefined;
        waiting.end();
        setOpening(current => current === target ? undefined : current);
        waiting.resolve([result, value]);
    }, []);

    const startNext = useCallback(() => {
        // Showing while an opening is waiting replaces it; its caller is told rather than left waiting forever.
        settle(pending.current?.opening, DialogResult.Cancelled);
        return new Promise<DialogResponse<TResponse>>((resolve) => {
            const next = startOpening(resolve);
            pending.current = next;
            setOpening(next.opening);
        });
    }, []);

    // What the host gets: stable for the lifetime of the hook, closing whichever opening is waiting.
    const closeDialog = useCallback((result: DialogResult, value?: TResponse) => {
        settle(pending.current?.opening, result, value);
    }, []);

    // What the dialog gets: bound to the opening it was rendered for.
    const closeOpening = useMemo<CloseDialog<TResponse>>(
        () => (result, value) => settle(opening, result, value),
        [opening]);

    return { opening, startNext, closeDialog, closeOpening };
};

/**
 * Use a dialog component in your application. This hook manages the visibility and properties of the dialog.
 *
 * The dialog component only needs to declare the input properties it expects — typically as
 * `(props: TInput) => React.JSX.Element`. It reads `closeDialog` (and the request) from
 * {@link useDialogContext} rather than receiving them as explicit props, so no wrapper prop
 * type or `as unknown as ComponentType<TInput>` cast is required at the call site. `TInput` is
 * inferred directly from the component, and a component whose input type does not match the
 * requested one is rejected at compile time.
 *
 * Every call to the show function starts a new {@link DialogOpening} and mounts a fresh instance of the dialog component
 * for it. The dialog sees the opening, and a `closeDialog` bound to it, through {@link useDialogContext}; a `closeDialog`
 * kept from an earlier opening does nothing. Showing while an opening is
 * still waiting replaces it and resolves the earlier call with `DialogResult.Cancelled`. The `closeDialog` of the context
 * content returned to the host stays the same function and closes whichever opening is waiting.
 * @typeParam TResponse The response type the dialog resolves with when it is closed.
 * @typeParam TInput The input properties the dialog component expects. Inferred from the component.
 * @param DialogComponent The dialog component to use.
 * @param options Optional {@link UseDialogOptions}: an explicit slice location, a title, and whether the open dialog is tracked.
 * The dialog renders in a slice scope that is a child of the scope `useDialog` was called in, so its location follows
 * where it was opened from even when the dialog is rendered elsewhere.
 * @returns A tuple containing the wrapped dialog component, a function to show the dialog and the dialog context content.
 * The wrapped dialog component will receive the properties passed to it, excluding the `closeDialog` property.
 */
export function useDialog<TResponse = object, TInput extends object = object>(
    DialogComponent: ComponentType<TInput>,
    options?: UseDialogOptions
): [FC<Partial<TInput>>, ShowDialog<TInput, TResponse>, DialogContextContent<TInput, TResponse>] {

    const opener = useContext(SliceScopeContext);
    const dialogId = useId();
    const optionsRef = useRef(options);
    optionsRef.current = options;
    const [dialogProps, setDialogProps] = useState<TInput | undefined>();
    const { opening, startNext, closeDialog, closeOpening } = useDialogOpenings<TResponse>();

    const showDialog = useCallback((p?: TInput) => {
        setDialogProps(p);
        return startNext();
    }, []);

    const hostContext = useMemo(
        () => new DialogContextContent(dialogProps!, closeDialog, opening),
        [dialogProps, closeDialog, opening]);
    const dialogContextValue = useRef<DialogContextContent<TInput, TResponse>>(undefined!);
    dialogContextValue.current = useMemo(
        () => new DialogContextContent(dialogProps!, closeOpening, opening),
        [dialogProps, closeOpening, opening]);

    // Capture the latest render in a ref so DialogWrapper's identity stays stable across renders
    // while still reflecting current state. Without this, every parent re-render produced a fresh
    // DialogWrapper function — React would treat each render as a new component type and unmount
    // the dialog subtree on every render, which caused PrimeReact (and other portal-based dialogs)
    // to leak portals or visibly remount on each parent update.
    //
    // The dialog component is keyed by its opening, so a new opening always mounts a fresh instance - also
    // when it replaces an opening in the same React batch and the wrapper never rendered null in between.
    // State, effects and anything captured at mount (such as a view model holding the dialog context)
    // therefore belong to exactly one opening.
    //
    // The component only has to declare its input props (TInput); `closeDialog` is also provided
    // through the context above. We still spread it as a prop so components that read it directly
    // keep working, casting to allow the extra prop on a component whose props are exactly TInput.
    const RenderedComponent = DialogComponent as ComponentType<TInput & { closeDialog?: CloseDialog<TResponse> }>;
    const renderRef = useRef<(extraProps: Partial<TInput>) => ReactElement | null>(() => null);
    renderRef.current = (extraProps: Partial<TInput>) => opening
        ? (
            <DialogSliceScope
                id={dialogId}
                opener={opener}
                title={optionsRef.current?.title}
                slice={optionsRef.current?.slice}
                track={optionsRef.current?.trackInApplicationContext ?? true}>
                <DialogContext.Provider value={dialogContextValue.current as unknown as DialogContextContent<object, object>}>
                    <RenderedComponent
                        key={opening.id}
                        {...extraProps}
                        {...(dialogProps as TInput)}
                        closeDialog={closeOpening} />
                </DialogContext.Provider>
            </DialogSliceScope>
        )
        : null;

    const DialogWrapper = useMemo<FC<Partial<TInput>>>(() => {
        const Component: FC<Partial<TInput>> = (extraProps) => renderRef.current(extraProps as TInput);
        Component.displayName = `DialogWrapper(${DialogComponent.displayName ?? DialogComponent.name ?? 'Anonymous'})`;
        return Component;
    }, [DialogComponent]);

    return [DialogWrapper, showDialog, hostContext];
}
