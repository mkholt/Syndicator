import { notice } from "./ArticleNotice.module.css"
import React, { useContext, useEffect } from "react"
import { QueryClient, useQuery, useQueryClient } from "@tanstack/react-query"
import { message } from "antd"
import { Link } from "react-router-dom"
import { SessionContext, useApi } from "lib"
import { keys } from "./keys"

type Arrivals = { itemId: number; count: number }

export function ArticleNotice({ itemId, count, dismiss }: Arrivals & { dismiss: () => void }) {
	const api = useApi()
	const { data } = useQuery({
		queryKey: ["article-notice", itemId],
		queryFn: ({ signal }) => api<{ title: string; feedName: string }>({ path: `items/${itemId}/notice`, signal }),
		enabled: count === 1,
		retry: false,
		gcTime: 0,
		staleTime: Infinity
	})
	if (count === 1)
		return (
			<Link className={notice} to={`/articles/${itemId}`} onClick={dismiss}>
				<strong>{data?.title.trim() || "Open new article"}</strong>
				{data?.feedName.trim() && <small>{data.feedName}</small>}
			</Link>
		)
	return (
		<span>
			<Link to={`/articles/${itemId}`} onClick={dismiss}>
				{count} new articles · Open latest
			</Link>
			{" · "}
			<Link to="/unread" onClick={dismiss}>
				View unread
			</Link>
		</span>
	)
}

export function watchReader(reader: string, client: QueryClient, notify: (arrivals: Arrivals) => void) {
	const source = new EventSource(`/api/events?reader=${encodeURIComponent(reader)}`)
	let timer: ReturnType<typeof setTimeout> | undefined
	let toast: ReturnType<typeof setTimeout> | undefined
	let nextNotice = 0
	let count = 0
	let itemId = 0
	const pending = new Set<readonly string[]>()

	// Group bursts, but don't cancel a cursor fetch or race an optimistic read/unread edit.
	function refresh() {
		timer = undefined
		if (!client.isMutating({ mutationKey: keys.marks })) {
			for (const queryKey of pending) {
				if (client.isFetching({ queryKey })) continue
				pending.delete(queryKey)
				void client.invalidateQueries({ queryKey })
			}
		}
		if (pending.size) timer = setTimeout(refresh, 250)
	}
	function schedule() {
		pending.add(keys.feeds)
		pending.add(keys.items)
		timer ??= setTimeout(refresh, 250)
	}
	// Reconcile the first connection immediately, sharing the initial page request instead
	// of scheduling a second fetch that can race the reader loading the next page.
	source.onopen = () => {
		source.onopen = schedule
		if (client.isMutating({ mutationKey: keys.marks })) return schedule()
		for (const queryKey of [keys.feeds, keys.items]) {
			void client.invalidateQueries({ queryKey }, { cancelRefetch: false })
		}
	}
	source.onmessage = (event) => {
		schedule()
		// Only committed arrivals carry IDs. Reconnects, flag changes and deletions are silent.
		if (event.data === "changed") return
		let data: Arrivals
		try {
			data = JSON.parse(event.data)
		} catch {
			return
		}
		if (!Number.isSafeInteger(data?.itemId) || data.itemId <= 0 || !Number.isSafeInteger(data.count) || data.count <= 0)
			return
		itemId = Math.max(itemId, data.itemId)
		count += data.count
		// Keep counters responsive while grouping bursts and limiting sustained traffic.
		toast ??= setTimeout(
			() => {
				toast = undefined
				notify({ itemId, count })
				itemId = count = 0
				nextNotice = Date.now() + 15_000
			},
			Math.max(750, nextNotice - Date.now())
		)
	}
	return () => {
		source.close()
		clearTimeout(timer)
		clearTimeout(toast)
	}
}

export function useReaderEvents() {
	const { userId } = useContext(SessionContext)
	const client = useQueryClient()
	const [notice, holder] = message.useMessage()
	useEffect(() => {
		if (!userId || typeof EventSource === "undefined") return
		return watchReader(userId, client, (arrivals) =>
			notice.info({
				key: "arrivals",
				duration: 7,
				content: <ArticleNotice {...arrivals} dismiss={() => notice.destroy("arrivals")} />
			})
		)
	}, [userId, client, notice])
	return holder
}
