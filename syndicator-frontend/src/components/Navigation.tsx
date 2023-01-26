import React from "react"
import { StarFilled, NotificationFilled } from "@ant-design/icons"
import { Link } from "react-router-dom"
import { Feed, Tag } from "models"
import { useApi } from "hooks"
import { Badge, Menu, MenuProps, Space } from "antd"

export const Navigation: React.FC = () => {
	const tags = useApi<Tag[]>("tags", [])
	const feeds = useApi<Feed[]>("feeds", [])

	const items: MenuProps["items"] = [
		{
			key: "itm-unread",
			icon: <NotificationFilled />,
			label: (
				<Space>
					<Link to="/unread">Unread</Link>
					<Badge count={5} size="small" />
				</Space>
			)
		},
		{
			key: "itm-starred",
			icon: <StarFilled />,
			label: (
				<Space>
					<Link to="/starred">Starred</Link>
					<Badge count={500} size="small" />
				</Space>
			)
		},
		{
			key: "group-tags",
			label: "Tags",
			type: "group",
			children: (tags ?? []).map(t => ({
				key: `tag-${t.id}`,
				icon: <Badge size="small" color={t.color} count={2} showZero />,
				label: <Link to={`/tag/${t.id}`}>{t.name}</Link>
			}))
		},
		{
			key: "group-feeds",
			label: "Feeds",
			type: "group",
			children: (feeds ?? []).map(f => ({
				key: `feed-${f.id}`,
				icon: <img src={`data:image/png;base64,${f.icon}`} alt={f.name} width="14" height="14" />,
				label: (
					<Badge count={f.itemCount} dot>
						<Link to={`/feed/${f.id}`}>{f.name}</Link>
					</Badge>
				)
			}))
		}
	]

	return (
		<Menu
			mode="inline"
			defaultSelectedKeys={["4"]}
			items={items}
		/>
	)
}