import DOMPurify from "dompurify"
import { LinkOutlined } from "@ant-design/icons"
import { Empty, Space, Typography } from "antd"
import { Item } from "models"
import React from "react"

export type FeedItemProps = {
	item: Item
}

const { Link } = Typography

// Images that arrive after the article transition should also appear gently.
function fadeImage({target}: React.SyntheticEvent) {
	if (target instanceof HTMLImageElement && !window.matchMedia('(prefers-reduced-motion: reduce)').matches) {
		target.animate?.([{opacity: 0}, {opacity: 1}], 180)
	}
}

function webUrl(url?: string | null): url is string {
	return !!url && /^https?:\/\//i.test(url)
}

export const FeedItem = ({ item }: FeedItemProps) => {
	const metadata = item.metadata
	const attachments = metadata?.attachments.filter(file => webUrl(file.url)) ?? []
	return <>
		{metadata && <div>
			{metadata.categories.length > 0 && <p>{metadata.categories.join(" · ")}</p>}
			{webUrl(metadata.thumbnail) && <img src={metadata.thumbnail} alt="" loading="lazy" referrerPolicy="no-referrer" />}
		</div>}
		{item.content ? (
			<div onLoadCapture={fadeImage} dangerouslySetInnerHTML={{ __html: DOMPurify.sanitize(item.content, { USE_PROFILES: { html: true } }) }} />
		) : !attachments.length && (
			<Space direction="vertical" align="center">
				<Empty description="This post was empty..." />
				{webUrl(item.link) && <Link href={item.link} target="_blank" rel="noopener noreferrer"><LinkOutlined /> Visit page</Link>}
			</Space>
		)}
		{attachments.length > 0 && <ul aria-label="Attachments">
			{attachments.map(file => <li key={file.url}>
				<Link href={file.url} target="_blank" rel="noopener noreferrer">{file.title || file.mimeType || file.url}</Link>
				{file.size != null && ` · ${file.size.toLocaleString()} bytes`}
				{file.durationSeconds != null && ` · ${file.durationSeconds} s`}
			</li>)}
		</ul>}
		{webUrl(metadata?.comments) && <Link href={metadata.comments} target="_blank" rel="noopener noreferrer">Comments</Link>}
		{metadata?.rights && <p><small>{metadata.rights}</small></p>}
	</>
}
