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
		<>
			<Space>
				<FeedSyncButton iconOnly feed={feed} />
				<FeedDeleteButton iconOnly feed={feed} />
			</Space>
		</>
	)
}
