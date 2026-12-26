import { Space } from "antd"
import { ClockCircleOutlined, UserOutlined } from "@ant-design/icons"
import { Item } from "models"
import React, { useMemo } from "react"

export interface ItemHeaderProps {
	item: Item
}

export const ItemHeader = React.forwardRef(function ItemHeader(
	{ item }: ItemHeaderProps,
	ref: React.ForwardedRef<HTMLDivElement>
) {
	const author = useMemo(
		() =>
			item.author ? (
				<em>
					<UserOutlined /> by {item.author}
				</em>
			) : (
				""
			),
		[item]
	)

	return (
		<Space ref={ref}>
			{item.title}
			{author}
			<ClockCircleOutlined />
			{item.datetime?.toLocaleString("en-GB")}
		</Space>
	)
})
