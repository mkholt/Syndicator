import React from "react"
import { Link, useParams } from "react-router-dom"
import { ItemView, PageHeader } from "components"

export function AllItems() {
	const { itemId } = useParams()
	return (
		<ItemView
			key={itemId}
			filters={{ startAt: itemId }}
			header={
				itemId ? (
					<PageHeader extras={<Link to="/articles">All articles</Link>}>From this article</PageHeader>
				) : (
					<PageHeader>All articles</PageHeader>
				)
			}
		/>
	)
}
export const UnreadItems = () => <ItemView filters={{ filter: "unread" }} header={<PageHeader>Unread</PageHeader>} />
export const StarredItems = () => <ItemView filters={{ filter: "starred" }} header={<PageHeader>Starred</PageHeader>} />
