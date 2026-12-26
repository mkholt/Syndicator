import React from "react"
import { Link } from "react-router-dom"
import { Tag } from "antd"
import { Feed } from "models"
import { FeedIcon, SyncStatus } from "components"

export type FeedHeaderProps = {
	feed: Feed
}

export const FeedHeader: React.FC<FeedHeaderProps> = ({ feed }) => (
	<div className="feed-summary">
		<FeedIcon feed={feed} />
		<span className="feed-name" title={feed.name}>
			{feed.name}
		</span>
		{feed.disabled && (
			<>
				<Tag>Disabled</Tag>
				<Link to={`/feed/${feed.id}`} onClick={(e) => e.stopPropagation()}>
					View articles
				</Link>
			</>
		)}
		{feed.url === null ? <small>Webhook</small> : <SyncStatus status={feed.status} compact />}
	</div>
)
