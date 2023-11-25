import React from "react"
import type { Feed, FeedCreate } from "models"
import { type ActionProps, useAction } from "hooks"
import { Form } from "antd"
import { useQueryClient } from "@tanstack/react-query"
import { FeedForm } from "./FeedForm"

export type EditFeedFormProps = {
	feed: Feed
}

export const EditFeedForm: React.FC<EditFeedFormProps> = ({ feed }) => {
	const [ form ] = Form.useForm<FeedCreate>()
	const [ action, contextHolder ] = useAction()
	const queryClient = useQueryClient()

	const onSaveFeed = React.useCallback(async (feedId: number, values: FeedCreate) => {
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
			queryClient.invalidateQueries({ queryKey: ["feeds"] })
		}
	}, [action, queryClient])

	return (
		<>
			{contextHolder}
			<FeedForm mode="full" form={form} feed={feed} onFinish={onSaveFeed} />
		</>		
	)
}