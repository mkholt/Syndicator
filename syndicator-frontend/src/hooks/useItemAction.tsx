import { InfiniteData, QueryClient, useMutation, useMutationState, useQueryClient } from "@tanstack/react-query"
import { ItemOperation } from "models/enums"
import { Feed, Item } from "models"
import { useApi } from "lib"
import { keys } from "./keys"
import type { ItemPage } from "./useItems"

export type Mark = { item: Item; operation: ItemOperation }
export function applyMarks(item: Item, marks: Mark[]) {
	return marks.reduce((current, mark) => {
		if (mark.item.itemId !== current.itemId) return current
		switch (mark.operation) {
			case ItemOperation.Read:
				return { ...current, unread: false }
			case ItemOperation.Unread:
				return { ...current, unread: true }
			case ItemOperation.Star:
				return { ...current, starred: true }
			case ItemOperation.Unstar:
				return { ...current, starred: false }
		}
	}, item)
}

// Project queued intents over confirmed data. A failure drops only its own intent;
// subsequent toggles are absolute writes, not inversions of a stale snapshot.
export function usePendingMarks() {
	return useMutationState({
		filters: { mutationKey: keys.marks, status: "pending" },
		select: (m) => m.state.variables as Mark
	})
}

export function projectCounts(feeds: Feed[], marks: Mark[], client: QueryClient) {
	if (!marks.length) return feeds
	const lists = client.getQueriesData<InfiniteData<ItemPage>>({ queryKey: keys.items })
	const originals = new Map<number, Item>()
	for (const { item } of marks) {
		if (originals.has(item.itemId)) continue
		let original: Item | undefined
		for (const [, data] of lists) {
			for (const page of data?.pages ?? []) {
				original = page.items.find((i) => i.itemId === item.itemId)
				if (original) break
			}
			if (original) break
		}
		originals.set(item.itemId, original ?? item)
	}
	return feeds.map((feed) => {
		let { unreadCount, starredCount } = feed
		for (const item of originals.values()) {
			if (item.feedId !== feed.id) continue
			const next = applyMarks(item, marks)
			unreadCount += Number(next.unread) - Number(item.unread)
			starredCount += Number(next.starred) - Number(item.starred)
		}
		return { ...feed, unreadCount, starredCount }
	})
}

export function useItemAction() {
	const api = useApi()
	const client = useQueryClient()
	return useMutation({
		mutationKey: keys.marks,
		scope: { id: "article-flags" },
		mutationFn: ({ item, operation }: Mark) =>
			api({ path: `items/${item.itemId}/mark`, method: "PATCH", body: { operation } }),
		onSuccess: (_, mark) => {
			client.setQueryData<Feed[]>(keys.feeds, (feeds) => feeds && projectCounts(feeds, [mark], client))
			client.setQueriesData<InfiniteData<ItemPage>>(
				{ queryKey: keys.items },
				(data) =>
					data && {
						...data,
						pages: data.pages.map((page) => ({ ...page, items: page.items.map((item) => applyMarks(item, [mark])) }))
					}
			)
		},
		onSettled: () => {
			if (client.isMutating({ mutationKey: keys.marks }) === 1) void client.invalidateQueries()
		}
	})
}
