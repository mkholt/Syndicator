import { api } from "lib"
import { Item } from "models"
import { useQuery } from "@tanstack/react-query"

export type ItemFilter = "unread" | "starred"

export const useItems = (variant: ItemFilter, token: string | undefined) => {
	return useQuery({
		queryKey: ["items", variant],
		queryFn: async () => {
			return (await api<Item[]>({ path: `items/?filter=${variant}`, token: token ?? "" })).map(i => {
				i.updateTime = new Date(i.updateTime as unknown as string)
				i.datetime = new Date(i.datetime as unknown as string)
				return i
			})
		},
		enabled: !!token
	})
}