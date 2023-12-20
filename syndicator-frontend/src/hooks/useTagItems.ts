import { api } from "lib"
import { Item, Tag } from "models"
import { useQuery } from "@tanstack/react-query"
import { normalizeItem } from "./useItems"
import useLocalStorageState from "use-local-storage-state"

export const useTagItems = (id?: string, token?: string) => {
	const [ unreadOnly ] = useLocalStorageState("unreadonly", { defaultValue: false })

	return useQuery({
		queryKey: ["tag", id, "items", unreadOnly],
		queryFn: async () => {
			const tag = await api<Tag>({path: `tags/${id}/items${unreadOnly ? "?filter=unread" : ""}`, token: token ?? ""})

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