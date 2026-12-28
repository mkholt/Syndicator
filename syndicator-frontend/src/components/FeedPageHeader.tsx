import React from "react"
import { Typography } from "antd"
import { feedTitle, headerName } from "./PageLayout.module.css"
import { useFeeds, useHeaderMenu } from "hooks"
import { SyncStatus, PageHeader, UnreadToggle, FeedIcon, FeedSyncButton } from "components"

export type FeedPageHeaderProps = {
	feedId: number
}

const { Title } = Typography

export const FeedPageHeader = ({ feedId }: FeedPageHeaderProps) => {
	const compact = !!useHeaderMenu()
	const { data: feeds } = useFeeds()

	const feed = React.useMemo(() => feeds?.find((f) => f.id === feedId), [feeds, feedId])

	const status = feed?.status && <SyncStatus status={feed.status} compact />
	const title = (
		<Title className={feedTitle}>
			{feed ? (
				<>
					<FeedIcon feed={feed} large={!compact} />
					<span className={headerName} title={feed.name}>
						{feed.rootLink ? (
							<a href={feed.rootLink} target="_blank" rel="noopener noreferrer">
								{feed.name}
							</a>
						) : (
							feed.name
						)}
					</span>
					{feed.disabled && " (disabled)"}
				</>
			) : (
				"Loading..."
			)}
		</Title>
	)
	const extras = feed
		? [<UnreadToggle key="unread-only" />, <FeedSyncButton key="sync-feed" feed={feed} compact={compact} />]
		: undefined

	return (
		<PageHeader extras={extras}>
			{title}
			{status}
		</PageHeader>
	)
}
