import { Card } from "antd"
import { useApi } from "hooks"
import { Item } from "models"
import React from "react"
import { useLoaderData } from "react-router-dom"

export const FeedItems: React.FC = () => {
	const [ feedId ] = useLoaderData() as string[]
	const data = useApi<Item[]>(`feeds/${feedId}/items`, [feedId])

	return (
		<div>
			{data?.map(i => (
				<Card key={`itm-${i.itemId}`} title={i.title} extra={<a href={i.link}>Open</a>}>
					{i.content}
				</Card>
			))}
		</div>
	)
}