import Icon from "@ant-design/icons"
import { useImage } from "hooks"
import { Feed } from "models"
import React from "react"
import { Avatar } from "antd"

export interface FeedIconProps {
	feed: Feed
	iconSize?: number
}

const ICON_SIZE = 14

export const FeedIcon: React.FC<FeedIconProps> = ({ feed, iconSize }) => {
	const imageUrl = useImage(feed.hasIcon ? `feeds/${feed.id}/icon` : "")

	if (!imageUrl) {
		return <Icon component={() => <Avatar size={iconSize ?? ICON_SIZE}>{feed.name.substring(0, 1)}</Avatar>} />
	}

	return (
		<Icon
			component={() => (
				<img src={imageUrl} title={feed.name} height={iconSize ?? ICON_SIZE} width={iconSize ?? ICON_SIZE} />
			)}
		/>
	)
}
