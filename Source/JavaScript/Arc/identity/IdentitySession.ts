// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import type { Constructor } from '@cratis/fundamentals';
import type { IIdentity } from './IIdentity.js';
import type { IdentityProviderResult } from './IdentityProviderResult.js';
import { deserializeIdentityDetails } from './deserializeIdentityDetails.js';
import { fixedSwitching } from './SwitchingStatus.js';
import type { GetHttpHeaders } from '../GetHttpHeaders.js';
import { Globals } from '../Globals.js';
import { UrlHelpers } from '../UrlHelpers.js';
import { joinPaths } from '../joinPaths.js';

export const legacyIdentityCookieName = '.cratis-identity';

/** The request and cache state for one identity provider. */
export class IdentitySession {
    hasWarnedAboutLegacyCookie = false;
    expectedRehearsal: string | undefined;
    private cachedResult: Promise<IdentityProviderResult | undefined> | undefined;
    private legacyCookie: string | undefined;
    private endpoint: string | undefined;

    constructor(
        private readonly options: () => { origin: string; apiBasePath: string; headers?: GetHttpHeaders },
        private readonly trackEndpoint = true,
    ) {}

    async getCurrent<TDetails extends object = object>(type?: Constructor<TDetails>): Promise<IIdentity<TDetails>> {
        this.updateEndpoint();
        if (!this.cachedResult) this.fetchAndCache();
        return this.toIdentity(await this.cachedResult, type);
    }

    reset(): void {
        this.cachedResult = undefined;
        this.legacyCookie = undefined;
    }

    clearCache(): void {
        this.reset();
        IdentitySession.expireLegacyCookie();
    }

    async refresh<TDetails extends object = object>(type?: Constructor<TDetails>): Promise<IIdentity<TDetails>> {
        this.updateEndpoint();
        // Earlier backends resolve the cookie before consulting the current credentials. Retain it during the
        // request for a possible 404 transition fallback, but do not send it with an explicit refresh request.
        this.legacyCookie = IdentitySession.readLegacyCookie() ?? this.legacyCookie;
        this.cachedResult = undefined;
        IdentitySession.expireLegacyCookie();
        const result = await this.fetchAndCache();
        return this.toIdentity(result, type);
    }

    private updateEndpoint(): void {
        if (!this.trackEndpoint) return;
        const { origin, apiBasePath } = this.options();
        const endpoint = JSON.stringify([origin, apiBasePath]);
        if (this.endpoint !== endpoint) this.reset();
        this.endpoint = endpoint;
    }

    private static expireLegacyCookie(): void {
        if (typeof document === 'undefined') return;
        document.cookie = `${legacyIdentityCookieName}=;expires=Thu, 01 Jan 1970 00:00:00 GMT;path=/`;
    }

    private static readLegacyCookie(): string | undefined {
        if (typeof document === 'undefined') return undefined;
        const prefix = `${legacyIdentityCookieName}=`;
        return document.cookie.split(';').map(_ => _.trim()).find(_ => _.startsWith(prefix));
    }

    private fetchAndCache(): Promise<IdentityProviderResult | undefined> {
        const pending = this.fetchResult();
        this.cachedResult = pending;

        // Only a resolved identity is worth keeping: an unset one, or a failed request, has to be asked for
        // again - otherwise a page that loaded before sign-in would never see the user who signed in.
        const forget = () => {
            if (this.cachedResult === pending) {
                this.cachedResult = undefined;
            }
        };
        pending.then(result => {
            if (!result) forget();
        }, forget);

        return pending;
    }

    private async fetchResult(): Promise<IdentityProviderResult | undefined> {
        const { origin, apiBasePath, headers } = this.options();
        const route = joinPaths(apiBasePath, '/.cratis/me');
        const url = UrlHelpers.createUrlFrom(origin, apiBasePath, route);
        const response = await fetch(
            url, {
            method: 'GET',
            headers: headers?.() ?? {}
        });

        // No identity endpoint at all - an application that has not mapped one, or one whose identity comes from a
        // proxy in front of it. Anything else, a 401 or 403 above all, is the server's answer and a cookie the
        // browser holds must never overrule it.
        if (response.status === 404) {
            return this.fromLegacyCookie();
        }

        this.legacyCookie = undefined;
        if (!response.ok) {
            return undefined;
        }

        return await response.json() as IdentityProviderResult;
    }

    private fromLegacyCookie(): IdentityProviderResult | undefined {
        if (typeof document === 'undefined') return undefined;
        // A proxy may issue a newer cookie on the response. Prefer it over the one expired before the request.
        const responseCookie = IdentitySession.readLegacyCookie();
        const cookie = responseCookie ?? this.legacyCookie;
        if (!cookie) return undefined;
        this.legacyCookie = cookie;

        try {
            const result = JSON.parse(atob(decodeURIComponent(cookie.substring(`${legacyIdentityCookieName}=`.length)))) as IdentityProviderResult;
            // The proxy may not reissue its cookie while its own authorization record remains valid. Restore the
            // transition fallback after a 404 so it also survives a reload, without changing a response cookie.
            if (!responseCookie) document.cookie = `${cookie};path=/;samesite=lax${location.protocol === 'https:' ? ';secure' : ''}`;
            if (!this.hasWarnedAboutLegacyCookie) {
                this.hasWarnedAboutLegacyCookie = true;
                console.warn(
                    `The server has no '/.cratis/me' endpoint, so the identity was read from the '${legacyIdentityCookieName}' cookie. ` +
                    'That cookie is not protected and the fallback will be removed in a future major version. ' +
                    'Expose /.cratis/me to the frontend: https://github.com/Cratis/Arc/blob/main/Documentation/backend/csharp/identity/migrating-from-the-identity-cookie.md');
            }
            return result;
        } catch {
            return undefined;
        }
    }

    private toIdentity<TDetails extends object = object>(result: IdentityProviderResult | undefined, type?: Constructor<TDetails>): IIdentity<TDetails> {
        if (!result) {
            return this.notSet(type);
        }

        const details = deserializeIdentityDetails(type, result.details);

        // Commands state the rehearsal this page was loaded in so the server can refuse one that would run elsewhere.
        this.expectedRehearsal = result.rehearsal ?? 'production';
        Globals.expectedRehearsal = this.expectedRehearsal;
        return {
            id: result.id,
            name: result.name,
            roles: result.roles || [],
            details: details as TDetails,
            isSet: true,
            rehearsal: result.rehearsal ?? undefined,
            switching: result.switching ?? fixedSwitching,
            isInRole: (role: string) => (result.roles || []).includes(role),
            refresh: () => this.refresh(type)
        };
    }

    private notSet<TDetails extends object = object>(type?: Constructor<TDetails>): IIdentity<TDetails> {
        return {
            id: '',
            name: '',
            roles: [],
            details: {} as TDetails,
            isSet: false,
            switching: fixedSwitching,
            isInRole: () => false,
            refresh: () => this.refresh(type)
        };
    }
}
