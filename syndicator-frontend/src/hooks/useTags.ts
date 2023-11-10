import { api } from "lib"
import { Tag } from "models"
import { useQuery } from "@tanstack/react-query"

export const useTags = (token?: string) => {
	return useQuery({
		queryKey: ["tags"],
		queryFn: async () => await api<Tag[]>({ path: "tags", token: token ?? "" }),
		enabled: !!token
	})
}