import React from "react"
import { useToken } from "./useToken"
import useNotification from "antd/es/notification/useNotification"
import { useQueryClient } from "@tanstack/react-query"
import { api } from "lib"
import { ItemOperation } from "models/enums"
import { useQueryKey } from "./useQueryKey"
import { Item } from "models"

export const useItemAction = (): [(item: Item|number, operation: ItemOperation) => Promise<void>, ReturnType<typeof useNotification>[1]] => {
	const [token] = useToken()
	const [notification, contextHolder] = useNotification()
	const queryClient = useQueryClient()
	const queryKey = useQueryKey()

	const cb = React.useCallback(async (item: Item|number, operation: ItemOperation) => {
		if (!token) {
			notification.error({
				message: "Unexpected error",
				description: "The authentication token was not set, please refresh and try again",
				placement: "topRight"
			})
	
			return
		}

		const itemId = typeof item == "object" ? item.itemId : item
		const path = `items/${itemId}/mark`

		const [ok, statusCode, statusText] = await api({
			path,
			token,
			method: "PATCH",
			body: { "operation": operation }
		}, true)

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
	}, [queryKey, queryClient, notification, token])

	return [cb, contextHolder]
}