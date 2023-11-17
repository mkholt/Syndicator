import React from "react"
import { Tooltip } from "antd"
import { ItemOperation } from "models/enums"
import { useItemAction } from "hooks/useItemAction"

export interface ItemActionProp {
	itemId: number
	tooltip: string
	operation: ItemOperation
	onRenderIcon: (onClick: (e: React.MouseEvent) => void) => React.ReactElement
	onSuccess: () => void
	onFailure?: () => void
}

export const ItemAction: React.FC<ItemActionProp> = ({ tooltip, onRenderIcon, onSuccess, onFailure, operation, itemId }) => {
	const [itemAction, contextHolder] = useItemAction()

	return (
		<>
			{contextHolder}
			<Tooltip title={tooltip}>
				{onRenderIcon((e) => {
					e.stopPropagation()
					itemAction(itemId, operation).then(r => r ? onSuccess() : onFailure && onFailure())
				})}
			</Tooltip>
		</>
	)
}