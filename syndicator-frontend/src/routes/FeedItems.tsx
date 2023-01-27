import { Collapse } from "antd"
import { ItemActions } from "components/ItemActions"
import { ItemHeader } from "components/ItemHeader"
import { useApi } from "hooks"
import { Feed } from "models"
import React from "react"
import { useLoaderData } from "react-router-dom"

const { Panel } = Collapse

export const FeedItems: React.FC = () => {
	const [ feedId ] = useLoaderData() as string[]
	const data = useApi<Feed>(`feeds/${feedId}`, [feedId])

	return (
		<Collapse>
			{data?.items?.map(i => (
				<Panel key={`itm-${i.itemId}`} header={<ItemHeader item={i} />} extra={<ItemActions item={i} feed={data} />}>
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