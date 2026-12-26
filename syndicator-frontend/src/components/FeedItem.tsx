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

export const FeedItem = ({ item }: FeedItemProps) => {
	return (
		item.content ? (
			<div onLoadCapture={fadeImage} dangerouslySetInnerHTML={{ __html: DOMPurify.sanitize(item.content, { USE_PROFILES: { html: true } }) }} />
		) : (
			<Space direction="vertical" align="center">
				<Empty description="This post was empty..." />
				{item.link ? (
					<Typography>
						<Link href={item.link} target="_blank" rel="noreferer"><LinkOutlined /> Visit page</Link>
					</Typography>
				) : (<></>)}
			</Space>
		)
	)
}
