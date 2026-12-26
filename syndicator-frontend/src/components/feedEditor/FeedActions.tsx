import { feedActions } from "./FeedEditor.module.css"
import React from "react"
import { Space } from "antd"
import { Feed } from "models"
import { FeedDeleteButton } from "./FeedDeleteButton"
import { FeedSyncButton } from "./FeedSyncButton"

export type FeedActionProps = {
	feed: Feed
}

export const FeedActions: React.FC<FeedActionProps> = ({ feed }) => {
	return (
		<Space className={feedActions}>
			<FeedSyncButton iconOnly feed={feed} />
			<FeedDeleteButton iconOnly feed={feed} />
		</Space>
	)
}
