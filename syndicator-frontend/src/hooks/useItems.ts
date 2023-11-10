import { api } from "lib"
import { Item } from "models"
import { useQuery } from "@tanstack/react-query"

export type ItemFilter = "unread"|"starred"

export const useItems = (variant: ItemFilter, token: string|undefined) => {
	return useQuery({
		queryKey: ["items", variant],
		queryFn: async () => {
			return await api<Item[]>({ path: `items/?filter=${variant}`, token: token ?? "" })
		},
		enabled: !!token
	})
}