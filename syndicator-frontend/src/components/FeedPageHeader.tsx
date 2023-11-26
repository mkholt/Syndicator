import React from "react"
import { Typography } from "antd"
import { FeedIcon, FeedSyncButton } from "./feedEditor"
import { useFeeds, useToken } from "hooks"
import { SyncStatus } from "./SyncStatus"
import { PageHeader } from "./PageHeader"

export type FeedPageHeaderProps = {
	feedId: number
}

const { Title } = Typography

export const FeedPageHeader = ({ feedId }: FeedPageHeaderProps) => {
	const [ token ] = useToken()
	const { data: feeds } = useFeeds(token)

	const feed = React.useMemo(() => feeds?.find(f => f.id === feedId), [feeds, feedId])
	
	const extras = feed ? (<FeedSyncButton feed={feed} />) : (<></>)

	return (
		<PageHeader extras={extras}>
			<Title style={{ margin: 0 }}>
				{!feed ? "Loading..." : <><FeedIcon feed={feed} iconSize={32} /> {feed.name}</>}
			</Title>
			{feed?.status ? <SyncStatus status={feed.status} compact /> : <></>}
		</PageHeader>
	)
}