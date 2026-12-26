import React from 'react'
import { Button, Space, Tag } from 'antd'
import { ArrowLeftOutlined, CheckOutlined, MailOutlined, ExportOutlined, StarFilled, StarOutlined } from '@ant-design/icons'
import { ItemOperation as Op } from 'models/enums'
import type { Feed, Item } from 'models'
import { useHotkeys } from 'react-hotkeys-hook'
import { useTags } from 'hooks'

export function ItemActions({feed, item, mark, move, enabled, back}: {
	feed?: Feed, item: Item, mark: (operation: Op) => void, move: (step: number, read?: boolean) => void, enabled: boolean, back?: () => void
}) {
	const tags = useTags().data?.filter(t => feed?.tags.includes(t.name))
	const star = () => mark(item.starred ? Op.Unstar : Op.Star)
	const read = () => mark(item.unread ? Op.Read : Op.Unread)
	const link = item.link && /^https?:\/\//i.test(item.link) ? item.link : undefined
	const readLabel = item.unread ? 'Mark read (M)' : 'Mark unread (M)'
	const starLabel = item.starred ? 'Unstar (S)' : 'Star (S)'
	useHotkeys('s', star, {enabled}, [star])
	useHotkeys('m', read, {enabled}, [read])
	useHotkeys('v', () => { if (link) window.open(link, '_blank', 'noopener') }, {enabled}, [link])
	useHotkeys('t', () => move(1, true), {enabled}, [move])
	useHotkeys('shift+t', () => move(-1, true), {enabled}, [move])
	return <>
		<div className="article-actions">
			{back && <Button type="text" aria-label="Back to articles" icon={<ArrowLeftOutlined />} onClick={back}>Articles</Button>}
			<Button aria-label={readLabel} title={readLabel} onClick={read} icon={back && (item.unread ? <CheckOutlined /> : <MailOutlined />)}>{!back && readLabel}</Button>
			<Button aria-label={starLabel} title={starLabel} onClick={star} icon={back && (item.starred ? <StarFilled /> : <StarOutlined />)}>{!back && starLabel}</Button>
			{link && <Button aria-label="Open (V)" title="Open (V)" icon={back && <ExportOutlined />} href={link} target="_blank" rel="noopener noreferrer">{!back && 'Open (V)'}</Button>}
		</div>
		<Space wrap>
			{feed?.name}
			{tags?.map(tag => <Tag key={tag.id} color={tag.color}>{tag.name}</Tag>)}
		</Space>
	</>
}
