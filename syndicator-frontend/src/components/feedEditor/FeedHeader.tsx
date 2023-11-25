import React from "react"
import { Space, Typography } from "antd"
import { Feed } from "models"
import { FeedIcon, Success, Warning, Error } from "components"

export type FeedHeaderProps = {
	feed: Feed
}

const { Text } = Typography

export const FeedHeader: React.FC<FeedHeaderProps> = ({ feed }) => (
	<Space>
		<FeedIcon feed={feed} />
		{feed.name}
		<Typography>
			<Space>
				<Text italic>{feed.status?.syncTime.toLocaleDateString("en-GB") ?? "Unsynced"}</Text>
				{feed.status ? (
					feed.status.status ? <Success /> : <Error />
				) : <Warning />}
			</Space>
		</Typography>
	</Space>
)