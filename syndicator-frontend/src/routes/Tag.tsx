import { useToken } from "hooks"
import React from "react"
import { useParams } from "react-router-dom"
import { useTagItems } from "hooks"
import { ItemView, PageLayout } from "components"

export const Tag: React.FC = () => {
	const { id } = useParams()
	const [ token ] = useToken()

	const { status, data: items, error } = useTagItems(id, token)

	return (
		<PageLayout>
			<ItemView key={`itmlist-tag-${id}`} items={items} status={status} error={error} />
		</PageLayout>
	)
}