// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { buildHttpHeaders, globalTransportDefaults, jsonRequestHeaders } from '../buildHttpHeaders.js';
import { replyLanguage } from '../localization/requestLocale.js';
import { reportReplyLanguage } from '../localization/localizationDiagnostics.js';
import type { RequestDefaults } from '../RequestDefaults.js';
import { ICommand, PropertyChanged } from './ICommand.js';
import { CommandResult } from "./CommandResult.js";
import { CommandValidator } from './CommandValidator.js';
import { beginCommandExecution } from './CommandExecutionState.js';
import { Constructor, JsonSerializer } from '@cratis/fundamentals';
import { Globals } from '../Globals.js';
import { joinPaths } from '../joinPaths.js';
import { UrlHelpers } from '../UrlHelpers.js';
import { GetHttpHeaders } from '../GetHttpHeaders.js';
import { PropertyDescriptor } from '../reflection/PropertyDescriptor.js';
import { SliceLocation } from '../reflection/SliceLocation.js';
import { ValidationResult } from '../validation/ValidationResult.js';
import { ValidationResultSeverity } from '../validation/ValidationResultSeverity.js';
import { ValidationResultReason } from '../validation/ValidationResultReason.js';
import { ValidationResultReasonDetail } from '../validation/ValidationResultReasonDetail.js';

type Callback = {
    callback: WeakRef<PropertyChanged>;
    thisArg: WeakRef<object>;
}

/**
 * Represents an implementation of {@link ICommand} that works with HTTP fetch.
 * Missing required properties produce a {@link ValidationResultReason.Rule} result with
 * {@link ValidationResultReasonDetail.Required}, without contacting the server.
 */
export abstract class Command<TCommandContent = object, TCommandResponse = object> implements ICommand<TCommandContent, TCommandResponse> {
    /**
     * Gets the {@link SliceLocation} of the command. Generated proxies override it with the location resolved from the backend namespace.
     */
    static readonly sliceLocation: SliceLocation = SliceLocation.empty;

    private _microservice: string;
    private _apiBasePath: string;
    private _origin: string;
    private _httpHeadersCallback?: GetHttpHeaders;
    private _requestDefaults?: RequestDefaults;
    abstract readonly route: string;
    /* eslint-disable @typescript-eslint/no-explicit-any */
    readonly validation?: CommandValidator<any>;
    /* eslint-enable @typescript-eslint/no-explicit-any */
    readonly roles: string[] = [];
    /** Inclusive minimum blocking severity declared by a model-bound command proxy. */
    readonly blockOnValidationSeverity?: ValidationResultSeverity;
    abstract readonly propertyDescriptors: PropertyDescriptor[];
    abstract get requestParameters(): string[];

    private _initialValues: object = {};
    private _hasChanges = false;
    private _callbacks: Callback[] = [];

    /**
     * Initializes a new instance of the {@link Command<,>} class.
     * @param _responseType Type of response.
     * @param _isResponseTypeEnumerable Whether or not the response type is enumerable.
     */
    constructor(readonly _responseType: Constructor = Object, readonly _isResponseTypeEnumerable: boolean) {
        this._microservice = Globals.microservice ?? '';
        this._apiBasePath = Globals.apiBasePath ?? '';
        this._origin = Globals.origin ?? '';
    }

    /** @inheritdoc */
    setMicroservice(microservice: string) {
        this._microservice = microservice;
    }

    /** @inheritdoc */
    setApiBasePath(apiBasePath: string): void {
        this._apiBasePath = apiBasePath;
    }

    /** @inheritdoc */
    setOrigin(origin: string): void {
        this._origin = origin;
    }

    /** @inheritdoc */
    setHttpHeadersCallback(callback: GetHttpHeaders): void {
        this._httpHeadersCallback = callback;
    }

    /** @inheritdoc */
    setRequestDefaults(defaults: RequestDefaults): void {
        this._requestDefaults = defaults;
    }

    /** @inheritdoc */
    async execute(allowedSeverity?: ValidationResultSeverity, ignoreWarnings?: boolean): Promise<CommandResult<TCommandResponse>> {
        const finishExecution = beginCommandExecution(this);
        try {
            const clientValidationErrors = this.validation?.validate(this) || [];
            const filteredClientErrors = this.filterValidationResultsBySeverity(clientValidationErrors, allowedSeverity, ignoreWarnings);
            if (filteredClientErrors.length > 0) {
                return CommandResult.validationFailed(filteredClientErrors) as CommandResult<TCommandResponse>;
            }

            const validationErrors = this.validateRequiredProperties();
            const filteredRequiredErrors = this.filterValidationResultsBySeverity(validationErrors, allowedSeverity, ignoreWarnings);
            if (filteredRequiredErrors.length > 0) {
                return CommandResult.validationFailed(filteredRequiredErrors) as CommandResult<TCommandResponse>;
            }

            const actualRoute = this.resolveRoute();

            const submittedValues = this.captureCurrentValues();
            const result = await this.performRequest(actualRoute, 'Command not found at route', 'Error during server call', { allowedSeverity, ignoreWarnings });
            if (result.isSuccess) {
                this._initialValues = submittedValues;
                this.updateHasChanges();
            }
            return result;
        } finally {
            finishExecution();
        }
    }

