import React from "react"
import {
	ReadOutlined,
	StarFilled,
	NotificationFilled,
	LoadingOutlined,
	WifiOutlined,
	TagsOutlined,
	EditOutlined,
	TagTwoTone
} from "@ant-design/icons"
import { Link, useLocation } from "react-router-dom"
import { QueryStatus, useFeeds, useTags } from "hooks"
import { Badge, Menu, MenuProps, Space } from "antd"
import { FeedIcon } from "components"
import type { BaseTag, Feed } from "models"

export const Navigation: React.FC = () => {
	const { pathname } = useLocation()
	const { status: tagStatus, data: tags } = useTags()
	const { status: feedStatus, data: subscriptions } = useFeeds()
	const feeds = subscriptions?.filter((feed) => !feed.disabled)

	const items: MenuProps["items"] = [
		{ key: "/articles", icon: <ReadOutlined />, label: <Link to="/articles">All articles</Link> },
		{
			key: "/unread",
			icon: <NotificationFilled />,
			label: (
				<Space>
					<Link to="/unread">Unread</Link>
					<Badge count={feeds?.reduce((p, c) => p + c.unreadCount, 0) ?? 0} size="small" />
				</Space>
			)
		},
		{
			key: "/starred",
			icon: <StarFilled />,
			label: (
				<Space>
					<Link to="/starred">Starred</Link>
					<Badge count={feeds?.reduce((p, c) => p + c.starredCount, 0) ?? 0} size="small" />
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

	return <Menu mode="inline" selectedKeys={[pathname]} items={items} />
}

type MenuItem = NonNullable<MenuProps["items"]>[number]

function tagItems(status: QueryStatus, tags: BaseTag[] | undefined) {
	if (status == "pending") return [{ key: "tag-spin", label: <LoadingOutlined /> }]

	return (tags ?? [])
		.map<MenuItem>((t) => ({
			key: `/tag/${t.id}`,
			icon: <TagTwoTone color={t.color} />,
			label: <Link to={`/tag/${t.id}`}>{t.name}</Link>
		}))
		.concat([
			{
				type: "divider"
			},
			{
				key: "/tag/edit",
				icon: <EditOutlined />,
				label: <Link to="/tag/edit">Edit tags</Link>
			}
		])
}

function feedItems(status: QueryStatus, feeds: Feed[] | undefined) {
	if (status == "pending") return [{ key: "feed-spin", label: <LoadingOutlined /> }]

	return (feeds ?? [])
		.map<MenuItem>((f) => ({
			key: `/feed/${f.id}`,
			icon: <FeedIcon feed={f} />,
			label: (
				<Link to={`/feed/${f.id}`} style={{ display: "flex", alignItems: "center", gap: 6 }}>
					<span style={{ overflow: "hidden", textOverflow: "ellipsis" }}>{f.name}</span>
					<Badge count={f.unreadCount} size="small" />
				</Link>
			)
		}))
		.concat([
			{
				type: "divider"
			},
			{
				key: "/feed/edit",
				icon: <EditOutlined />,
				label: <Link to="/feed/edit">Edit feeds</Link>
			}
		])
}
