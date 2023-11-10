import { useToken } from "hooks"
import React from "react"
import { useParams } from "react-router-dom"
import { ItemList } from "components/ItemList"
import { useTagItems } from "hooks/useTagItems"

export const Tag: React.FC = () => {
	const { id } = useParams()
	const [ token ] = useToken()

	const { status, data: items, error } = useTagItems(id, token)

	return <ItemList key={`itmlist-tag-${id}`} items={items} status={status} error={error} />
}