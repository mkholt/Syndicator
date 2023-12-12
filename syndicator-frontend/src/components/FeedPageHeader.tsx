import React from "react"
import { Space, Typography } from "antd"
import { FeedIcon, FeedSyncButton } from "./feedEditor"
import { useFeeds, useToken } from "hooks"
import { SyncStatus } from "./SyncStatus"
import { PageHeader } from "./PageHeader"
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
	
	const extras = feed ? (
		<Space>
			<MarkAsReadButton itemIds={feed.items.map(i => i.itemId)} onMarked={() => queryClient.invalidateQueries({ queryKey: ["feeds"] })} />
			<FeedSyncButton feed={feed} />
		</Space>
	) : (<></>)

	return (
		<PageHeader extras={extras}>
			<Title style={{ margin: 0 }}>
				{!feed ? "Loading..." : <><FeedIcon feed={feed} iconSize={32} /> {feed.name}</>}
			</Title>
			{feed?.status ? <SyncStatus status={feed.status} compact /> : <></>}
		</PageHeader>
	)
}