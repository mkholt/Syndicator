import { useFeedItems } from "hooks/useFeedItems"
import React from "react"
import { useParams } from "react-router-dom"
import { FeedPageHeader, ItemView, PageHeader } from "components"
import { useToken, useHeader, useFeeds } from "hooks"

export const Feed: React.FC = () => {
	const { id } = useParams()
	const [ token ] = useToken()
	const { data: feeds } = useFeeds(token)

	const feed = feeds?.find(f => f.id === parseInt(id ?? ""))
	const header = feed
		? <FeedPageHeader feed={feed} />
		: <PageHeader />

	useHeader(header)

	const { status, data: items, error } = useFeedItems(id, token)

	return <ItemView key={`itmlist-feed-${id}`} items={items} status={status} error={error} />
}