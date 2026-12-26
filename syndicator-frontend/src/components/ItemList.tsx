import React from "react"
import { Collapse, CollapseProps, Empty } from "antd"
import { FeedItem, ItemActions, ItemHeader } from "components"
import { Item } from "models"
import { useHotkeys } from "react-hotkeys-hook"
import { useQueryClient } from "@tanstack/react-query"
import { useFeeds, useTags, useToken } from "hooks"

export type ItemListProps = {
	items: Item[]
}

export const ItemList: React.FC<ItemListProps> = ({items}) => {
	const [keyIndex, setKeyIndex] = React.useState(0)

	const [ token ] = useToken()
	const { data: feeds } = useFeeds(token)
	const { data: tags } = useTags(token)

	const queryClient = useQueryClient()

	const moveNext = React.useCallback(() => setKeyIndex(k => (k + 1) % items.length), [items])
	const movePrev = React.useCallback(() => setKeyIndex(k => k == 0 ? items.length - 1 : k -1), [items])

	const panelItems = React.useMemo(() =>
		items.map<NonNullable<CollapseProps["items"]>[number]>((i, idx) => {
			const feed = feeds?.find(f => f.id == i.feedId)
			const feedTags = tags?.filter(t => feed?.tags.includes(t.name))

			return (
				{
					key: `itm-${i.itemId}`,
					label: (<ItemHeader item={i} />),
					extra: (<ItemActions item={i} feed={feed} tags={feedTags} selected={keyIndex === idx} onThrow={(mb) => mb ? movePrev() : moveNext()} />),
					children: (<FeedItem item={i} />)
				} 
			)
		}), [items, feeds, tags, keyIndex, movePrev, moveNext])

	const keys = React.useMemo(() => panelItems.map(i => i.key), [panelItems])
	const activeKey = React.useMemo(() => keys && keyIndex > -1 ? keys[keyIndex]?.toString() : undefined, [keys, keyIndex])

	useHotkeys(["j", "right"], moveNext, [moveNext])
	useHotkeys(["k", "left",], movePrev, [movePrev])
	useHotkeys("r", () => queryClient.invalidateQueries())

	if (items.length == 0) return (<Empty description="No items :(" />)

	const callback = (k: CollapseProps["activeKey"]) => {
		const idx = (Array.isArray(k))
			? (k.length ? keys.indexOf(k[0]) : -1)
			: keys.indexOf(k)

		setKeyIndex(idx)
	}

	return (
		<>
			<Collapse accordion items={panelItems} activeKey={activeKey} onChange={callback} />
		</>
	)
}
