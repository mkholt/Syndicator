import { api } from "lib"
import { Item } from "models"
import { useQuery } from "@tanstack/react-query"

export type ItemFilter = "unread" | "starred"

export const normalizeItem = (item: Item): Item => ({
	...item,
	updateTime: new Date(item.updateTime as unknown as string),
	datetime: new Date(item.datetime as unknown as string)
})

export const useItems = (variant: ItemFilter, token: string | undefined) => {
	return useQuery({
		queryKey: ["items", variant],
		queryFn: async () => {
			return (await api<Item[]>({ path: `items/?filter=${variant}`, token: token ?? "" })).map(normalizeItem)
		},
		enabled: !!token
	})
}