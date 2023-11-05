import { Tooltip } from "antd"
import { useToken } from "hooks"
import { api } from "lib"
import { ItemOperation } from "models/enums"
import React from "react"

export interface ItemActionProp {
	itemId: number
	tooltip: string
	operation: ItemOperation
	onRenderIcon: (onClick: (e: React.MouseEvent) => void) => React.ReactElement
}

export const ItemAction: React.FC<ItemActionProp> = ({ tooltip, onRenderIcon, operation, itemId }) => {
	const [token] = useToken()
	const path = React.useMemo(() => `items/${itemId}/mark`, [itemId])

	const clickAction = React.useCallback((e: React.MouseEvent) => {
		e.stopPropagation()

		console.log("Star")

		if (!token) {
			console.error("Missing token")
			e.stopPropagation()
			return
		}

		api({
			path,
			token,
			method: "PATCH",
			body: { "operation": operation }
		}, true).then(r => {
			const [ok, statusCode, statusText] = r 
			if (!ok) {
				console.error("Status:", statusCode, statusText)
			}
		})
	}, [])

	return (
		<Tooltip title={tooltip}>
			{onRenderIcon(clickAction)}
		</Tooltip>
	)
}