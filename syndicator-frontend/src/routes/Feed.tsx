import { useFeedItems } from "hooks/useFeedItems"
import React from "react"
import { useParams } from "react-router-dom"
import { ItemView } from "components"
import { useToken } from "hooks"

export const Feed: React.FC = () => {
	const { id } = useParams()
	const [ token ] = useToken()

	const { status, data: items, error } = useFeedItems(id, token)

	return <ItemView key={`itmlist-feed-${id}`} items={items} status={status} error={error} />
}