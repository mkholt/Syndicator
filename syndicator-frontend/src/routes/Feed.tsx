import { useToken } from "hooks"
import { useFeedItems } from "hooks/useFeedItems"
import React from "react"
import { useParams } from "react-router-dom"
import { ItemList } from "components/ItemList"

export const Feed: React.FC = () => {
	const { id } = useParams()
	const [ token ] = useToken()

	const { status, data: items, error } = useFeedItems(id, token)

	return <ItemList items={items} status={status} error={error} />
}