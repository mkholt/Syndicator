import { projectCounts, usePendingMarks } from "./useItemAction"
import { useQueryClient } from "@tanstack/react-query"
import { keys } from "./keys"
import { useApi } from "lib"
import { Feed } from "models"
import { useQuery } from "@tanstack/react-query"

export const useFeeds = () => {
	const api = useApi()
	const marks = usePendingMarks()
	const client = useQueryClient()
	return useQuery({
		select: (feeds) => projectCounts(feeds, marks, client),
		queryKey: keys.feeds,
		queryFn: async () => {
			const feeds = await api<Feed[]>({ path: "feeds?includeDisabled=true" })

			return feeds.map<Feed>((feed) => ({
				...feed,
				status: feed.status
					? {
							...feed.status,
							syncTime: new Date(feed.status.syncTime)
						}
					: feed.status
			}))
		}
	})
}
