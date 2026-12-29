import { story, unreadDot, storyMedia, excerpt as excerptClass } from "./Reader.module.css"
import React from "react"
import DOMPurify from "dompurify"
import { SoundOutlined, VideoCameraOutlined, PaperClipOutlined } from "@ant-design/icons"
import { mediaKind, webUrl } from "lib/media"
import type { Item } from "models"

const relative = new Intl.RelativeTimeFormat(undefined, { numeric: "auto" })
export function storyDate(date: Date, now: number) {
	const seconds = (date.getTime() - now) / 1000
	if (Math.abs(seconds) < 60) return relative.format(0, "second")
	if (Math.abs(seconds) < 3600) return relative.format(Math.trunc(seconds / 60), "minute")
	if (Math.abs(seconds) < 86400) return relative.format(Math.trunc(seconds / 3600), "hour")
	if (Math.abs(seconds) < 604800) return relative.format(Math.trunc(seconds / 86400), "day")
	return date.toLocaleDateString()
}

export function Story({
	item,
	feed,
	now,
	compact,
	checked,
	disabled,
	selected,
	select
}: {
	item: Item
	feed?: string
	now: number
	compact: boolean
	checked?: boolean
	disabled?: boolean
	selected: boolean
	select: (item: Item) => void
}) {
	const files = item.metadata?.attachments.filter((file) => webUrl(file.url)) ?? []
	const kinds = new Set(files.map(mediaKind))
	const excerpt = React.useMemo(() => {
		if (compact || !item.content) return null
		// Bound the work for long feeds and render only text, never publisher markup.
		const sample = item.content.slice(0, 1024).replace(/<(br|\/p|\/div|\/li)\b/gi, " <$1")
		const fragment = DOMPurify.sanitize(sample, { RETURN_DOM_FRAGMENT: true, ALLOWED_TAGS: [] })
		return fragment?.textContent?.replace(/\s+/g, " ").trim().slice(0, 160)
	}, [compact, item.content])
	const content = (
		<>
			{item.unread && (
				<span className={unreadDot} role="img" aria-label="Unread">
					●{" "}
				</span>
			)}
			{item.starred && (
				<span role="img" aria-label="Starred">
					★{" "}
				</span>
			)}
			{kinds.has("audio") && <SoundOutlined className={storyMedia} aria-label="Audio" title="Audio" />}
			{kinds.has("video") && <VideoCameraOutlined className={storyMedia} aria-label="Video" title="Video" />}
			{kinds.has(null) && <PaperClipOutlined className={storyMedia} aria-label="Attachment" title="Attachment" />}
			{item.unread ? <strong>{item.title}</strong> : item.title}
			<small>
				{feed && <b>{feed} · </b>}
				{item.author && `${item.author} · `}
				<time title={item.datetime.toLocaleString()}>{storyDate(item.datetime, now)}</time>
			</small>
			{excerpt && (
				<span className={excerptClass} data-testid="excerpt" aria-hidden="true">
					{excerpt}
				</span>
			)}
		</>
	)
	if (checked !== undefined)
		return (
			<label className={story}>
				<input
					type="checkbox"
					aria-label={`Select ${item.title}`}
					disabled={disabled || !item.unread}
					checked={item.unread && checked}
					onChange={() => select(item)}
				/>
				<span>{content}</span>
			</label>
		)
	return (
		<button className={story} aria-current={selected} onClick={() => select(item)}>
			{content}
		</button>
	)
}
