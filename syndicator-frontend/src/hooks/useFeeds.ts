import { api } from "lib"
import { Feed } from "models"
import { useQuery } from "@tanstack/react-query"

export const useFeeds = (token?: string) => {
	return useQuery({
		queryKey: ["feeds"],
		queryFn: async () => await api<Feed[]>({ path: "feeds", token: token ?? "" }),
		enabled: !!token
	})
}