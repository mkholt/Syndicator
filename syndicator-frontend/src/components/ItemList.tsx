import { Collapse, Empty, Spin } from "antd"
import { ItemActions, ItemHeader } from "components"
import { Item } from "models"
import React from "react"
import { UseQueryResult } from "react-query"

const { Panel } = Collapse

export type ItemListProps = {
	items?: Item[]
	status: UseQueryResult["status"]
	error?: unknown
}

export const ItemList: React.FC<ItemListProps> = ({items, status, error}) => {
	if (status == "loading" || !items) return (<Spin />)
	if (status == "error") return (<>Error: {JSON.stringify(error)}</>)

	if (items.length == 0) return (<Empty description="No items :(" />)

	return (
		<Collapse>
			{items.map(i => (
				<Panel key={`itm-${i.itemId}`} header={<ItemHeader item={i} />} extra={<ItemActions item={i} />}>
					{i.content ? (
						<div dangerouslySetInnerHTML={{__html: i.content}} />
					) : (
						<em>No post content. <a href={i.link} target="_blank" rel="noreferrer">Visit page</a></em>
					)}
				</Panel>
			))}
		</Collapse>
	)
}