import React from "react"
import { Space } from "antd"
import { Feed } from "models"
import { FeedIcon, SyncStatus } from "components"

export type FeedHeaderProps = {
	feed: Feed
}

export const FeedHeader: React.FC<FeedHeaderProps> = ({ feed }) => (
	<Space>
		<FeedIcon feed={feed} />
		{feed.name}
		{feed.url === null ? <small>Webhook</small> : <SyncStatus status={feed.status} compact />}
	</Space>
)