import { api } from "lib"
import { Item, Tag } from "models"
import { useQuery } from "@tanstack/react-query"

export const useTagItems = (id?: string, token?: string) => {
	return useQuery({
		queryKey: ["tag", id, "items"],
		queryFn: async () => {
			const tag = await api<Tag>({path: `tags/${id}/items`, token: token ?? ""})

			return tag.feeds.flatMap(f => f.items.map<Item>(i => (
				{
					...i,
					datetime: new Date(i.datetime),
					updateTime: new Date(i.updateTime),
					feed: {
						...f,
						url: "",
						hasIcon: false,
						unreadCount: 0,
						starredCount: 0,
						itemCount: 0,
						tags: [tag]
					}
				}
			)))
		},
		enabled: !!token
	})
}