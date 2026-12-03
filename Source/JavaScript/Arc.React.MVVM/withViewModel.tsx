// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { container, DependencyContainer } from 'tsyringe';
import { Constructor, JsonSerializer } from '@cratis/fundamentals';
import { FunctionComponent, ReactElement, useContext, useEffect, useRef, useState } from 'react';
import { Observer } from 'mobx-react';
import { makeAutoObservable } from 'mobx';
import { useParams, useSearchParams } from 'react-router-dom';
import {
    DialogMediator,
    DialogMediatorHandler,
    Dialogs,
    IDialogMediatorHandler,
    IDialogs,
    useDialogMediator
} from './dialogs/index.js';
import { IViewModelDetached } from './IViewModelDetached.js';
import { ArcContext, type ArcConfiguration } from '@cratis/arc.react';
import { useMessenger } from '@cratis/arc.react/messaging';
import { WellKnownBindings } from "./WellKnownBindings.js";
import { deepEqual, ICanBeConfigured } from '@cratis/arc';
import { IHandleParams } from './IHandleParams.js';
import { IHandleQueryParams } from './IHandleQueryParams.js';
import { IHandleProps } from './IHandleProps.js';
import { routeParamsTypeKey } from './params.js';
import { queryParamsTypeKey } from './queryParams.js';
import { ObservableQueryFor, QueryFor } from '@cratis/arc/queries';
import { Command } from '@cratis/arc/commands';
import { DialogComponentsContext, DialogContextContent, IDialogComponents, useDialogContext } from '@cratis/arc.react/dialogs';
import { ICommandScope, useCommandScope } from '@cratis/arc.react/commands';
import { IQueryScope, useQueryScope } from '@cratis/arc.react/queries';
import { IMessenger } from '@cratis/arc/messaging';
import { SliceLocation } from '@cratis/arc/reflection';
import { useRegisterSliceLocations } from './useRegisterSliceLocations.js';
import { usePropsChanged } from './usePropsChanged.js';

interface IViewModel extends IViewModelDetached {
    __childContainer: DependencyContainer;
}

function disposeViewModel(viewModel: IViewModel) {
    const vmWithDetach = (viewModel as IViewModelDetached);
    if (typeof (vmWithDetach.detached) == 'function') {
        vmWithDetach.detached();
    }

    if (viewModel.__childContainer) {
        const container = viewModel.__childContainer as DependencyContainer;
        container.dispose();
    }
}

function configureProxy(proxy: ICanBeConfigured, arc: ArcConfiguration) {
    if (arc.clientFactory) {
        arc.clientFactory.configure(proxy);
        return;
    }
    proxy.setMicroservice(arc.microservice);
    proxy.setApiBasePath(arc.apiBasePath ?? '');
    proxy.setOrigin(arc.origin ?? '');
}

function handleProps(viewModel: IViewModel, params: object) {
    const vmWithHandleParams = (viewModel as unknown as IHandleProps);
    if (typeof (vmWithHandleParams.handleProps) == 'function') {
        vmWithHandleParams.handleProps(params);
    }
}

function handleParams(viewModel: IViewModel, params: object) {
    const vmWithHandleParams = (viewModel as unknown as IHandleParams);
    if (typeof (vmWithHandleParams.handleParams) == 'function') {
        vmWithHandleParams.handleParams(params);
    }
}

function handleQueryParams(viewModel: IViewModel, queryParams: object) {
    const vmWithHandleParams = (viewModel as unknown as IHandleQueryParams);
    if (typeof (vmWithHandleParams.handleQueryParams) == 'function') {
        vmWithHandleParams.handleQueryParams(queryParams);
    }
}

/**
 * Represents the view context that is passed to the view.
 */
export interface IViewContext<T, TProps = object> {
    viewModel: T,
    props: TProps,
}

/**
 * Use a view model with a component.
 * @param {Constructor} viewModelType View model type to use.
 * @param {FunctionComponent} targetComponent The target component to render.
 * @returns 
 */
