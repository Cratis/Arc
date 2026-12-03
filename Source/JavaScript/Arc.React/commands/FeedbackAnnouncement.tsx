// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import type { CSSProperties } from 'react';
import type { FeedbackMessage } from '@cratis/arc/localization/catalog';

export function FeedbackAnnouncement({ messages, summary, className, style }: {
    messages: readonly FeedbackMessage[];
    summary?: string;
    className?: string;
    style?: CSSProperties;
}) {
    const visible = new Map(messages.filter(({ text }) => text.trim()).map(message => [JSON.stringify([message.lang, message.text]), message]));
    if (visible.size === 0) return null;
    return <div role='alert' className={className} style={style}>
        {messages.some(message => message.lang && message.text.trim()) && summary && <p>{summary}</p>}
        <ul>{Array.from(visible, ([key, { text, lang }]) => <li key={key} lang={lang}>{text}</li>)}</ul>
    </div>;
}
