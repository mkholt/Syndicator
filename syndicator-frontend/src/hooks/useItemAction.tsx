import React from "react"
import { useToken } from "./useToken"
import { useQueryClient } from "@tanstack/react-query"
import { api } from "lib"
import { ItemOperation } from "models/enums"
import { Item } from "models"
import { message } from "antd"

export const useItemAction = (): [(item: Item|number, operation: ItemOperation) => Promise<boolean>, ReturnType<typeof message.useMessage>[1]] => {
	const [token] = useToken()
	const [notification, contextHolder] = message.useMessage()
	const queryClient = useQueryClient()

	const cb = React.useCallback(async (item: Item|number, operation: ItemOperation) => {
		if (!token) {
			notification.error("The authentication token was not set, please refresh and try again")
	
			return false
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
			queryClient.invalidateQueries({ queryKey: ["feeds"]})

			notification.success(`The item was marked as "${operation}"`)

			return true
		} else {
			notification.error(`An unexpected error occurred marking the item as "${operation}"`)
			console.error("Status:", statusCode, statusText)

			return false
		}
	}, [queryClient, notification, token])

	return [cb, contextHolder]
}