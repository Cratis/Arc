// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import type { LocaleStore } from '../localization/index.js';
import type { IObservableQueryConnection } from './IObservableQueryConnection.js';
import type { DataReceived } from './ObservableQueryConnection.js';

/** Keeps an observable subscription alive while replacing its transport on a locale switch. */
export class LocaleQueryConnection<T> implements IObservableQueryConnection<T> {
    private _active?: IObservableQueryConnection<T>;
    private _unsubscribe?: () => void;

    constructor(private readonly _locale: LocaleStore, private readonly _create: () => IObservableQueryConnection<T>) {}

    get lastPingLatency(): number { return this._active?.lastPingLatency ?? 0; }
    get averageLatency(): number { return this._active?.averageLatency ?? 0; }

    connect(onData: DataReceived<T>, args?: object): void {
        const connect = () => {
            const previous = this._active;
            const connection = this._create();
            this._active = connection;
            previous?.disconnect();
            const locale = this._locale.getSnapshot().locale;
            connection.connect(result => {
                if (this._active === connection && this._locale.getSnapshot().locale === locale) onData(result);
            }, args);
        };
        this._unsubscribe = this._locale.subscribe(connect);
        connect();
    }

    disconnect(): void {
        this._unsubscribe?.();
        this._unsubscribe = undefined;
        const active = this._active;
        this._active = undefined;
        active?.disconnect();
    }
}
