import React from "react"
import { useParams } from "react-router-dom"
import { FeedPageHeader, ItemView } from "components"

export function Feed() {
	const { id } = useParams()
	return <ItemView key={id} filters={{ feedId: id }} header={<FeedPageHeader feedId={Number(id)} />} />
}
