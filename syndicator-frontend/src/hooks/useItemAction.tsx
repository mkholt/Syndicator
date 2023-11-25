import React from "react"
import { useQueryClient } from "@tanstack/react-query"
import { ItemOperation } from "models/enums"
import { Item } from "models"
import { ActionProps, ContextHolder, useAction } from "hooks"

export const useItemAction = (): [(item: Item|number, operation: ItemOperation) => Promise<boolean>, ContextHolder] => {
	const queryClient = useQueryClient()
	const [action, contextHolder] = useAction()

	const cb = React.useCallback(async (item: Item|number, operation: ItemOperation) => {
		const itemId = typeof item == "object" ? item.itemId : item
		const path = `items/${itemId}/mark`

		const actionProps: ActionProps = {
			path,
			method: "PATCH",
			messages: {
				success: `The item was marked as "${operation}"`,
				error: `An unexpected error occurred marking the item as "${operation}"`,
				loading: "Marking item"
			},
			body: { "operation": operation }
		}

		if (await action(actionProps)) {
			queryClient.invalidateQueries({ queryKey: ["feeds"]})

			return true
		}

		return false
	}, [action, queryClient])

	return [cb, contextHolder]
}