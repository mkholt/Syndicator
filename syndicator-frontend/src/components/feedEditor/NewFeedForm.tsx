import React from "react"
import { FeedForm, FeedFormRef } from "components"
import { Modal } from "antd"
import { ActionProps, useAction } from "hooks"
import { useQueryClient } from "@tanstack/react-query"

export type NewFeedFormProps = {
	open: boolean
	onClose: () => void
}

export const NewFeedForm: React.FC<NewFeedFormProps> = ({ open, onClose }) => {
	const [ action, contextHolder ] = useAction()
	const queryClient = useQueryClient()
	const ref = React.useRef<FeedFormRef>(null)

	const form = React.useMemo(() => ref.current, [ref.current])

	const onOk = React.useCallback(async () => {
		try {
			const values = await form?.validateFields()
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
				form?.resetFields()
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
					form?.resetFields()
					onClose()
				}}
				onOk={onOk}
			>
				<FeedForm mode="compact" ref={ref} />
			</Modal>
		</>
	)
}