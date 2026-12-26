import React from "react"
import { Typography } from "antd"
import { useFeeds } from "hooks"
import { SyncStatus, PageHeader, UnreadToggle, FeedIcon, FeedSyncButton } from "components"

export type FeedPageHeaderProps = {
	feedId: number
}

const { Title } = Typography

export const FeedPageHeader = ({ feedId }: FeedPageHeaderProps) => {
	const { data: feeds } = useFeeds()

	const feed = React.useMemo(() => feeds?.find((f) => f.id === feedId), [feeds, feedId])

	const extras = feed ? [<UnreadToggle key="unread-only" />, <FeedSyncButton key="sync-feed" feed={feed} />] : undefined

	return (
		<PageHeader extras={extras}>
			<Title style={{ margin: 0 }}>
				{!feed ? (
					"Loading..."
				) : (
					<>
						<FeedIcon feed={feed} iconSize={32} /> {feed.name}
						{feed.disabled && " (disabled)"}
					</>
				)}
			</Title>
			{feed?.status ? <SyncStatus status={feed.status} compact /> : <></>}
		</PageHeader>
	)
}
