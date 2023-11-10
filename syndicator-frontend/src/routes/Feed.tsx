import { useFeedItems } from "hooks/useFeedItems"
import React from "react"
import { useParams } from "react-router-dom"
import { ItemList } from "components/ItemList"

export const Feed: React.FC = () => {
	const { id } = useParams()

	const { status, data: items, error } = useFeedItems(id)

	return <ItemList key={`itmlist-feed-${id}`} items={items} status={status} error={error} />
}