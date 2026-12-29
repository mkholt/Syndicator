import { reader, stories } from "./Reader.module.css"
import React from "react"
import { flushSync } from "react-dom"
import { Empty, message } from "antd"
import { useQueryClient } from "@tanstack/react-query"
import { useOutletContext } from "react-router-dom"
import useLocalStorageState from "use-local-storage-state"
import { useHotkeys } from "react-hotkeys-hook"
import { applyMarks, Mark, useItemAction } from "hooks"
import type { Feed, Item } from "models"
import { ItemOperation } from "models/enums"
import { FeedItem, ItemActions } from "components"
import { Story } from "./Story"

type Props = {
	selection?: { ids: Set<number>; toggle: (id: number) => void; working: boolean }
	openArticle?: boolean
	unreadOnly: boolean
	items: Item[]
	marks: Mark[]
	feeds?: Feed[]
	empty: React.ReactNode
	footer: React.ReactNode
	nextPage?: () => Promise<number | undefined>
}

export function ItemList({
	selection,
	openArticle,
	items: results,
	unreadOnly,
	marks,
	feeds,
	empty,
	footer,
	nextPage
}: Props) {
	// A manual read toggle must not eject the open article from the mobile unread view.
	const [held, hold] = React.useState<{ item: Item; index: number }>()
	const { shortcutsEnabled, wide } = useOutletContext<{ shortcutsEnabled: boolean; wide: boolean }>()
	const enabled = shortcutsEnabled && !selection
	const items = React.useMemo(() => {
		if (wide || !held || results.some((i) => i.itemId === held.item.itemId)) return results
		const list = results.slice()
		list.splice(held.index, 0, applyMarks(held.item, marks))
		return list
	}, [results, held, marks, wide])
	const [chosen, choose] = React.useState(items[0]?.itemId)
	const [reading, setReading] = React.useState(!!openArticle)
	const [density] = useLocalStorageState("listDensity", { defaultValue: "comfortable" })
	const byId = React.useMemo(() => new Map(feeds?.map((f) => [f.id, f])), [feeds])
	const [now, setNow] = React.useState(Date.now)
	React.useEffect(() => {
		const timer = setInterval(() => setNow(Date.now()), 60000)
		return () => clearInterval(timer)
	}, [])

	const client = useQueryClient()
	const action = useItemAction()
	const [notice, holder] = message.useMessage()
	const previous = React.useRef(items)
	const selected = items.find((i) => i.itemId === chosen)
	const oldIndex = previous.current.findIndex((i) => i.itemId === chosen)
	const current = selected ?? items[Math.min(Math.max(0, oldIndex), items.length - 1)]
	const list = React.useRef<HTMLDivElement>(null)
	const article = React.useRef<HTMLElement>(null)
	React.useLayoutEffect(() => {
		// Keep the removed ID until settlement so a failed optimistic edit restores it.
		if (!selected && marks.some((m) => m.item.itemId === chosen)) return
		previous.current = items
		if (!selected && current) choose(current.itemId)
	}, [items, selected, current, marks, chosen])
	const pendingMove = React.useRef(false)
	React.useLayoutEffect(
		() => () => {
			pendingMove.current = false
		},
		[current?.itemId, enabled, reading]
	)
	React.useLayoutEffect(() => {
		if (article.current) article.current.scrollTop = 0
	}, [current?.itemId])
	function select(id: number, { scroll = false, read = false } = {}) {
		function update() {
			hold(undefined)
			if (read && current.unread) mark(ItemOperation.Read, true)
			choose(id)
			setReading(true)
			if (!wide) requestAnimationFrame(() => article.current?.focus())
			else if (scroll)
				requestAnimationFrame(() =>
					list.current?.querySelector("[aria-current=true]")?.scrollIntoView({ block: "nearest" })
				)
		}
		if (
			!document.startViewTransition ||
			article.current?.hidden ||
			id === current?.itemId ||
			window.matchMedia("(prefers-reduced-motion: reduce)").matches
		)
			return update()

		document.startViewTransition(async () => {
			// Commit the new article and reset its scroll before the browser takes the snapshot.
			flushSync(update)
			const pane = article.current
			const image = pane?.querySelector("img")
			if (!pane || !image?.decode || image.getBoundingClientRect().top >= pane.getBoundingClientRect().bottom) return
			// Give a leading image time to settle without blocking on a slow or broken feed.
			await Promise.race([image.decode().catch(() => {}), new Promise((resolve) => setTimeout(resolve, 120))])
		})
	}
	function mark(operation: ItemOperation, moving = false) {
		if (!moving && !wide && unreadOnly && operation === ItemOperation.Read) {
			hold({ item: current, index: items.indexOf(current) })
		}
		const change = { item: current, operation }
		action
			.mutateAsync(change)
			.then(() => {
				hold((old) => (old?.item.itemId === current.itemId ? { ...old, item: applyMarks(old.item, [change]) } : old))
			})
			.catch(() => notice.error("Could not save change. Try again."))
	}
	async function move(step: number, read = false) {
		if (!current) return
		const index = items.indexOf(current) + step
		let id: number | undefined
		if (index === items.length && nextPage) {
			if (pendingMove.current) return
			pendingMove.current = true
			// Fetch before marking: invalidating unread pages mid-fetch can cancel the cursor request.
			id = await nextPage()
			if (!pendingMove.current) return
			pendingMove.current = false
			if (id === undefined) return
		} else {
			id = items[(index + items.length) % items.length].itemId
		}
		select(id, { scroll: true, read })
	}
	useHotkeys(
		["j", "right"],
		() => {
			void move(1)
		},
		{ enabled },
		[move]
	)
	useHotkeys(
		["k", "left"],
		() => {
			void move(-1)
		},
		{ enabled },
		[move]
	)
	useHotkeys(
		"r",
		() => {
			void client.invalidateQueries()
		},
		{ enabled }
	)
	function back() {
		hold(undefined)
		setReading(false)
		requestAnimationFrame(() =>
			list.current?.querySelector<HTMLButtonElement>("[aria-current=true]")?.focus({ preventScroll: true })
		)
	}
	const articleOnly = !selection && !wide && reading && !!current
	return (
		<div className={reader} data-article-only={articleOnly}>
			{holder}
			<div className={stories} data-density={density} ref={list} hidden={articleOnly}>
				{!current && <Empty description={empty} />}
				{items.map((item) => (
					<Story
						key={item.itemId}
						item={item}
						checked={selection?.ids.has(item.itemId)}
						disabled={selection?.working}
						selected={item === current}
						select={(i) => (selection ? selection.toggle(i.itemId) : select(i.itemId))}
						feed={byId.get(item.feedId)?.name}
						now={now}
						compact={density === "compact"}
					/>
				))}
				{footer}
			</div>
			{current && (
				<article ref={article} tabIndex={-1} hidden={!wide && !articleOnly}>
					<ItemActions
						feed={byId.get(current.feedId)}
						item={current}
						move={move}
						enabled={enabled && (wide || reading)}
						mark={mark}
						back={wide ? undefined : back}
					>
						<h2>{current.title}</h2>
						{(wide || reading) && <FeedItem key={current.itemId} item={current} />}
					</ItemActions>
				</article>
			)}
		</div>
	)
}
