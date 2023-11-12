import { useFeedItems } from "hooks/useFeedItems"
import React from "react"
import { useParams } from "react-router-dom"
import { ItemView } from "components"

export const Feed: React.FC = () => {
	const { id } = useParams()

	const { status, data: items, error } = useFeedItems(id)

	return <ItemView key={`itmlist-feed-${id}`} items={items} status={status} error={error} />
}