import { api } from "lib"
import { Item, Tag } from "models"
import { useQuery } from "@tanstack/react-query"
import { normalizeItem } from "./useItems"

export const useTagItems = (id?: string, token?: string) => {
	return useQuery({
		queryKey: ["tag", id, "items"],
		queryFn: async () => {
			const tag = await api<Tag>({path: `tags/${id}/items`, token: token ?? ""})

			return tag.feeds.flatMap(f => f.items.map<Item>(i => (
				{
					...(normalizeItem(i)),
					feed: {
						...f,
						tags: [tag]
					}
				}
			)))
		},
		enabled: !!token
	})
}