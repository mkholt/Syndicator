import Icon from "@ant-design/icons"
import { useImage } from "hooks"
import { Feed } from "models"
import React from "react"
import { Avatar } from "antd"
import { feedIcon } from "./FeedEditor.module.css"

export interface FeedIconProps {
	feed: Feed
	large?: boolean
}

export const FeedIcon: React.FC<FeedIconProps> = ({ feed, large }) => {
	const imageUrl = useImage(feed.hasIcon ? `feeds/${feed.id}/icon` : "")
	return (
		<Icon
			className={feedIcon}
			data-large={large}
			component={() =>
				imageUrl ? <img src={imageUrl} title={feed.name} alt="" /> : <Avatar>{feed.name.substring(0, 1)}</Avatar>
			}
		/>
	)
}