export function withViewModel<TViewModel extends object, TProps extends object = object>(
    viewModelType: Constructor<TViewModel>,
    targetComponent: FunctionComponent<IViewContext<TViewModel, TProps>>) {

    const renderComponent = (props: TProps) => {
        const applicationContext = useContext(ArcContext);
        const dialogComponentsContext = useContext<IDialogComponents>(DialogComponentsContext);
        const commandScope = useCommandScope();
        const queryScope = useQueryScope();
        const messenger = useMessenger();
        const params = useParams();
        const [currentProps, setCurrentProps] = useState(props);
        const [previousParams, setPreviousParams] = useState(params);
        const [queryParams] = useSearchParams();
        const [previousQueryParams, setPreviousQueryParams] = useState(queryParams);
        const queryParamsObject = Object.fromEntries(queryParams.entries());
        const dialogMediatorContext = useRef<IDialogMediatorHandler | null>(null);
        const currentViewModel = useRef<TViewModel | null>(null);
        const pendingDisposal = useRef<ReturnType<typeof setTimeout> | undefined>(undefined);
        const [, setInitialRender] = useState(true);
        const parentDialogMediator = useDialogMediator();
        const dialogContext = useDialogContext();
        const [sliceLocations, setSliceLocations] = useState<SliceLocation[]>([]);
        useRegisterSliceLocations(sliceLocations);

        const routeParamsType = (viewModelType as unknown as Record<string, Constructor>)[routeParamsTypeKey] as Constructor | undefined;
        const queryParamsType = (viewModelType as unknown as Record<string, Constructor>)[queryParamsTypeKey] as Constructor | undefined;

        const deserializeRouteParams = (rawParams: object): object =>
            routeParamsType ? JsonSerializer.deserializeFromInstance(routeParamsType, rawParams) as object : rawParams;

        const deserializeQueryParams = (rawQueryParams: object): object =>
            queryParamsType ? JsonSerializer.deserializeFromInstance(queryParamsType, rawQueryParams) as object : rawQueryParams;

        useEffect(() => {
            clearTimeout(pendingDisposal.current);

            const cleanup = (viewModel: IViewModel) => {
                if (applicationContext.development === false) {
                    disposeViewModel(viewModel);
                } else {
                    // StrictMode replays effects immediately; only a real unmount leaves this disposal pending.
                    pendingDisposal.current = setTimeout(() => disposeViewModel(viewModel), 0);
                }
            };

            if (currentViewModel.current !== null) {
                const viewModel = currentViewModel.current as IViewModel;
                return () => cleanup(viewModel);
            }

            dialogMediatorContext.current = new DialogMediatorHandler(parentDialogMediator);

            const child = (applicationContext.container ?? container).createChildContainer();
            child.registerInstance(WellKnownBindings.props, props);
            child.registerInstance(WellKnownBindings.params, deserializeRouteParams(params));
            child.registerInstance(WellKnownBindings.queryParams, deserializeQueryParams(queryParamsObject));
            child.registerInstance(DialogContextContent, dialogContext as unknown);
            child.registerInstance(ICommandScope as Constructor<ICommandScope>, commandScope);
            child.registerInstance(IQueryScope as Constructor<IQueryScope>, queryScope);
            child.registerInstance(IMessenger as Constructor<IMessenger>, messenger);

            const originalResolve = child.resolve;
            const resolvedSliceLocations: SliceLocation[] = [];
            let isConstructingViewModel = true;

            child.resolve = function <T>(type: Constructor<T>) {
                // eslint-disable-next-line prefer-rest-params
                const instance = originalResolve.apply(child, arguments as never);

                if (type.prototype instanceof ObservableQueryFor ||
                    type.prototype instanceof QueryFor ||
                    type.prototype instanceof Command) {
                    configureProxy(instance as ICanBeConfigured, applicationContext);

                    const location = SliceLocation.ofType(type);
                    if (!location.isEmpty && !resolvedSliceLocations.some(resolved => resolved.equals(location))) {
                        resolvedSliceLocations.push(location);
                        if (!isConstructingViewModel) {
                            setSliceLocations([...resolvedSliceLocations]);
                        }
                    }
                }

                return instance;
            } as never;

            const dialogService = new Dialogs(dialogMediatorContext.current!, dialogComponentsContext);
            child.registerInstance<IDialogs>(IDialogs as Constructor<IDialogs>, dialogService);
            const viewModel = child.resolve<TViewModel>(viewModelType) as IViewModel;
            makeAutoObservable(viewModel);
            viewModel.__childContainer = child;
            currentViewModel.current = viewModel as TViewModel;
            isConstructingViewModel = false;
            setSliceLocations([...resolvedSliceLocations]);

            setInitialRender(false);
            handleProps(viewModel, props);
            handleParams(viewModel, deserializeRouteParams(params));
            handleQueryParams(viewModel, deserializeQueryParams(queryParamsObject));

            return () => cleanup(viewModel);
        }, []);

        usePropsChanged(currentViewModel.current, props);

        if (currentViewModel.current === null) return null;

        if (!deepEqual(currentProps, props)) {
            setCurrentProps(props);
            handleProps(currentViewModel.current as IViewModel, props);
        }

        if (!deepEqual(params, previousParams)) {
            setPreviousParams(params);
            handleParams(currentViewModel.current as IViewModel, deserializeRouteParams(params));
        }

        if (!deepEqual(queryParams, previousQueryParams)) {
            setPreviousQueryParams(queryParams);
            handleQueryParams(currentViewModel.current as IViewModel, deserializeQueryParams(queryParamsObject));
        }

        const component = () => targetComponent({ viewModel: currentViewModel.current!, props }) as ReactElement<object, string>;

        return (
            <DialogMediator handler={dialogMediatorContext.current!}>
                <Observer>
                    {component}
                </Observer>
            </DialogMediator>
        );
    };

    return renderComponent;
}
