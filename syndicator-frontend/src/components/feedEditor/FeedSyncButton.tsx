import React from "react"
import type { Feed, SyncStatus } from "models"
import { useAction } from "hooks"
import { Button, Tooltip } from "antd"
import { SyncOutlined } from "@ant-design/icons"
import { useQueryClient } from "@tanstack/react-query"

export type FeedSyncButtonProps = {
	feed: Feed
	iconOnly?: boolean
}

export const FeedSyncButton: React.FC<FeedSyncButtonProps> = ({ feed, iconOnly }) => {
	const [syncing, setSyncing] = React.useState(false)
	const [action, contextHolder] = useAction()
	const queryClient = useQueryClient()

	const startSync = React.useCallback(async (e: React.MouseEvent) => {
		e.stopPropagation()
		setSyncing(true)
		
		await action({
			path: `sync/feed/${feed.id}`,
			method: "PUT",
			messages: {
				success: "Feed synchronized",
				error: "An error occurred synchronizing",
				loading: "Syncing feed"
			},
			onResult: onSyncResult
		})

		queryClient.invalidateQueries({ queryKey: ["feeds"] })

		setSyncing(false)
	}, [feed, action, queryClient])

	return (
		<>
			{contextHolder}
			<Tooltip title="Sync feed">
				{iconOnly ? (
					<SyncOutlined spin={syncing} onClick={startSync} />
				) : (
					<Button htmlType="button" onClick={startSync} icon={<SyncOutlined spin={syncing} />} disabled={syncing}>
						Sync
					</Button>
				)}
			</Tooltip>
		</>
	)
}

export const isSyncStatus = (r: unknown): r is SyncStatus => !!(r as SyncStatus)?.syncTime && !!(r as SyncStatus)?.feedId

const onSyncResult = (result: unknown) => {
	console.dir(result)
	if (!isSyncStatus(result)) {
		console.error("Unexpected value from server")
		return "Unexpected value"
	}

	if (!result.status) {
		return result.error
	}

	return undefined
}