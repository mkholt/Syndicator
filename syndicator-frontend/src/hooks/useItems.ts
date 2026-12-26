import { useApi } from "lib"
import { Item } from "models"
import { useInfiniteQuery } from "@tanstack/react-query"
import { ItemFilters, keys } from "./keys"
import { applyMarks, usePendingMarks } from "./useItemAction"

export type ItemPage = { items: Item[]; nextCursor: string | null }
export function useItems(filters: ItemFilters) {
	const api = useApi()
	const marks = usePendingMarks()
	const query = useInfiniteQuery({
		queryKey: keys.list(filters),
		initialPageParam: "",
		gcTime: 0,
		queryFn: async ({ pageParam, signal }) => {
			const params = new URLSearchParams()
			for (const [key, value] of Object.entries(filters)) if (value) params.set(key, value)
			if (pageParam) params.set("cursor", pageParam)
			const page = await api<ItemPage>({ path: `items?${params}`, signal })
			return {
				...page,
				items: page.items.map((i) => ({ ...i, datetime: new Date(i.datetime), updateTime: new Date(i.updateTime) }))
			}
		},
		getNextPageParam: (page) => page.nextCursor
	})
	const items =
		query.data?.pages
			.flatMap((page) => page.items)
			.map((item) => applyMarks(item, marks))
			.filter((item) => !filters.filter || item[filters.filter]) ?? []
	return { ...query, items, marks }
}
