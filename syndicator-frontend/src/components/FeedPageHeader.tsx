import React from "react"
import { Flex, Typography } from "antd"
import { FeedSyncButton } from "./feedEditor"
import { useFeeds, useToken } from "hooks"
import { SyncStatus } from "./SyncStatus"

export type FeedPageHeaderProps = {
	feedId: number
}

export const FeedPageHeader = ({ feedId }: FeedPageHeaderProps) => {
	const [ token ] = useToken()
	const { data: feeds } = useFeeds(token)

	const feed = React.useMemo(() => feeds?.find(f => f.id === feedId), [feeds, feedId])
	
	return (
		<Flex gap="middle" align="center" justify="space-between" style={{padding: "1em"}}>
			<Typography>
				<Flex align="end" gap="1rem">
					<Typography.Title style={{ margin: 0 }}>{feed?.name ?? "Loading feed..."}</Typography.Title>
					{feed?.status ? <SyncStatus status={feed.status} compact /> : <></>}
				</Flex>
			</Typography>
			{feed ? (<FeedSyncButton feed={feed} />) : (<></>)}
		</Flex>
	)
}