import { keys } from "./keys"
import { useApi } from "lib"
import type { BaseTag } from "models"
import { useQuery } from "@tanstack/react-query"

export const useTags = () => {
	const api = useApi()
	return useQuery({
		queryKey: keys.tags,
		queryFn: async () => await api<BaseTag[]>({ path: "tags" })
	})
}
