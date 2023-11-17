import React from "react"
import { StarFilled, NotificationFilled, LoadingOutlined, PlusOutlined, WifiOutlined, TagsOutlined, EditOutlined } from "@ant-design/icons"
import { Link } from "react-router-dom"
import { QueryStatus, useFeeds, useTags, useToken } from "hooks"
import { Badge, Menu, MenuProps, Space } from "antd"
import { FeedIcon } from "components"
import { Feed, Tag } from "models"

export const Navigation: React.FC = () => {
	const [token] = useToken()

	const { status: tagStatus, data: tags } = useTags(token)
	const { status: feedStatus, data: feeds } = useFeeds(token)

	const items: MenuProps["items"] = [
		{
			key: "itm-unread",
			icon: <NotificationFilled />,
			label: (
				<Space>
					<Link to="/unread">Unread</Link>
					<Badge count={feeds?.reduce((p, c) => p + (c.unreadCount), 0) ?? 0} size="small" />
				</Space>
			)
		},
		{
			key: "itm-starred",
			icon: <StarFilled />,
			label: (
				<Space>
					<Link to="/starred">Starred</Link>
					<Badge count={feeds?.reduce((p, c) => p + (c.starredCount), 0) ?? 0} size="small" />
				</Space>
			)
		},
		{
			key: "group-tags",
			icon: <TagsOutlined />,
			label: "Tags",
			children: tagItems(tagStatus, tags)
		},
		{
			key: "group-feeds",
			icon: <WifiOutlined />,
			label: "Feeds",
			children: feedItems(feedStatus, feeds)
		}
	]

	return (
		<Menu
			mode="inline"
			items={items}
		/>
	)
}

function tagItems(status: QueryStatus, tags: Tag[]|undefined) {
	if (status == "pending") return [{ key: "tag-spin", label: <LoadingOutlined /> }]

	return (tags ?? []).map(t => ({
		key: `tag-${t.id}`,
		icon: <Badge size="small" color={t.color} count={t.unreadCount} showZero />,
		label: <Link to={`/tag/${t.id}`}>{t.name} ({t.itemCount})</Link>
	}))
}

function feedItems(status: QueryStatus, feeds: Feed[]|undefined) {
	if (status == "pending") return [{ key: "feed-spin", label: <LoadingOutlined /> }]

	return (feeds ?? []).map<NonNullable<MenuProps["items"]>[number]>(f => ({
		key: `feed-${f.id}`,
		icon: <FeedIcon feed={f} />,
		label: (
			<>
				<Link to={`/feed/${f.id}`}>{f.name}</Link>
				<Badge count={f.unreadCount} dot />
			</>
		)
	})).concat([
		{
			type: "divider"
		},
		{
			key: "feed-new",
			icon: <PlusOutlined />,
			label: "Add feed",
			onClick: () => alert("Here")
		},
		{
			key: "feed-edit",
			icon: <EditOutlined />,
			label: <Link to="/feed/edit">Edit feeds</Link>
		}
	])
}