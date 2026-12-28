import React from "react"
import type { Feed, SyncStatus } from "models"
import { useAction } from "hooks"
import { Button, Tooltip } from "antd"
import { SyncOutlined } from "@ant-design/icons"
import { useQueryClient } from "@tanstack/react-query"

export type FeedSyncButtonProps = {
	feed: Feed
	iconOnly?: boolean
	compact?: boolean
}

export const FeedSyncButton: React.FC<FeedSyncButtonProps> = ({ feed, iconOnly, compact }) => {
	const label = feed.status?.status === false ? "Retry sync" : "Sync"
	const [syncing, setSyncing] = React.useState(false)
	const [action, contextHolder] = useAction()
	const queryClient = useQueryClient()

	const startSync = React.useCallback(
		async (e: React.MouseEvent) => {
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

			queryClient.invalidateQueries()

			setSyncing(false)
		},
		[feed, action, queryClient]
	)

	if (feed.url === null) return null
	return (
		<>
			{contextHolder}
			<Tooltip title={compact ? label : "Sync feed"}>
				{iconOnly ? (
					<SyncOutlined spin={syncing} onClick={startSync} />
				) : (
					<Button
						aria-label={label}
						htmlType="button"
						onClick={startSync}
						icon={<SyncOutlined spin={syncing} />}
						disabled={syncing}
					>
						{!compact && label}
					</Button>
				)}
			</Tooltip>
		</>
	)
}

type SyncResult = Pick<SyncStatus, "feedId" | "status"> & { error?: string | null }

export const isSyncStatus = (r: unknown): r is SyncResult =>
	typeof r === "object" &&
	r !== null &&
	"feedId" in r &&
	typeof r.feedId === "number" &&
	"status" in r &&
	typeof r.status === "boolean" &&
	(!("error" in r) || r.error == null || typeof r.error === "string")

export const onSyncResult = (result: unknown): string | undefined => {
	if (!isSyncStatus(result)) {
		console.error("Unexpected value from server")
		return "Unexpected value"
	}

	if (!result.status) {
		return result.error?.trim() || "Feed synchronization failed"
	}

	return undefined
}
