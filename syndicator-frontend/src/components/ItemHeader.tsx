import { Space } from "antd"
import { Item } from "models"
import React from "react"
import { useMemo } from "react"

export interface ItemHeaderProps {
	item: Item
}

export const ItemHeader: React.FC<ItemHeaderProps> = ({item}) => {
	const author = useMemo(() => item.author ? "by " + item.author : "", [item])

	return (
		<Space>
			{item.title}
			<span style={{ fontSize: ".8em" }}>{author}</span>
		</Space>
	)
}