# Localization in Arc clients

Use `@cratis/arc/localization` to define translation packs and create a locale store. The package does not depend on React.

```typescript
import { createLocale, defineTranslations } from '@cratis/arc/localization';

export const translations = defineTranslations('en', {
    form: { name: 'Name', submit: 'Save' },
}, {
    nb: { form: { name: 'Navn', submit: 'Lagre' } },
});

export const locale = createLocale({ catalogue: translations, storageKey: 'ui-language' });

locale.setLocale('nb');
const labels = translations.forLocale(locale.getSnapshot().locale);
```

The fallback pack defines the read-only shape, including nested objects and arrays. Other packs must provide the same keys and value kinds. `forLocale()` checks the canonical tag, then its parents (for example, `nb-NO` → `nb`), and then the fallback pack.

`createLocale()` defaults to `en` (or the catalogue fallback). Pass `supported` explicitly or infer supported locales from a catalogue. `defaultLocale` selects the initial language; `fallbackLocale` defaults to the catalogue fallback or the default, and both must be supported. `formatLocale` follows the active UI locale unless you pin it separately for `Intl` formatting.

`getSnapshot()` returns `{ locale, supported, formatLocale }`. `subscribe(listener)` returns an unsubscribe function. `setLocale(tag)` canonicalizes a supported tag and notifies listeners only when the selection changes. If you supply `storageKey`, the store remembers the selection and listens for changes from other tabs while subscribed. Blocked storage does not prevent an in-memory switch. A valid saved selection wins over opt-in `detectBrowserLanguage: true`, then the default. `getServerSnapshot()` always returns the configured default, independent of saved browser preferences.

## Send the language to Arc

For plain clients, bind a store with `command.setRequestDefaults({ locale })` or `query.setRequestDefaults({ locale })`. You can also set `Globals.locale = locale` once at browser bootstrap to opt bare clients into a shared store. Never put a per-user locale in `Globals` on the server; create and bind a separate store per request. For React applications, pass the store to [the Arc provider](../react/localization.md).

Commands, query fetches, observable snapshots, polling, and SSE hub control requests read the current locale and send `Accept-Language`. Explicit values from `httpHeadersCallback` or `setHttpHeadersCallback()` replace the automatic value regardless of casing; a per-client callback wins over the configured callback. Arc retains its own reserved headers. Set `httpHeadersCallback` on `<Arc>` or pass it to `setRequestDefaults()` to configure client defaults. Without client-scoped defaults, command execution and validation, polling, and SSE hub control requests also use `Globals.httpHeadersCallback`. Plain query fetches and observable snapshots inherit only the locale from `Globals`.

Native WebSocket and EventSource can't attach custom headers. Arc reserves `_cratisUiCulture` as the transport selector for UI culture on native stream URLs. Arc adds it only when a locale store is configured and there is a single valid tag to send. Honoring the selector requires the .NET request culture resolver. The resolver uses it only when server localization is configured and the tag is a supported culture. An explicit `Accept-Language` preference list is sent on fetch requests but isn't serialized into a stream URL. No other header is copied into stream URLs. A running observable subscription reopens for the new locale and retains its unsubscribe handle.