    /** @inheritdoc */
    async validate(): Promise<CommandResult<TCommandResponse>> {
        const clientValidationErrors = this.validation?.validate(this) || [];
        const filteredClientErrors = this.filterValidationResultsBySeverity(clientValidationErrors);
        if (filteredClientErrors.length > 0) {
            return CommandResult.validationFailed(filteredClientErrors) as CommandResult<TCommandResponse>;
        }

        const validationErrors = this.validateRequiredProperties();
        const filteredRequiredErrors = this.filterValidationResultsBySeverity(validationErrors);
        if (filteredRequiredErrors.length > 0) {
            return CommandResult.validationFailed(filteredRequiredErrors) as CommandResult<TCommandResponse>;
        }

        const actualRoute = `${this.resolveRoute()}/validate`;
        const result = await this.performRequest(actualRoute, 'Command validation endpoint not found at route', 'Error during validation call');
        if (result.isSuccess && clientValidationErrors.length > 0) {
            return Object.assign(result, { validationResults: [...result.validationResults, ...clientValidationErrors] });
        }
        return result;
    }

    /** @inheritdoc */
    validateClientSide(): CommandResult<TCommandResponse> {
        const clientValidationErrors = this.validation?.validate(this) || [];
        const filteredClientErrors = this.filterValidationResultsBySeverity(clientValidationErrors);
        if (filteredClientErrors.length > 0) {
            return CommandResult.validationFailed(filteredClientErrors) as CommandResult<TCommandResponse>;
        }

        const validationErrors = this.validateRequiredProperties();
        const filteredRequiredErrors = this.filterValidationResultsBySeverity(validationErrors);
        if (filteredRequiredErrors.length > 0) {
            return CommandResult.validationFailed(filteredRequiredErrors) as CommandResult<TCommandResponse>;
        }

        const advisoryResults = [...clientValidationErrors, ...validationErrors];
        if (advisoryResults.length === 0) {
            return CommandResult.empty as CommandResult<TCommandResponse>;
        }

        return new CommandResult({
            ...CommandResult.empty,
            correlationId: CommandResult.empty.correlationId.toString(),
            validationResults: advisoryResults,
            response: null
        }, Object, false) as CommandResult<TCommandResponse>;
    }

    private resolveRoute(): string {
        if (this.requestParameters && this.requestParameters.length > 0) {
            const payload = this.buildPayload();
            return UrlHelpers.replaceRouteParameters(this.route, payload).route;
        }
        return this.route;
    }

    private buildPayload(): object {
        const payload = {};
        this.propertyDescriptors.forEach(propertyDescriptor => {
            const property = propertyDescriptor.name;
            payload[property] = this[property];
        });
        return payload;
    }

    private validateRequiredProperties(): ValidationResult[] {
        const validationErrors: ValidationResult[] = [];
        this.propertyDescriptors.forEach(propertyDescriptor => {
            if (!propertyDescriptor.isOptional && !this.requestParameters.includes(propertyDescriptor.name)) {
                const value = this[propertyDescriptor.name];
                if (value === undefined || value === null) {
                    validationErrors.push(new ValidationResult(
                        ValidationResultSeverity.Error,
                        `${propertyDescriptor.name} is required`,
                        [propertyDescriptor.name],
                        null,
                        ValidationResultReason.Rule,
                        ValidationResultReasonDetail.Required,
                        { field: propertyDescriptor.name }
                    ));
                }
            }
        });
        return validationErrors;
    }

    private filterValidationResultsBySeverity(validationResults: ValidationResult[], allowedSeverity?: ValidationResultSeverity, ignoreWarnings?: boolean): ValidationResult[] {
        if (this.blockOnValidationSeverity !== undefined) {
            const effectiveAllowed = Math.min(allowedSeverity ?? ValidationResultSeverity.Error, this.blockOnValidationSeverity - 1);
            return validationResults.filter(result => result.severity === ValidationResultSeverity.Unknown || result.severity > effectiveAllowed);
        }
        if (ignoreWarnings === true) {
            return validationResults.filter(result => result.severity === ValidationResultSeverity.Error);
        }
        if (allowedSeverity === undefined) {
            return validationResults.filter(result => result.severity === ValidationResultSeverity.Error);
        }
        return validationResults.filter(result => result.severity > allowedSeverity);
    }

    private currentExpectedRehearsal(): string | undefined {
        const defaults = this._requestDefaults;
        return defaults?.expectedRehearsal ? defaults.expectedRehearsal() : Globals.expectedRehearsal;
    }

