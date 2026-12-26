import React from "react"
import type { Feed } from "models"
import { type ActionProps, useAction } from "hooks"
import { useQueryClient } from "@tanstack/react-query"
import { FeedForm, type FeedFormValues } from "./FeedForm"

export type EditFeedFormProps = {
	feed: Feed
}

export const EditFeedForm: React.FC<EditFeedFormProps> = ({ feed }) => {
	const [action, contextHolder] = useAction()
	const queryClient = useQueryClient()

	const onSaveFeed = React.useCallback(
		async (feedId: number, values: FeedFormValues) => {
			const actionProps: ActionProps = {
				method: "PATCH",
				path: `feeds/${feedId}`,
				messages: {
					success: "Feed updated",
					error: "An error occurred updating the feed",
					loading: "Updating feed"
				},
				body: values
			}

			if (await action(actionProps)) {
				queryClient.invalidateQueries()
			}
		},
		[action, queryClient]
	)

	return (
		<>
			{contextHolder}
			<FeedForm mode="full" feed={feed} onFinish={onSaveFeed} />
		</>
	)
}
