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
	const domRefs = React.useRef<Record<string, HTMLElement|null>>({})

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
					label: (<ItemHeader item={i} ref={r => domRefs.current[`itm-${i.itemId}`] = r} />),
					extra: (<ItemActions item={i} feed={feed} tags={feedTags} selected={keyIndex === idx} onThrow={(mb) => mb ? movePrev() : moveNext()} />),
					children: (<FeedItem item={i} />)
				}
			)
		}), [items, feeds, tags, domRefs, keyIndex, movePrev, moveNext])

	const keys = React.useMemo(() => panelItems.map(i => i.key), [panelItems])
	const activeKey = React.useMemo(() => keys && keyIndex > -1 ? keys[keyIndex] : undefined, [keys, keyIndex])

	React.useEffect(() => {
		if (!activeKey) return

		const ref = domRefs.current[activeKey]
		if (!ref) return
		if (!elementIsVisibleInViewport(ref))
			ref.scrollIntoView({ behavior: "smooth" })
	}, [activeKey])
	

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

/**
 * Check if the element is visible in the viewport,
 * adapter from https://www.30secondsofcode.org/js/s/element-is-visible-in-viewport/
 * @param el The element to check visiblity of
 * @param partiallyVisible If true, allow the element to be only partially visible in the viewport
 * @returns true if the element is visible, false if nto
 */
const elementIsVisibleInViewport = (el: HTMLElement, partiallyVisible = false) => {
	const { top, left, bottom, right } = el.getBoundingClientRect()
	const { innerHeight, innerWidth } = window
	return partiallyVisible
		? ((top > 0 && top < innerHeight) ||
			(bottom > 0 && bottom < innerHeight)) &&
		((left > 0 && left < innerWidth) || (right > 0 && right < innerWidth))
		: top >= 0 && left >= 0 && bottom <= innerHeight && right <= innerWidth
}