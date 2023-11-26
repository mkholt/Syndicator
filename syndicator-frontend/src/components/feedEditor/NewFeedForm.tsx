import React from "react"
import { FeedForm } from "components"
import { Form, Modal } from "antd"
import { ActionProps, useAction } from "hooks"
import { useQueryClient } from "@tanstack/react-query"
import { FeedCreate } from "models"

export type NewFeedFormProps = {
	open: boolean
	onClose: () => void
}

export const NewFeedForm: React.FC<NewFeedFormProps> = ({ open, onClose }) => {
	const [ action, contextHolder ] = useAction()
	const queryClient = useQueryClient()

	const [ form ] = Form.useForm<FeedCreate>()

	const onOk = React.useCallback(async () => {
		try {
			const values = await form.validateFields()
			console.log("Received values from form:", values)

			const actionProps: ActionProps = {
				path: "feeds",
				method: "POST",
				body: values,
				messages: {
					success: "Feed added",
					error: "An error occurred adding the feed",
					loading: "Adding feed"
				}
			}

			if (await action(actionProps)) {
				queryClient.invalidateQueries({ queryKey: ["feeds"] })
				form.resetFields()
				onClose()
			}
		} catch (info) {
			console.log("Validate failed:", info)
		}
	}, [form, action, contextHolder])

	return (
		<>
			{contextHolder}
			<Modal
				open={open}
				title="Add Feed"
				okText="Add"
				cancelText="Cancel"
				onCancel={() => {
					form.resetFields()
					onClose()
				}}
				onOk={onOk}
			>
				<FeedForm mode="compact" form={form} />
			</Modal>
		</>
	)
}