import React from "react"
import { useParams } from "react-router-dom"
import { useTags } from "hooks"
import { ItemView, PageHeader, UnreadToggle } from "components"

export function Tag() {
	const { id } = useParams()
	const tag = useTags().data?.find((t) => t.id === Number(id))
	return (
		<ItemView
			key={id}
			filters={{ tagId: id }}
			header={<PageHeader extras={<UnreadToggle />}>{tag?.name}</PageHeader>}
		/>
	)
}
