import React from "react"
import { Link } from "react-router-dom"
import { Space, Tag } from "antd"
import { Feed } from "models"
import { FeedIcon, SyncStatus } from "components"

export type FeedHeaderProps = {
	feed: Feed
}

export const FeedHeader: React.FC<FeedHeaderProps> = ({ feed }) => (
	<Space>
		<FeedIcon feed={feed} />
		{feed.name}
		{feed.disabled && <><Tag>Disabled</Tag><Link to={`/feed/${feed.id}`} onClick={e => e.stopPropagation()}>View articles</Link></>}
		<SyncStatus status={feed.status} compact />
	</Space>
)