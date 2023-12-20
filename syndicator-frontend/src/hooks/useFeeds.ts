import { api } from "lib"
import { Feed } from "models"
import { useQuery } from "@tanstack/react-query"

export const useFeeds = (token?: string) => {
	return useQuery({
		queryKey: ["feeds"],
		queryFn: async () => {
			const feeds = await api<Feed[]>({ path: "feeds", token: token ?? "" })

			return feeds.map<Feed>(feed => ({
				...feed,
				status: feed.status ? {
					...feed.status,
					syncTime: new Date(feed.status.syncTime)
				} : feed.status
			}))
		},
		enabled: !!token
	})
}