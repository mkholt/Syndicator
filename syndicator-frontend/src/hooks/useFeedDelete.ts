import React from "react"
import { Feed } from "models"
import { ActionProps, ContextHolder, useAction } from "hooks"
import { useQueryClient } from "@tanstack/react-query"

export const useFeedDelete = (feed: Feed): [(e?: React.MouseEvent) => Promise<void>, ContextHolder] => {
	const [ action, contextHolder ] = useAction()
	const queryClient = useQueryClient()

	const onDelete = React.useCallback(async (e?: React.MouseEvent) => {
		e?.stopPropagation()

		const actionProps: ActionProps = {
			path: `feeds/${feed.id}`,
			method: "DELETE",
			messages: {
				success: "Feed deleted",
				error: "An error occurred deleting the feed",
				loading: "Deleting feed"
			}
		}

		if (await action(actionProps)) {
			queryClient.invalidateQueries({ queryKey: ["feeds"] })
		}
	}, [feed, action, queryClient])

	return [onDelete, contextHolder]
}

