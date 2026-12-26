import { summary, name as feedName } from "./FeedEditor.module.css"
import React from "react"
import { Link } from "react-router-dom"
import { Tag } from "antd"
import { Feed } from "models"
import { FeedIcon, SyncStatus } from "components"

export type FeedHeaderProps = {
	feed: Feed
}

export const FeedHeader: React.FC<FeedHeaderProps> = ({ feed }) => (
	<div className={summary}>
		<FeedIcon feed={feed} />
		<span className={feedName} data-testid="feed-name" title={feed.name}>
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
