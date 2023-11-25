import React from "react"
import { Feed } from "models"
import { useFeedSync } from "hooks"
import { Button, Tooltip } from "antd"
import { SyncOutlined } from "@ant-design/icons"

export type FeedSyncButtonProps = {
	feed: Feed
	iconOnly?: boolean
}

export const FeedSyncButton: React.FC<FeedSyncButtonProps> = ({ feed, iconOnly }) => {
	const [syncing, setSyncing] = React.useState(false)
	const [onSync, contextHolder] = useFeedSync(feed, setSyncing)

	return (
		<>
			{contextHolder}
			<Tooltip title="Sync feed">
				{iconOnly ? (
					<SyncOutlined spin={syncing} onClick={onSync} />
				) : (
					<Button htmlType="button" onClick={onSync} icon={<SyncOutlined spin={syncing} />} disabled={syncing}>
						Sync
					</Button>
				)}
			</Tooltip>
		</>
	)
}