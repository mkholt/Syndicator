import { api } from "lib"
import { Feed, Item } from "models"
import { useQuery } from "@tanstack/react-query"
import { normalizeItem } from "./useItems"
import useLocalStorageState from "use-local-storage-state"

export const useFeedItems = (id?: string, token?: string) => {
	const [ unreadOnly ] = useLocalStorageState("unreadonly", { defaultValue: false })

	return useQuery({
		queryKey: ["feed", id, "items", unreadOnly],
		queryFn: async () => {
			const feed = await api<Feed>({ path: `feeds/${id}/items${unreadOnly ? "?filter=unread" : ""}`, token: token ?? "" })

			return feed.items.map<Item>(i => ({
				...(normalizeItem(i)),
				feed: {...feed}
			}))
		},
		enabled: !!token
	})
}