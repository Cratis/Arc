// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { Constructor } from '@cratis/fundamentals';
import { IIdentityProvider } from './IIdentityProvider.js';
import { IIdentity } from './IIdentity.js';
import { IdentitySession, legacyIdentityCookieName } from './IdentitySession.js';
import { GetHttpHeaders } from '../GetHttpHeaders.js';
import { Globals } from '../Globals.js';

/** Request settings for an independently cached identity provider. */
export interface IdentityRequestOptions {
    readonly origin: string;
    readonly apiBasePath: string;
    readonly headers: GetHttpHeaders;
}

/**
 * Represents an implementation of {@link IIdentityProvider}.
 *
 * The identity comes from the `/.cratis/me` endpoint, which derives it from the authenticated request. The
 * result is kept in memory for the page, so repeated calls to {@link IdentityProvider.getCurrent} do not each go to
 * the server; {@link IdentityProvider.refresh} always asks the server again.
 *
 * Only when the server has no `/.cratis/me` endpoint (it answers 404) does it fall back to the readable
 * `.cratis-identity` cookie earlier versions relied on, and it warns when it does. That fallback is for the transition
 * and will be removed.
*/
export class IdentityProvider extends IIdentityProvider {

    /**
     * The name of the identity cookie earlier versions of Arc wrote and read.
     * @deprecated The identity comes from the `/.cratis/me` endpoint. The cookie is only read when that endpoint does
     * not exist, and that fallback will be removed.
     */
    static readonly CookieName = legacyIdentityCookieName;
    static httpHeadersCallback: GetHttpHeaders | undefined;
    static apiBasePath: string = '';
    static origin: string = '';

    private static readonly shared = new IdentitySession(() => ({
        origin: IdentityProvider.origin || Globals.origin || '',
        apiBasePath: IdentityProvider.apiBasePath || Globals.apiBasePath || '',
        headers: IdentityProvider.httpHeadersCallback,
    }), false);
    private static get hasWarnedAboutLegacyCookie(): boolean { return IdentityProvider.shared.hasWarnedAboutLegacyCookie; }
    private static set hasWarnedAboutLegacyCookie(value: boolean) { IdentityProvider.shared.hasWarnedAboutLegacyCookie = value; }

    /**
     * Sets the HTTP headers callback.
     * @param callback Callback to set.
     */
    static setHttpHeadersCallback(callback: GetHttpHeaders): void {
        IdentityProvider.httpHeadersCallback = callback;
    }

    /**
     * Sets the API base path.
     * @param apiBasePath API base path to set.
     */
    static setApiBasePath(apiBasePath: string): void {
        if (IdentityProvider.apiBasePath !== apiBasePath) {
            IdentityProvider.shared.reset();
        }
        IdentityProvider.apiBasePath = apiBasePath;
    }

    /**
     * Sets the origin.
     * @param origin Origin to set.
     */
    static setOrigin(origin: string): void {
        if (IdentityProvider.origin !== origin) {
            IdentityProvider.shared.reset();
        }
        IdentityProvider.origin = origin;
    }

    /**
     * Gets the current identity by optionally specifying the details type.
     * @param type Optional constructor for the details type to enable type-safe deserialization.
     * @returns The current identity as {@link IIdentity}.
     * @remarks The identity is fetched from `/.cratis/me` the first time and kept in memory until
     * {@link IdentityProvider.refresh} or {@link IdentityProvider.clearCache} is called. An identity that could not be
     * resolved is not kept, so the next call asks the server again.
     * The `extends object` constraint is required for compatibility with JsonSerializer.deserializeFromInstance().
     */
    static async getCurrent<TDetails extends object = object>(type?: Constructor<TDetails>): Promise<IIdentity<TDetails>> {
        return IdentityProvider.shared.getCurrent(type);
    }

    /** @inheritdoc */
    async getCurrent<TDetails extends object = object>(type?: Constructor<TDetails>): Promise<IIdentity<TDetails>> {
        return IdentityProvider.getCurrent<TDetails>(type);
    }

    /**
     * Fetches the current identity from `/.cratis/me`, replacing what is kept in memory.
     * @param type Optional constructor for the details type to enable type-safe deserialization.
     * @returns The current identity as {@link IIdentity}.
     */
    static async refresh<TDetails extends object = object>(type?: Constructor<TDetails>): Promise<IIdentity<TDetails>> {
        return IdentityProvider.shared.refresh(type);
    }

    /**
     * Forgets the identity kept in memory, so the next {@link IdentityProvider.getCurrent} asks the server again.
     * It also expires a readable `.cratis-identity` cookie left by an earlier version. Call this when the user logs out.
     */
    static clearCache(): void {
        IdentityProvider.shared.clearCache();
    }

    /**
     * Forgets the identity kept in memory.
     * @deprecated Arc no longer keeps the identity in a cookie. Use {@link IdentityProvider.clearCache} instead.
     */
    static clearIdentityCookie(): void {
        IdentityProvider.clearCache();
    }
}

/** An identity provider with a cache independent of the legacy global provider. */
export interface ScopedIdentityProvider extends IIdentityProvider {
    /** Undefined until identity has loaded; `production` when the loaded identity has no rehearsal. */
    readonly expectedRehearsal?: string;
    clearCache(): void;
}

class ScopedIdentityProviderInstance extends IdentityProvider implements ScopedIdentityProvider {
    get expectedRehearsal(): string | undefined { return this.session.expectedRehearsal; }

    private readonly session: IdentitySession;

    constructor(options: () => IdentityRequestOptions) {
        super();
        this.session = new IdentitySession(options);
    }

    override getCurrent<TDetails extends object = object>(type?: Constructor<TDetails>): Promise<IIdentity<TDetails>> {
        return this.session.getCurrent(type);
    }

    clearCache(): void {
        this.session.clearCache();
    }
}

/** Creates an identity provider with request settings and cache owned by the caller. */
export function createScopedIdentityProvider(options: () => IdentityRequestOptions): ScopedIdentityProvider {
    return new ScopedIdentityProviderInstance(options);
}
