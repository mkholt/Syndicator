import { api } from "lib"
import { Feed } from "models"
import { useQuery } from "@tanstack/react-query"

export const useFeeds = (token?: string) => {
	return useQuery({
		queryKey: ["feeds"],
		queryFn: async () => await api<Feed[]>({ path: "feeds", token: token ?? "" }),
		select: (data) => data.map(feed => {
			if (feed.status) {
				feed.status.syncTime = new Date(feed.status.syncTime)
			}
			return feed
		}),
		enabled: !!token
	})
}