import { api } from "lib"
import { Item } from "models"
import { useQuery } from "react-query"

export type ItemFilter = "unread"|"starred"

export const useItems = (variant: ItemFilter, token: string|undefined) => {
	return useQuery({
		queryKey: ["items", variant],
		queryFn: async () => {
			return await api<Item[]>(`items/?filter=${variant}`, token ?? "")

			//return feed.items.map<Item>(i => ({ ...i, feed: feed }))
		},
		enabled: !!token
	})
}