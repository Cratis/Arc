---
title: Cratis Arc React availability for navigation and screens
description: Hide navigation, screens and parts of your React app that are unavailable to the current tenant or user, and show them again live when that changes.
---

Availability decides whether a part of the application exists for the current tenant or user. Where [identity](identity.md) and `RequireRole` decide what a user may do, `AvailabilityProvider` and `RequireAvailable` decide what is offered at all, and update without a reload. They read the [availability query](../../backend/csharp/availability.md#read-availability-on-the-client) of the server, which reports what is not available now and again each time that changes.

The server enforces availability regardless. These components only stop the client offering what it would refuse.

## Provide availability

Turn it on where you mount `Arc`. A host that does not use availability leaves it off, and then everything is available and the server is not asked.

```tsx
import { Arc } from '@cratis/arc.react';

export const App = () => (
    <Arc microservice="fleet" availability>
        <Routes />
    </Arc>
);
```

`AvailabilityProvider` from `@cratis/arc.react/availability` still works and does the same thing; `<Arc availability>` is the same provider without a second wrapper.

Until the first decision arrives nothing is reported as available, so a part is never shown before the client has been told it may be. If a later update fails, the last decision stays in force: a failure to decide is not a denial.

## Navigate the tree

The proxy generator describes the application as a tree of modules, features, sub-features and slices, with the commands and read models as its leaves. Pass it to `useAvailability` and read the value you need. There is nothing to call, and the component renders again when availability changes.

```tsx
import { useAvailability } from '@cratis/arc.react/availability';
import { availability as shape } from './generated/availability';

export const Packages = () => {
    const availability = useAvailability(shape);

    return (
        <>
            {availability.Fleet.isAvailable && <NavSection />}
            {availability.Fleet.Commercial.Packages.Registering.isAvailable && <RegisterButton />}
            <Button disabled={!availability.Fleet.Commercial.Packages.Registering.RegisterPackage.isAvailable} />
            {!availability.Fleet.Commercial.isAvailable && <p>{availability.Fleet.Commercial.reason}</p>}
        </>
    );
};
```

Every node has `isAvailable`, and `reason` (`NotAvailable` or `Suspended`) when it is not. A command or read model answers for itself. A module, feature, sub-feature or slice is available when at least one part below it is, so a level that is gated or suspended on the server reads as unavailable because nothing below it can be used. The server does not list levels: the client reads them from the parts it lists.

`isAvailable` and `reason` are reserved names; a level or part cannot be called that. The tree is built again only when availability changes, so it is safe to pass to `useMemo` and `React.memo`.

## Hide a screen or a part

`RequireAvailable` shows its children only while the part is available. A part is either the full name of a command or read model on the server, or a generated proxy: a proxy is matched by the slice it belongs to.

```tsx
import { RequireAvailable } from '@cratis/arc.react/availability';
import { QualityScores } from './QualityScores';

export const DataQualityScreen = () => (
    <RequireAvailable part={QualityScores} whileLoading={<Spinner />} unavailable={<NotAvailable />}>
        <QualityScoresTable />
    </RequireAvailable>
);
```

`Spinner` and `NotAvailable` stand for your application's UI. Both slots are optional and default to nothing. Add `suspended` to show something else while an operator has suspended the part, for example "Back soon"; it defaults to the `unavailable` content.

## Ask for the data a part is about

A gate can depend on the data, for example one vessel. Give `RequireAvailable` the arguments and the server answers for exactly that, with the same gate it uses when the command or query runs:

```tsx
export const DockVessel = ({ vesselId }: { vesselId: string }) => (
    <RequireAvailable part={DockVesselCommand} args={{ vesselId }} unavailable={<NotAvailable />} suspended={<BackSoon />}>
        <DockForm vesselId={vesselId} />
    </RequireAvailable>
);
```

`part` is a generated proxy: every generated command and query proxy declares the part it is as `static part`, so there are no strings to keep in step. Arguments are named like the properties of the command or query, and they only decide availability; they grant nothing. Until the server has answered, nothing is shown.

In code, `useIsAvailable(part, args?)` returns a `PartAvailability` with `isAvailable`, `isNotAvailable`, `isSuspended`, `reason` and `isKnown`. Outside React, `await askAvailability(part, args)` asks once. Both ask again when the availability of the context changes.

```tsx
const availability = useIsAvailable(DockVesselCommand, { vesselId });
if (availability.isSuspended) {
    // The part comes back when the suspension is lifted.
}
```

## Filter navigation

`useAvailableItems` keeps the navigation entries whose part is available and updates when that changes. An entry without a part is always kept.

```tsx
import { AvailabilityPart } from '@cratis/arc/availability';
import { useAvailableItems } from '@cratis/arc.react/availability';
import { QualityScores } from './QualityScores';

interface Entry {
    title: string;
    path: string;
    part?: AvailabilityPart;
}

const entries: Entry[] = [
    { title: 'Home', path: '/' },
    { title: 'Data quality', path: '/quality', part: QualityScores }
];
const partOf = (entry: Entry) => entry.part;

export const Navigation = () => {
    const available = useAvailableItems(entries, partOf);
    return <nav>{available.map(entry => <a key={entry.path} href={entry.path}>{entry.title}</a>)}</nav>;
};
```

Declare the entries and `partOf` outside the component, or memoize them, so the filtered list is not recomputed on every render.

Use `useAvailability()` for a decision in code. It returns an `Availability` with `isAvailable(part)` and `filter(items, partOf)`.

## Read the reason on a result

A command or query result tells "not available for you" apart from "not allowed":

```tsx
import { isNotAvailable } from '@cratis/arc/availability';

const result = await command.execute();
if (result.isNotAvailable) {
    // The part is not available to this tenant or user.
}
if (result.isRetryable) {
    // The server could not decide. The same request can succeed when retried.
}

const queryResult = await query.perform();
if (isNotAvailable(queryResult)) {
    // The part is not available.
}
```

`CommandResult` has `isNotAvailable`, `onNotAvailable(callback)`, `isSuspended`, `onSuspended(callback)` and `isRetryable`. A part an operator suspended is `Suspended`, never `NotAvailable`; use `isSuspended(result)` from `@cratis/arc/availability` for a query result. Query results carry `authorizationFailureReason` and `isRetryable`; use `isNotAvailable(result)` to read them. A not available result is also unauthorized, so `onUnauthorized` still runs.
