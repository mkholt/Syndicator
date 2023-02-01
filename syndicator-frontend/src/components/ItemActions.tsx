import { Space, Tag, Tooltip } from "antd"
import { Item } from "models"
import { LinkOutlined, StarOutlined, CheckCircleOutlined, StarFilled, CheckCircleFilled } from "@ant-design/icons"
import React from "react"

export interface ItemActionProps {
	item: Item
}

export const ItemActions: React.FC<ItemActionProps> = ({ item }) => {
	const stopClick = (e: React.MouseEvent) => e.stopPropagation()

	const markStarred = React.useCallback((e: React.MouseEvent) => { console.log("Star"); e.stopPropagation() }, [])
	const markUnStarred = React.useCallback((e: React.MouseEvent) => { console.log("Unstar"); e.stopPropagation() }, [])
	const markRead = React.useCallback((e: React.MouseEvent) => { console.log("Read"); e.stopPropagation() }, [])
	const markUnread = React.useCallback((e: React.MouseEvent) => { console.log("Unread"); e.stopPropagation() }, [])

	return (
		<Space>
			{item.feed.name}
			{item.feed.tags.map(t => <Tag key={`itm-${item.itemId}-tag-${t.id}`} color={t.color}>{t.name}</Tag>)}
			{item.starred
				? <Tooltip title="Unstar"><StarFilled onClick={markUnStarred} /></Tooltip>
				: <Tooltip title="Star"><StarOutlined onClick={markStarred} /></Tooltip>
			}
			{item.unread
				? <Tooltip title="Mark read"><CheckCircleOutlined onClick={markRead} /></Tooltip>
				: <Tooltip title="Mark unread"><CheckCircleFilled onClick={markUnread} /></Tooltip>
			}
			{item.link ? (
				<Tooltip title="Visit site">
					<a href={item.link} target="_blank" rel="noreferrer" onClick={stopClick} title="Visit site">
						<LinkOutlined />
					</a>
				</Tooltip>
			) : (<Tooltip title="No link"><LinkOutlined onClick={stopClick} /></Tooltip>)}
		</Space>
	)
}