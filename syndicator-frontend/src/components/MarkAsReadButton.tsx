import { ReadOutlined } from "@ant-design/icons"
import { Button } from "antd"
import { ActionProps, useAction } from "hooks"
import { ItemOperation } from "models/enums"
import React from "react"

export type MarkAsReadButtonProps = {
	compact?: boolean
	itemIds: number[]
	onMarked?: () => void
}

const MarkAsReadButton = ({ compact, itemIds, onMarked }: MarkAsReadButtonProps) => {
	const [working, setWorking] = React.useState(false)
	const [action, contextHolder] = useAction()

	const startAction = React.useCallback(
		async (e: React.MouseEvent) => {
			e.stopPropagation()
			setWorking(true)

			const props: ActionProps = {
				method: "PATCH",
				path: "items/mark",
				body: {
					operation: ItemOperation.Read,
					itemIds
				},
				messages: {
					success: `All ${itemIds.length} item(s) were marked as read`,
					error: "An error occurred marking some of the items",
					loading: "Marking loaded items as read"
				}
			}

			if (await action(props)) {
				onMarked?.()
			}

			setWorking(false)
		},
		[itemIds, onMarked, action]
	)

	const label = `Mark ${itemIds.length} loaded as read`
	return (
		<>
			{contextHolder}
			<Button aria-label={label} icon={<ReadOutlined />} disabled={!itemIds.length || working} onClick={startAction}>
				{compact ? `Mark ${itemIds.length} read` : label}
			</Button>
		</>
	)
}

export default MarkAsReadButton
