import { feedLink, menu } from "./Layout.module.css"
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
			children: tagItems(tagStatus, tags, feeds)
		},
		{
			key: "group-feeds",
			icon: <WifiOutlined />,
			label: "Feeds",
			children: feedItems(feedStatus, feeds)
		}
	]

	return <Menu className={menu} mode="inline" selectedKeys={[pathname]} items={items} />
}

type MenuItem = NonNullable<MenuProps["items"]>[number]

function tagItems(status: QueryStatus, tags: BaseTag[] | undefined, feeds: Feed[] | undefined) {
	if (status == "pending") return [{ key: "tag-spin", label: <LoadingOutlined /> }]

	const unreadByTag = new Map<string, number>()
	for (const feed of feeds ?? []) {
		for (const name of feed.tags) {
			unreadByTag.set(name, (unreadByTag.get(name) ?? 0) + feed.unreadCount)
		}
	}

	return (tags ?? [])
		.map<MenuItem>((t) => ({
			key: `/tag/${t.id}`,
			icon: <TagTwoTone twoToneColor={t.color} />,
			label: (
				<Link to={`/tag/${t.id}`} className={feedLink}>
					<span>{t.name}</span>
					<Badge count={unreadByTag.get(t.name) ?? 0} size="small" />
				</Link>
			)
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
				<Link to={`/feed/${f.id}`} className={feedLink}>
					<span>{f.name}</span>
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
