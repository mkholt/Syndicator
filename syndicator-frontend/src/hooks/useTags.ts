import { api } from "lib"
import type { BaseTag } from "models"
import { useQuery } from "@tanstack/react-query"

export const useTags = (token?: string) => {
	return useQuery({
		queryKey: ["tags"],
		queryFn: async () => await api<BaseTag[]>({ path: "tags", token: token ?? "" }),
		enabled: !!token
	})
}