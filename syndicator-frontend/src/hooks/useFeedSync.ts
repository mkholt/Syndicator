import React from "react"
import { Feed, SyncStatus } from "models"
import { ContextHolder, useAction } from "hooks"
import { useQueryClient } from "@tanstack/react-query"

export const useFeedSync = (feed: Feed, setSyncing: (val: boolean) => void): [(e: React.MouseEvent) => Promise<void>, ContextHolder] => {
	const [ action, contextHolder ] = useAction()
	const queryClient = useQueryClient()

	const onSync = React.useCallback(async (e: React.MouseEvent) => {
		setSyncing(true)

		e.stopPropagation()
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

	return [onSync, contextHolder]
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