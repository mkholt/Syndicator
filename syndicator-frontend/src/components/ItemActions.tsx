import React from 'react'
import { Button, Space, Tag } from 'antd'
import { ItemOperation as Op } from 'models/enums'
import { Item } from 'models'
import { useHotkeys } from 'react-hotkeys-hook'
import { useFeeds, useTags } from 'hooks'

export function ItemActions({item, mark, move, enabled}: {
	item: Item, mark: (operation: Op) => void, move: (step: number) => void, enabled: boolean
}) {
	const feed = useFeeds().data?.find(f => f.id === item.feedId)
	const tags = useTags().data?.filter(t => feed?.tags.includes(t.name))
	const star = () => mark(item.starred ? Op.Unstar : Op.Star)
	const read = () => mark(item.unread ? Op.Read : Op.Unread)
	const link = item.link && /^https?:\/\//i.test(item.link) ? item.link : undefined
	useHotkeys('s', star, {enabled}, [star])
	useHotkeys('m', read, {enabled}, [read])
	useHotkeys('v', () => { if (link) window.open(link, '_blank', 'noopener') }, {enabled}, [link])
	useHotkeys('t', () => {mark(Op.Read); move(1)}, {enabled}, [mark, move])
	useHotkeys('shift+t', () => {mark(Op.Read); move(-1)}, {enabled}, [mark, move])
	return <Space wrap>
		<Button onClick={read}>{item.unread ? 'Mark read' : 'Mark unread'} (M)</Button>
		<Button onClick={star}>{item.starred ? 'Unstar' : 'Star'} (S)</Button>
		{link && <Button href={link} target="_blank" rel="noopener noreferrer">Open (V)</Button>}
		{feed?.name}
		{tags?.map(tag => <Tag key={tag.id} color={tag.color}>{tag.name}</Tag>)}
	</Space>
}
