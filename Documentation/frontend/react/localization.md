# Localization in React

Pass a [locale store](../core/localization.md) to `<Arc>` to share the active UI language between components and Arc clients. No initialization effect or header callback is needed.

```tsx
import { createLocale, defineTranslations } from '@cratis/arc/localization';
import { Arc, useLocale, useTranslation } from '@cratis/arc.react';

const translations = defineTranslations('en', { name: 'Name' }, {
    nb: { name: 'Navn' },
});
const locale = createLocale({ catalogue: translations, storageKey: 'ui-language' });

function Profile() {
    const selection = useLocale();
    const text = useTranslation(translations);
    return (
        <>
            <select aria-label="Language" value={selection?.locale} onChange={event => selection?.setLocale(event.target.value)}>
                <option value="en" lang="en">English</option>
                <option value="nb" lang="nb">Norsk bokmål</option>
            </select>
            <label>{text.name}<input name="name" /></label>
        </>
    );
}

export function App() {
    return <Arc locale={locale}><Profile /></Arc>;
}
```

Place any UI providers that consume Arc's locale inside `<Arc>`. Library adapters can read `ArcContext.locale`, which contains `locale`, `supported`, `formatLocale`, and `setLocale`. If the provider didn't configure localization, both that context member and `useLocale()` return `undefined`, and `useTranslation()` uses the catalogue fallback.

`<Arc locale={…}>` also accepts stable `LocaleOptions`. Keep the store or options reference stable across renders. Locale changes refresh query results and re-establish live subscriptions instead of remounting the app, so input values and local React state are preserved. A localized root sets `<html lang>` and restores the previous value when removed. A document has only one language; keep independently localized roots in separate documents if their document languages matter.

Each localized Arc root has a child of the application's DI container. Queries from an injected `IQueryProvider` and proxies injected into MVVM view models use that root's locale and headers. To create a proxy explicitly, inject `ArcClientFactory` from `@cratis/arc.react` and call its `create(ProxyType)` method. Browser roots and roots without a locale still configure the global transport and identity fallback for unscoped clients. A root never sets `Globals.locale`, and localized server renders do not change global settings.

## Translate with ICU catalogs

Pass a `catalogRegistry` from `@cratis/arc/localization/catalog` in the locale options. Read `useLocale()?.t?.('profile.greeting', { name })` in React to subscribe to translation changes, or inject `LocaleService` from `@cratis/arc/localization` in TypeScript to call `t` against the current snapshot. Use `setLanguage(tag)` to await a change. It publishes the selected language and its loaded messages together, returning `false` if the language is unsupported, its catalog fails to load, or a newer supported request supersedes it. The existing `setLocale(tag)` remains a fire-and-forget action.

Set `initialLocale` for a choice supplied by your app or the user's profile. Otherwise the store checks the culture cookie (if enabled), the saved guest choice, and the serialized server locale, in that order. If none matches, it checks the browser language if detection is enabled, then uses the default. `onChange(tag)` receives the matched tag after a user-initiated change, so apps can save it to a profile.

## Translate Cratis Components

Once [`cratis-l10n build`](../core/localization.md#generate-catalog-loaders-for-an-app) has generated the loaders, register `packLoaders.components` in its own catalog registry. Pass the translator for the active UI language as `value.catalog` on `CratisComponentsProvider`:

```tsx
import { createCatalogRegistry } from '@cratis/arc/localization/catalog';
import { CratisComponentsProvider } from '@cratis/components';
import { packLoaders } from './generated/localization-loaders';

const componentsCatalogs = createCatalogRegistry({
    default: 'en',
    catalog: [packLoaders.components],
});
const locale = 'nb-NO';
const catalog = await componentsCatalogs.load(locale);

export function LocalizedApp() {
    return (
        <CratisComponentsProvider value={{ locale, catalog }}>
            <App />
        </CratisComponentsProvider>
    );
}
```

A regional tag such as `nb-NO` can use the `nb` pack. When the UI language changes, load the translator for the new tag and pass both the tag and translator to the provider. Components uses its English text for any message not supplied by the catalog.

## Hydrate a server-rendered language

Create a fresh store for each request. In cookie mode, supply the raw `Cookie` and `Accept-Language` headers. Arc tries `.AspNetCore.Culture` before `Accept-Language` and ignores a malformed, repeated, or unsupported cookie. Client changes write the selected tag to `.AspNetCore.Culture` with `Path=/`, `SameSite=Lax`, a one-year lifetime, and `Secure` on HTTPS. Send cookie-varying pages with `Cache-Control: no-store, private` and an appropriate `Vary` header.

```ts
// On the server, before rendering <Arc locale={serverLocale}>.
const options = { supported: ['en', 'nb'], cookie: true, detectBrowserLanguage: true };
const serverLocale = createLocale({ ...options, request: { cookieHeader, acceptLanguage } });
await serverLocale.ready;
const snapshot = JSON.stringify(serverLocale.getServerSnapshot());

// In the browser, before hydrating <Arc locale={clientLocale}>.
const clientLocale = createLocale({ ...options, hydration: JSON.parse(snapshot) });
await clientLocale.ready;
```

Transfer the serialized snapshot using your framework's safe hydration data mechanism. Use the same supported languages and catalog configuration on both sides. Hydration uses the server locale for the initial markup. After hydration, any supported app or saved choice takes priority; the server locale still wins over client detection.

Fetch paths automatically use the active language unless a callback overrides it. Native stream handshakes use a locale hint instead of a custom header; see [observable transports](queries/observable-query-multiplexing.md) and the [header callback](arc.md#http-headers-callback).

## Keep command feedback current

`CommandForm` formats retained validation results against the current Arc root. Set `validationDescriptors` on the form or `CommandFormDefaults` to map application descriptors to IDs in that root's catalogs. When the language changes, framework feedback is reformatted, including replies to submissions sent before the change. Switching language does not clear errors, reset inputs, validate the form, or submit it again.

For dialogs and toasts, keep the command result in React or MVVM state and render `CommandFeedback` from `@cratis/arc.react/commands` inside the localized root. Pass the same descriptor mappings and supply the same field titles via `fieldContext` if the feedback should match the form's field wording. The component announces a localized summary separately from any preserved foreign-language detail. For custom rendering, use `useCommandFeedbackFormatter(descriptors)`, not `result.message`; it subscribes to the locale and returns the display text and optional language tag.

Built-in fields and summaries apply the `lang` attribute to foreign-language text. Custom `fieldContainerComponent` or `errorDisplayComponent` implementations receive `errorLanguage`; apply it to the error text, not the surrounding form controls. A custom `validationSummaryComponent` can use `feedback` and `refusalSummary` when supplied to separate the localized introduction from language-tagged details.
