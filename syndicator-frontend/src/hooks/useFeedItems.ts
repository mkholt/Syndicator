import { api } from "lib"
import { Feed, Item } from "models"
import { useQuery } from "@tanstack/react-query"
import { normalizeItem } from "./useItems"

export const useFeedItems = (id?: string, token?: string) => {
	return useQuery({
		queryKey: ["feed", id, "items"],
		queryFn: async () => {
			const feed = await api<Feed>({ path: `feeds/${id}/items`, token: token ?? "" })

			return feed.items.map<Item>(i => ({
				...(normalizeItem(i)),
				feed: {...feed}
			}))
		},
		enabled: !!token
	})
}