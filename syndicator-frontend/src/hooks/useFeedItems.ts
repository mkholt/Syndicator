import { api } from "lib"
import { Feed, Item } from "models"
import { useQuery } from "react-query"

export const useFeedItems = (id?: string, token?: string) => {
	return useQuery({
		queryKey: ["feed", id, "items"],
		queryFn: async () => {
			const feed = await api<Feed>(`feeds/${id}/items`, token ?? "")

			return feed.items.map<Item>(i => ({ ...i, feed: { id: feed.id, name: feed.name, tags: feed.tags } }))
		},
		enabled: !!token
	})
}