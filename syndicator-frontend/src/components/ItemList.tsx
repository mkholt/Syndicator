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

	const queryClient = useQueryClient()
	const [itemAction, contextHolder] = useItemAction()

	const currentItem = React.useMemo(() => items ? items[keyIndex] : undefined, [items, keyIndex])
	
	const nextKey = React.useCallback((k: number) => (k+1)%(items?.length ?? 0), [items])
	const prevKey = React.useCallback((k: number) => k == 0 ? (items?.length ?? 0) - 1 : k -1, [items])

	const moveNext = React.useCallback(() => setKeyIndex(k => nextKey(k)), [nextKey])
	const movePrev = React.useCallback(() => setKeyIndex(k => prevKey(k)), [prevKey])
	const throwItem = React.useCallback(async (moveBack?: boolean) => {
		if (keyIndex === -1 || !currentItem) return

		await itemAction(currentItem, ItemOperation.Read)
		if (moveBack) {
			movePrev()
		}
	}, [keyIndex, currentItem, movePrev])

	useHotkeys(["j", "right"], moveNext, [moveNext])
	useHotkeys(["k", "left"], movePrev, [movePrev])
	useHotkeys("t", () => throwItem(), [throwItem])
	useHotkeys("shift+t", () => throwItem(true), [throwItem])
	useHotkeys("r", () => queryClient.invalidateQueries())
	useHotkeys("v", () => currentItem?.link ? window.open(currentItem.link, "_blank")?.focus() : undefined, [currentItem])

	const callback = (k: CollapseProps["activeKey"]) => {
		const idx = (Array.isArray(k))
			? (k.length ? keys.indexOf(k[0]) : -1)
			: keys.indexOf(k)

		setKeyIndex(idx)
	}

	if (status == "pending" || !items) return (<Empty description="Loading..."><Spin /></Empty>)
	if (status == "error") return (<>Error: {JSON.stringify(error)}</>)
	if (items.length == 0) return (<Empty description="No items :(" />)

	const panelItems: CollapseProps["items"] = items.map(i => (
		{
			key: `itm-${i.itemId}`,
			label: (<ItemHeader item={i} />),
			extra: (<ItemActions item={i} />),
			children: (
				i.content ? (
					<div dangerouslySetInnerHTML={{__html: i.content}} />
				) : (
					<em>No post content. <a href={i.link} target="_blank" rel="noreferrer">Visit page</a></em>
				)
			)
		}
	))

	const keys = panelItems.map(i => i.key)

	return (
		<>
			{contextHolder}
			<Collapse accordion items={panelItems} activeKey={keys[keyIndex]} onChange={callback} />
		</>
	)
}