import React from "react"
import { Button, FloatButton } from "antd"
import { PlusOutlined, SyncOutlined } from "@ant-design/icons"
import { NewFeedForm } from "./NewFeedForm"
import { isSyncStatus } from "components"
import { type ActionProps, useAction } from "hooks"
import { useQueryClient } from "@tanstack/react-query"

export const FeedEditorButtons: React.FC<{ compact: boolean }> = ({ compact }) => {
	const [open, setOpen] = React.useState(false)
	const [action, contextHolder] = useAction()
	const queryClient = useQueryClient()

	const onAdd = () => setOpen(true)
	const onClose = () => setOpen(false)
	const onSync = React.useCallback(async () => {
		const actionProps: ActionProps = {
			method: "PUT",
			path: "sync",
			messages: {
				success: "All feeds synced",
				error: "An error occurred syncing the feeds",
				loading: "Syncing feeds"
			},
			onResult: onSyncResult
		}

		await action(actionProps)
		await queryClient.invalidateQueries()
	}, [action, queryClient])

	return (
		<>
			{contextHolder}
			<NewFeedForm open={open} onClose={onClose} />
			{!compact ? (
				<FloatButton.Group>
					<FloatButton icon={<PlusOutlined />} type="primary" onClick={onAdd} tooltip="Add feed" />
					<FloatButton icon={<SyncOutlined />} onClick={onSync} tooltip="Sync all feeds" />
				</FloatButton.Group>
			) : (
				<>
					<Button aria-label="Add feed" title="Add feed" icon={<PlusOutlined />} type="primary" onClick={onAdd} />
					<Button aria-label="Sync all feeds" title="Sync all feeds" icon={<SyncOutlined />} onClick={onSync} />
				</>
			)}
		</>
	)
}

const onSyncResult = (results: unknown) => {
	console.dir(results)
	if (!Array.isArray(results)) {
		console.error("Unexpected value from server")
		return "Unexpected value: Result was not an array"
	}

	const failed = results.reduce<number>((p, r) => (!isSyncStatus(r) || !r.status ? p + 1 : p), 0)
	if (failed) {
		return `${failed} of ${results.length} feeds failed`
	}

	return undefined
}
