import React from 'react'
import { Button, Empty, Grid, message } from 'antd'
import { useQueryClient } from '@tanstack/react-query'
import { useHotkeys } from 'react-hotkeys-hook'
import { Mark, useItemAction } from 'hooks'
import type { Item } from 'models'
import { FeedItem, ItemActions } from 'components'

export function ItemList({items, marks, footer}: {items: Item[], marks: Mark[], footer: React.ReactNode}) {
	const [chosen, choose] = React.useState(items[0]?.itemId)
	const [reading, setReading] = React.useState(false)
	const wide = Grid.useBreakpoint().lg
	const client = useQueryClient()
	const action = useItemAction()
	const [notice, holder] = message.useMessage()
	const previous = React.useRef(items)
	const selected = items.find(i => i.itemId === chosen)
	const oldIndex = previous.current.findIndex(i => i.itemId === chosen)
	const current = selected ?? items[Math.min(Math.max(0, oldIndex), items.length - 1)]
	const list = React.useRef<HTMLDivElement>(null)
	const article = React.useRef<HTMLElement>(null)
	React.useLayoutEffect(() => {
		// Keep the removed ID until settlement so a failed optimistic edit restores it.
		if (!selected && marks.some(m => m.item.itemId === chosen)) return
		previous.current = items
		if (!selected && current) choose(current.itemId)
	}, [items, selected, current, marks, chosen])
	React.useLayoutEffect(() => {
		if (article.current) article.current.scrollTop = 0
	}, [current?.itemId])
	function select(item: Item) {
		choose(item.itemId)
		setReading(true)
		if (!wide) requestAnimationFrame(() => article.current?.focus())
	}
	function move(step: number) {
		if (!current) return
		const next = items[(items.indexOf(current) + step + items.length) % items.length]
		select(next)
		if (wide) requestAnimationFrame(() => list.current?.querySelector('[aria-current=true]')?.scrollIntoView({block: 'nearest'}))
	}
	useHotkeys(['j','right'], () => move(1), [move])
	useHotkeys(['k','left'], () => move(-1), [move])
	useHotkeys('r', () => { void client.invalidateQueries() })
	return <div className="reader">
		{holder}
		<div className="stories" ref={list} hidden={!wide && reading && !!current}>
			{!current && <Empty description="No articles" />}
			{items.map(item => <button key={item.itemId} aria-current={item === current} onClick={() => select(item)}>
				{item.starred && '★ '}{item.unread ? <strong>{item.title}</strong> : item.title}
				<small>{item.author} · {item.datetime.toLocaleDateString()}</small>
			</button>)}
			{footer}
		</div>
		{current && <article ref={article} tabIndex={-1} hidden={!wide && !reading}>
			{!wide && <Button onClick={() => {
				setReading(false)
				requestAnimationFrame(() => list.current?.querySelector<HTMLButtonElement>('[aria-current=true]')?.focus({preventScroll: true}))
			}}>Back to articles</Button>}
			<ItemActions item={current} move={move} enabled={!!wide || reading} mark={operation => {
				action.mutateAsync({item: current, operation}).catch(() => notice.error('Could not save change. Try again.'))
			}} />
			<h2>{current.title}</h2>
			<p>{current.author} · {current.datetime.toLocaleString()}</p>
			<FeedItem item={current} />
		</article>}
	</div>
}
