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

`<Arc locale={…}>` also accepts stable `LocaleOptions`. Keep the store or options reference stable across renders. Locale changes refresh query results and re-establish live subscriptions instead of remounting the app, so input values and local React state are preserved. Specify localization on the Arc root that owns the document: it sets `<html lang>` and restores the previous value when removed. A document only has one language; use one document-owning localized `<Arc>` root per page. Locale stores are scoped to their provider; transport settings are still shared as before. In SSR, create a store per request and use the same default locale on the server and client.

Fetch paths automatically use the active language unless a callback overrides it. Native stream handshakes use a locale hint instead of a custom header; see [observable transports](queries/observable-query-multiplexing.md) and the [header callback](arc.md#http-headers-callback).
