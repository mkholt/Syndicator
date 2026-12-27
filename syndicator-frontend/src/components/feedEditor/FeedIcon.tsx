import Icon from "@ant-design/icons"
import { useImage } from "hooks"
import { Feed } from "models"
import React from "react"
import { Avatar } from "antd"
import { feedIcon, avatar, feedImage } from "./FeedEditor.module.css"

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
				imageUrl ? (
					<img className={feedImage} src={imageUrl} title={feed.name} alt="" />
				) : (
					<Avatar className={avatar}>{feed.name.substring(0, 1)}</Avatar>
				)
			}
		/>
	)
}
