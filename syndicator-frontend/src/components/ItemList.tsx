import React from "react"
import { Collapse, CollapseProps, Empty, Spin } from "antd"
import { ItemActions, ItemHeader } from "components"
import { Item } from "models"
import { useHotkeys } from "react-hotkeys-hook"
import { UseQueryResult, useQueryClient } from "@tanstack/react-query"
import { useItemAction } from "hooks"
import { ItemOperation } from "models/enums"

export type ItemListProps = {
	items?: Item[]
	status: UseQueryResult["status"]
	error?: unknown
}

export const ItemList: React.FC<ItemListProps> = ({items, status, error}) => {
	const [keyIndex, setKeyIndex] = React.useState(0)
	const domRefs = React.useRef<Record<string, HTMLElement|null>>({})

	const queryClient = useQueryClient()
	const [itemAction, contextHolder] = useItemAction()

	const panelItems = React.useMemo(() => {
		if (!items) return []

		return items.map<NonNullable<CollapseProps["items"]>[number]>(i => (
			{
				key: `itm-${i.itemId}`,
				label: (<ItemHeader item={i} ref={r => domRefs.current[`itm-${i.itemId}`] = r} />),
				extra: (<ItemActions item={i} />),
				children: (
					i.content ? (
						<div dangerouslySetInnerHTML={{ __html: i.content }} />
					) : (
						<em>No post content. <a href={i.link} target="_blank" rel="noreferrer">Visit page</a></em>
					)
				)
			}
		))
	}, [items, domRefs])

	const keys = React.useMemo(() => panelItems.map(i => i.key), [panelItems])
	const currentItem = React.useMemo(() => items && keyIndex > -1 ? items[keyIndex] : undefined, [items, keyIndex])
	const activeKey = React.useMemo(() => keys && keyIndex > -1 ? keys[keyIndex] : undefined, [keys, keyIndex])

	React.useEffect(() => {
		if (!activeKey) return

		const ref = domRefs.current[activeKey]
		if (!ref) return
		if (!elementIsVisibleInViewport(ref))
			ref.scrollIntoView({ behavior: "smooth" })
	}, [activeKey])
	
	const nextKey = React.useCallback((k: number) => (k+1)%(items?.length ?? 0), [items])
	const prevKey = React.useCallback((k: number) => k == 0 ? (items?.length ?? 0) - 1 : k -1, [items])

	const moveNext = React.useCallback(() => setKeyIndex(k => nextKey(k)), [nextKey])
	const movePrev = React.useCallback(() => setKeyIndex(k => prevKey(k)), [prevKey])
	const throwItem = React.useCallback(async (moveBack?: boolean) => {
		if (!currentItem) return

		await itemAction(currentItem, ItemOperation.Read)
		if (moveBack) {
			movePrev()
		}
	}, [currentItem, movePrev])
	const toggleStar = React.useCallback(async () => {
		if (!currentItem) return

		if (currentItem.starred) {
			await itemAction(currentItem, ItemOperation.Unstar)
		} else {
			await itemAction(currentItem, ItemOperation.Star)
		}
	}, [currentItem])

	useHotkeys(["j", "right"], moveNext, [moveNext])
	useHotkeys(["k", "left",], movePrev, [movePrev])

	useHotkeys("s", () => toggleStar(), [toggleStar])
	useHotkeys("t", () => throwItem(), [throwItem])
	useHotkeys("shift+t", () => throwItem(true), [throwItem])
	useHotkeys("v", () => currentItem?.link ? window.open(currentItem.link, "_blank")?.focus() : undefined, [currentItem])
	useHotkeys("r", () => queryClient.invalidateQueries())

	const callback = (k: CollapseProps["activeKey"]) => {
		const idx = (Array.isArray(k))
			? (k.length ? keys.indexOf(k[0]) : -1)
			: keys.indexOf(k)

		setKeyIndex(idx)
	}

	if (status == "pending" || !items) return (<Empty description="Loading..."><Spin /></Empty>)
	if (status == "error") return (<>Error: {JSON.stringify(error)}</>)
	if (items.length == 0) return (<Empty description="No items :(" />)

	return (
		<>
			{contextHolder}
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