    private buildHeaders(
        expectedRehearsal: string | undefined,
        allowedSeverity?: ValidationResultSeverity,
        ignoreWarnings?: boolean,
    ): Record<string, string> {
        const headers = jsonRequestHeaders(this._microservice);

        if (allowedSeverity !== undefined) {
            headers['X-Allowed-Severity'] = allowedSeverity.toString();
        }

        if (ignoreWarnings === true) {
            headers['X-Ignore-Warnings'] = 'true';
        }

        if (expectedRehearsal) {
            headers['x-cratis-expected-rehearsal'] = expectedRehearsal;
        }

        return buildHttpHeaders(this._requestDefaults ?? globalTransportDefaults, this._httpHeadersCallback, headers);
    }

    private async performRequest(
        route: string,
        notFoundMessage: string,
        errorMessage: string,
        options: { allowedSeverity?: ValidationResultSeverity; ignoreWarnings?: boolean } = {}
    ): Promise<CommandResult<TCommandResponse>> {
        const payload = this.buildPayload();
        const expectedRehearsal = this.currentExpectedRehearsal();
        const headers = this.buildHeaders(expectedRehearsal, options.allowedSeverity, options.ignoreWarnings);
        const actualRoute = joinPaths(this._apiBasePath, route);
        const url = UrlHelpers.createUrlFrom(this._origin, this._apiBasePath, actualRoute);

        try {
            const response = await fetch(url, {
                method: 'POST',
                headers,
                body: JsonSerializer.serialize(payload)
            });

            if (response.status === 404) {
                return CommandResult.failed([`${notFoundMessage} '${actualRoute}'`]) as CommandResult<TCommandResponse>;
            }

            if (response.status === 409) {
                const mismatch = await this.readRehearsalMismatch(response);
                if (mismatch) {
                    return CommandResult.failed([
                        `The page was loaded in ${expectedRehearsal ?? 'another rehearsal'}, but the command would run in ${mismatch.effective}. It was not run. Reload the page.`
                    ]) as CommandResult<TCommandResponse>;
                }
            }

            reportReplyLanguage(headers, response);
            const language = replyLanguage(response.headers?.get('Content-Language'));
            const result = await response.json();
            return new CommandResult(result, this._responseType, this._isResponseTypeEnumerable, language);
        } catch (ex) {
            return CommandResult.failed([`${errorMessage}: ${ex}`]) as CommandResult<TCommandResponse>;
        }
    }

    private async readRehearsalMismatch(response: Response): Promise<{ effective: string } | undefined> {
        try {
            const body = await response.clone().json();
            return body?.refusal === 'rehearsal-mismatch' ? { effective: String(body.effective) } : undefined;
        } catch {
            return undefined;
        }
    }

    /** @inheritdoc */
    clear(): void {
        this.propertyDescriptors.forEach(propertyDescriptor => {
            const property = propertyDescriptor.name;
            this[property] = undefined;
        });
        this._initialValues = {};
        this._hasChanges = false;
    }

    /** @inheritdoc */
    setInitialValues(values: TCommandContent) {
        this.propertyDescriptors.forEach(propertyDescriptor => {
            const property = propertyDescriptor.name;
            if (Object.prototype.hasOwnProperty.call(values, property)) {
                this._initialValues[property] = values[property];
                this[property] = values[property];
            }
        });
        this.updateHasChanges();
    }

    /** @inheritdoc */
    setInitialValuesFromCurrentValues() {
        this._initialValues = this.captureCurrentValues();
        this.updateHasChanges();
    }

    private captureCurrentValues(): object {
        const values = {};
        this.propertyDescriptors.forEach(propertyDescriptor => {
            const property = propertyDescriptor.name;
            if (property in this) {
                values[property] = this[property];
            }
        });
        return values;
    }

    /** @inheritdoc */
    revertChanges(): void {
        this.propertyDescriptors.forEach(propertyDescriptor => {
            const property = propertyDescriptor.name;
            this[property] = this._initialValues[property];
        });
    }

    /** @inheritdoc */
    get hasChanges() {
        return this._hasChanges;
    }

    /** @inheritdoc */
    propertyChanged(property: string) {
        this.updateHasChanges();

        this._callbacks.forEach(callbackContainer => {
            const callback = callbackContainer.callback.deref();
            const thisArg = callbackContainer.thisArg.deref();
            if (callback && thisArg) {
                callback.call(thisArg, property);
            } else {
                this._callbacks = this._callbacks.filter(_ => _.callback !== callbackContainer.callback);
            }
        });
    }

    /** @inheritdoc */
    onPropertyChanged(callback: PropertyChanged, thisArg: object) {
        if (this._callbacks.some(_ => _.callback.deref() === callback && _.thisArg.deref() === thisArg)) {
            return;
        }

        this._callbacks.push({
            callback: new WeakRef(callback),
            thisArg: new WeakRef(thisArg)
        });
    }

    private updateHasChanges() {
        this._hasChanges = this.propertyDescriptors.some(propertyDescriptor => {
            const property = propertyDescriptor.name;
            return this[property] !== this._initialValues[property];
        });
    }
}
