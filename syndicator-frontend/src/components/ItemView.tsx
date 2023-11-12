import React from "react"
import type { QueryStatus } from "hooks"
import type { Item } from "models"
import { Empty, Spin } from "antd"
import { ItemList } from "./ItemList"

export type ItemViewProps = {
	items?: Item[]
	status: QueryStatus
	error?: unknown
}

export const ItemView: React.FC<ItemViewProps> = ({items, status, error}) => {
	if (status == "pending" || !items) return (<Empty description="Loading..."><Spin /></Empty>)
	if (status == "error") return (<>Error: {JSON.stringify(error)}</>)

	return <ItemList items={items} />
}
