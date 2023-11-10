import { api } from "lib"
import { Feed, Item } from "models"
import { useQuery } from "@tanstack/react-query"

export const useFeedItems = (id?: string, token?: string) => {
	return useQuery({
		queryKey: ["feed", id, "items"],
		queryFn: async () => {
			const feed = await api<Feed>({ path: `feeds/${id}/items`, token: token ?? "" })

			return feed.items.map<Item>(i => ({ ...i, feed: { id: feed.id, name: feed.name, tags: feed.tags } }))
		},
		enabled: !!token
	})
}