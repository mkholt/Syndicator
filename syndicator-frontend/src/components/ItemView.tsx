import { tools, syncError } from "./Reader.module.css"
import React from "react"
import { Button, Input, Space, Spin } from "antd"
import { useQueryClient } from "@tanstack/react-query"
import useLocalStorageState from "use-local-storage-state"
import { useFeeds, useHeaderMenu, useItems } from "hooks"
import { ItemFilters } from "hooks/keys"
import { PageLayout, ItemList } from "components"
import MarkAsReadButton from "./MarkAsReadButton"

const Welcome = React.lazy(() => import("./Welcome"))

export function ItemView({ filters, header }: { filters: ItemFilters; header: React.ReactNode }) {
	const compact = !!useHeaderMenu()
	const [input, setInput] = React.useState("")
	const [search, setSearch] = React.useState("")
	const [preview, setPreview] = React.useState(false)
	const [unread] = useLocalStorageState("unreadonly", { defaultValue: false })
	const filter = (filters.feedId || filters.tagId) && unread ? "unread" : filters.filter
	const query = useItems({ ...filters, filter, search })
	const client = useQueryClient()
	const feeds = useFeeds()
	const feed = feeds.data?.find((f) => f.id === Number(filters.feedId))
	// Keep the import report open through cache invalidation, including partial failures.
	if (
		preview ||
		(!filters.startAt &&
			!filters.feedId &&
			!filters.tagId &&
			!search &&
			feeds.data?.length === 0 &&
			query.isSuccess &&
			!query.items.length)
	) {
		return (
			<PageLayout header={header}>
				<React.Suspense fallback={<Spin />}>
					<Welcome onPreview={setPreview} />
				</React.Suspense>
			</PageLayout>
		)
	}
	const empty = search ? (
		<>
			No articles matching “{search}”{" "}
			<Button
				onClick={() => {
					setInput("")
					setSearch("")
				}}
			>
				Clear search
			</Button>
		</>
	) : filters.startAt ? (
		"This article is no longer available."
	) : feed?.status?.status === false ? (
		"No saved articles match this view."
	) : filter === "starred" ? (
		"No starred articles yet. Use Star (S) to save an article here."
	) : filter === "unread" ? (
		"You’re all caught up!"
	) : (
		"No articles yet."
	)
	const more = query.isFetchNextPageError ? "Retry next page" : "Load more"
	async function nextPage() {
		if (!query.hasNextPage || query.isFetching) return
		const result = await query.fetchNextPage({ cancelRefetch: false })
		if (result.isSuccess) return result.data.pages[query.data?.pages.length ?? 0]?.items[0]?.itemId
	}
	return (
		<PageLayout header={header}>
			{!filters.startAt && (
				<Space wrap={!compact} className={tools} data-compact={compact} data-reader-chrome data-testid="tools">
					<Input.Search
						aria-label="Search title or author"
						placeholder={compact ? "Search" : "Title or author"}
						allowClear
						value={input}
						onChange={(e) => setInput(e.target.value)}
						onSearch={(q) => setSearch(q.trim())}
					/>
					<MarkAsReadButton
						compact={compact}
						itemIds={query.items.filter((i) => i.unread).map((i) => i.itemId)}
						onMarked={() => client.invalidateQueries()}
					/>
				</Space>
			)}
			{feed?.status?.status === false && (
				<div role="alert" className={syncError} data-reader-chrome>
					Sync failed: {feed.status.error || "Could not refresh this feed."}
				</div>
			)}
			{feeds.isError && !feeds.data && (
				<div role="alert">
					Could not load subscriptions. <Button onClick={() => feeds.refetch()}>Retry subscriptions</Button>
				</div>
			)}
			{query.isPending && (
				<div role="status">
					<Spin /> Loading articles…
				</div>
			)}
			{query.isError && !query.isFetchNextPageError && (
				<div role="alert">
					Could not load articles. <Button onClick={() => query.refetch()}>Retry</Button>
				</div>
			)}
			{query.data && (
				<ItemList
					openArticle={!!filters.startAt}
					unreadOnly={filter === "unread"}
					key={JSON.stringify([filter, search])}
					items={query.items}
					marks={query.marks}
					empty={empty}
					feeds={feeds.data}
					nextPage={query.hasNextPage ? nextPage : undefined}
					footer={
						query.hasNextPage && (
							<Button block loading={query.isFetchingNextPage} disabled={query.isFetching} onClick={nextPage}>
								{more}
							</Button>
						)
					}
				/>
			)}
		</PageLayout>
	)
}
