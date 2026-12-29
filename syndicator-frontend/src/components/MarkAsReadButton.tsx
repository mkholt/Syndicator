import { ReadOutlined } from "@ant-design/icons"
import { Button } from "antd"
import { ActionProps, useAction } from "hooks"
import { ItemOperation } from "models/enums"
import React from "react"

export type MarkAsReadButtonProps = {
	compact?: boolean
	selected: boolean
	working: boolean
	setWorking: (working: boolean) => void
	itemIds: number[]
	onMarked?: () => void
}

const MarkAsReadButton = ({ compact, itemIds, onMarked, selected, working, setWorking }: MarkAsReadButtonProps) => {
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
					success: `Marked ${itemIds.length} ${itemIds.length === 1 ? "article" : "articles"} as read`,
					error: "An error occurred marking some of the items",
					loading: "Marking articles as read"
				}
			}

			if (await action(props)) {
				onMarked?.()
			}

			setWorking(false)
		},
		[itemIds, onMarked, action, setWorking]
	)

	const label = `Mark ${itemIds.length} ${selected ? "selected" : "loaded"} as read`
	return (
		<>
			{contextHolder}
			<Button
				type={selected ? "primary" : "default"}
				aria-label={label}
				icon={<ReadOutlined />}
				disabled={!itemIds.length || working}
				onClick={startAction}
			>
				{compact ? `Mark ${itemIds.length} read` : label}
			</Button>
		</>
	)
}

export default MarkAsReadButton
