import React from "react"
import { Tooltip } from "antd"
import useNotification from "antd/es/notification/useNotification"
import { useToken, useQueryKey } from "hooks"
import { api } from "lib"
import { ItemOperation } from "models/enums"
import { useQueryClient } from "@tanstack/react-query"

export interface ItemActionProp {
	itemId: number
	tooltip: string
	operation: ItemOperation
	onRenderIcon: (onClick: (e: React.MouseEvent) => void) => React.ReactElement
}

export const ItemAction: React.FC<ItemActionProp> = ({ tooltip, onRenderIcon, operation, itemId }) => {
	const [token] = useToken()
	const path = React.useMemo(() => `items/${itemId}/mark`, [itemId])
	const [notification, contextHolder] = useNotification()
	const queryClient = useQueryClient()

	const queryKey = useQueryKey()

	const clickAction = React.useCallback((e: React.MouseEvent) => {
		e.stopPropagation()

		if (!token) {
			notification.error({
				message: "Unexpected error",
				description: "The authentication token was not set, please refresh and try again",
				placement: "topRight"
			})

			return
		}

		api({
			path,
			token,
			method: "PATCH",
			body: { "operation": operation }
		}, true).then(r => {
			const [ok, statusCode, statusText] = r

			if (ok) {
				queryClient.invalidateQueries({ queryKey: queryKey})
				queryClient.invalidateQueries({ queryKey: ["feeds"]})

				notification.success({
					message: "Action completed",
					description: `The item was marked as "${operation}"`,
					placement: "topRight"
				})
			} else {
				notification.error({
					message: "Action failed",
					description: `An unexpected error occurred marking the item as "${operation}"`,
					placement: "topRight"
				})
				console.error("Status:", statusCode, statusText)
			}
		})
	}, [token, operation, queryKey])

	return (
		<>
			{contextHolder}
			<Tooltip title={tooltip}>
				{onRenderIcon(clickAction)}
			</Tooltip>
		</>
	)
}