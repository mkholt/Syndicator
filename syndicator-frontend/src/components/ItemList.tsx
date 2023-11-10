import React from "react"
import { Collapse, CollapseProps, Empty, Spin } from "antd"
import { ItemActions, ItemHeader } from "components"
import { Item } from "models"
import { useHotkeys } from "react-hotkeys-hook"
import { UseQueryResult, useQueryClient } from "@tanstack/react-query"

export type ItemListProps = {
	items?: Item[]
	status: UseQueryResult["status"]
	error?: unknown
}

export const ItemList: React.FC<ItemListProps> = ({items, status, error}) => {
	const [keyIndex, setKeyIndex] = React.useState(0)

	const queryClient = useQueryClient()

	useHotkeys("t", () => setKeyIndex(k => (k+1)%(items?.length ?? 0)), [items])
	useHotkeys("shift+t", () => setKeyIndex(k => k == 0 ? (items?.length ?? 0) - 1 : k -1), [items])
	useHotkeys("r", () => queryClient.invalidateQueries())

	const callback = (k: CollapseProps["activeKey"]) => {
		const idx = (Array.isArray(k))
			? (k.length ? keys.indexOf(k[0]) : -1)
			: keys.indexOf(k)

		setKeyIndex(idx)
	}

	if (status == "pending" || !items) return (<Spin />)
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
		<Collapse accordion items={panelItems} activeKey={keys[keyIndex]} onChange={callback} />
	)
}