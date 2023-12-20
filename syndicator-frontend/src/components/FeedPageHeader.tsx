import React from "react"
import { Typography } from "antd"
import { useFeeds, useToken } from "hooks"
import { SyncStatus, PageHeader, UnreadToggle, FeedIcon, FeedSyncButton } from "components"
import MarkAsReadButton from "./MarkAsReadButton"
import { useQueryClient } from "@tanstack/react-query"

export type FeedPageHeaderProps = {
	feedId: number
}

const { Title } = Typography

export const FeedPageHeader = ({ feedId }: FeedPageHeaderProps) => {
	const [ token ] = useToken()
	const { data: feeds } = useFeeds(token)
	const queryClient = useQueryClient()

	const feed = React.useMemo(() => feeds?.find(f => f.id === feedId), [feeds, feedId])
	
	const extras = feed ? [
		<UnreadToggle key="unread-only" />,
		<MarkAsReadButton key="mark-read" itemIds={feed.items.map(i => i.itemId)} onMarked={() => queryClient.invalidateQueries({ queryKey: ["feeds"] })} />,
		<FeedSyncButton key="sync-feed" feed={feed} />
	] : undefined

	return (
		<PageHeader extras={extras}>
			<Title style={{ margin: 0 }}>
				{!feed ? "Loading..." : <><FeedIcon feed={feed} iconSize={32} /> {feed.name}</>}
			</Title>
			{feed?.status ? <SyncStatus status={feed.status} compact /> : <></>}
		</PageHeader>
	)
}