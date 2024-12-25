import { LinkOutlined } from "@ant-design/icons"
import { Empty, Space, Typography } from "antd"
import { Item } from "models"
import React from "react"

export type FeedItemProps = {
	item: Item
}

const { Link } = Typography

export const FeedItem = ({ item }: FeedItemProps) => {
	return (
		item.content ? (
			<div dangerouslySetInnerHTML={{ __html: item.content }} />
		) : (
			<Space direction="vertical" align="center">
				<Empty description="This post was empty..." />
				{item.link ? (
					<Typography>
						<Link href={item.link} target="_blank" rel="noreferer"><LinkOutlined /> Visit page</Link>
					</Typography>
				) : (<></>)}
			</Space>
		)
	)
}
