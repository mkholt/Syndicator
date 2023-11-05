import { Space, Tag, Tooltip } from "antd"
import { Item } from "models"
import { ItemOperation } from "models/enums"
import { LinkOutlined, StarOutlined, CheckCircleOutlined, StarFilled, CheckCircleFilled } from "@ant-design/icons"
import React from "react"
import { ItemAction } from "components"

export interface ItemActionProps {
	item: Item
}

export const ItemActions: React.FC<ItemActionProps> = ({ item }) => {
	const stopClick = (e: React.MouseEvent) => e.stopPropagation()

	return (
		<Space>
			{item.feed.name}
			{item.feed.tags.map(t => <Tag key={`itm-${item.itemId}-tag-${t.id}`} color={t.color}>{t.name}</Tag>)}
			{item.starred
				? <ItemAction tooltip="Unstar" onRenderIcon={a => <StarFilled onClick={a} />} itemId={item.itemId} operation={ItemOperation.Unstar} />
				: <ItemAction tooltip="Star" onRenderIcon={a => <StarOutlined onClick={a} />} itemId={item.itemId} operation={ItemOperation.Star} />
			}
			{item.unread
				? <ItemAction tooltip="Mark read" onRenderIcon={a => <CheckCircleOutlined onClick={a} />} itemId={item.itemId} operation={ItemOperation.Read} />
				: <ItemAction tooltip="Mark unread" onRenderIcon={a => <CheckCircleFilled onClick={a} />} itemId={item.itemId} operation={ItemOperation.Unread} />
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