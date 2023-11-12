import { Space } from "antd"
import { Item } from "models"
import React from "react"
import { useMemo } from "react"

export interface ItemHeaderProps {
	item: Item
}

export const ItemHeader = React.forwardRef(function ItemHeader({item}: ItemHeaderProps, ref: React.ForwardedRef<HTMLDivElement>) {
	const author = useMemo(() => item.author ? "by " + item.author : "", [item])

	return (
		<Space ref={ref}>
			{item.title}
			<em>{author}</em>
		</Space>
	)
})