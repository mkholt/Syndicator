import { ReadOutlined } from "@ant-design/icons"
import { Button } from "antd"
import { ActionProps, useAction } from "hooks"
import { ItemOperation } from "models/enums"
import React from "react"

export type MarkAsReadButtonProps = {
	itemIds: number[]
	onMarked?: () => void
}

const MarkAsReadButton = ({ itemIds, onMarked }: MarkAsReadButtonProps) => {
	const [ working, setWorking ] = React.useState(false)
	const [action, contextHolder] = useAction()

	const startAction = React.useCallback(async (e: React.MouseEvent) => {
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
				success: `All ${itemIds.length} item(s) where marked as read`,
				error: "An error occurred marking some of the items",
				loading: "Marking all items as read"
			}
		}

		if (await action(props)) {
			onMarked && onMarked()
		}

		setWorking(false)
	}, [itemIds, onMarked, action])

	return (
		<>
			{contextHolder}
			<Button icon={<ReadOutlined />} disabled={!itemIds.length || working} onClick={startAction}>Mark as read</Button>
		</>
	)
}

export default MarkAsReadButton