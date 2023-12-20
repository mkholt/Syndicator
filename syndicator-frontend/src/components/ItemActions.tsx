import React from "react"
import { Space, Spin, Tag, Tooltip } from "antd"
import type { Feed, Item, Tag as TTag } from "models"
import { ItemOperation } from "models/enums"
import { LinkOutlined, StarOutlined, CheckCircleOutlined, StarFilled, CheckCircleFilled } from "@ant-design/icons"
import { ItemAction } from "components"
import { useHotkeys } from "react-hotkeys-hook"
import { useItemAction } from "hooks"

export interface ItemActionProps {
	item: Item
	feed?: Feed
	tags?: TTag[]
	onThrow: (moveBack?: boolean) => void
	selected?: boolean
}

export const ItemActions: React.FC<ItemActionProps> = ({ item, feed, tags, selected, onThrow }) => {
	const [ starred, setStarred ] = React.useState(item.starred)
	const [ unread, setUnread ] = React.useState(item.unread)
	const [ isActive, setIsActive ] = React.useState(false)

	const [itemAction, contextHolder] = useItemAction()

	const stopClick = (e: React.MouseEvent) => e.stopPropagation()

	const toggleStarred = React.useCallback(() => setStarred(v => !v), [setStarred])
	const toggleRead = React.useCallback(() => setUnread(v => !v), [setUnread])

	const runAction = React.useCallback(async (operation: ItemOperation, onSuccess: () => void) => {
		setIsActive(true)
		if (await itemAction(item, operation)) {
			onSuccess()
		}
		setIsActive(false)
	}, [item, itemAction])

	const starAction = React.useCallback(() => runAction(starred ? ItemOperation.Unstar : ItemOperation.Star, toggleStarred), [starred, runAction, toggleStarred])
	const readAction = React.useCallback(() => runAction(unread ? ItemOperation.Read : ItemOperation.Unread, toggleRead), [unread, runAction, toggleRead])
	const throwItem = React.useCallback((moveBack?: boolean) => {
		onThrow(moveBack)
		runAction(ItemOperation.Read, toggleRead)
	}, [itemAction, toggleRead, onThrow])

	useHotkeys("s", () => starAction(), { enabled: selected }, [starAction])
	useHotkeys("m", () => readAction(), { enabled: selected }, [readAction])
	useHotkeys("v", () => item.link ? window.open(item.link, "_blank")?.focus() : undefined, { enabled: selected }, [item])

	useHotkeys("t", () => throwItem(), { enabled: selected }, [throwItem])
	useHotkeys("shift+t", () => throwItem(true), {enabled: selected}, [throwItem])

	return (
		<>
			{contextHolder}
			<Space>
				{isActive ? <Spin size="small" /> : <></>}
				{feed?.name ?? <Spin size="small" />}
				{tags?.map(tag => tag
					? <Tag key={`itm-${item.itemId}-tag-${tag.id}`} color={tag.color}>{tag.name}</Tag>
					: <></>)}
				{starred
					? <ItemAction tooltip="Unstar" onRenderIcon={a => <StarFilled onClick={a} />} onSuccess={toggleStarred} itemId={item.itemId} operation={ItemOperation.Unstar} />
					: <ItemAction tooltip="Star" onRenderIcon={a => <StarOutlined onClick={a} />} onSuccess={toggleStarred} itemId={item.itemId} operation={ItemOperation.Star} />
				}
				{unread
					? <ItemAction tooltip="Mark read" onRenderIcon={a => <CheckCircleOutlined onClick={a} />} onSuccess={toggleRead} itemId={item.itemId} operation={ItemOperation.Read} />
					: <ItemAction tooltip="Mark unread" onRenderIcon={a => <CheckCircleFilled onClick={a} />} onSuccess={toggleRead} itemId={item.itemId} operation={ItemOperation.Unread} />
				}
				{item.link ? (
					<Tooltip title="Visit site">
						<a href={item.link} target="_blank" rel="noreferrer" onClick={stopClick} title="Visit site">
							<LinkOutlined />
						</a>
					</Tooltip>
				) : (<Tooltip title="No link"><LinkOutlined onClick={stopClick} /></Tooltip>)}
			</Space>
		</>
	)
}