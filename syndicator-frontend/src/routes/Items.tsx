import { NotificationFilled, StarFilled } from "@ant-design/icons"
import { useQueryClient } from "@tanstack/react-query"
import { ItemView, PageHeader, PageLayout } from "components"
import MarkAsReadButton from "components/MarkAsReadButton"
import { ItemFilter, useItems, useToken } from "hooks"
import React from "react"

export interface ItemsProps {
	variant: ItemFilter
}

export const UnreadItems = () => <Items variant="unread" />
export const StarredItems = () => <Items variant="starred" />

export const Items: React.FC<ItemsProps> = ({variant}) => {
	const [ token ] = useToken()
	const { status, data, error } = useItems(variant, token)
	const queryClient = useQueryClient()

	const headerText = `All ${variant}`
	const icon = variant == "unread" ? <NotificationFilled /> : <StarFilled />

	const extras = <MarkAsReadButton itemIds={data?.filter(i => i.unread).map(i => i.itemId) ?? []} onMarked={() => queryClient.invalidateQueries({ queryKey: ["items", variant] })} />

	return  (
		<PageLayout header={<PageHeader icon={icon} extras={extras}>{headerText}</PageHeader>}>
			<ItemView key={`itmlist-items-${variant}`} status={status} error={error} items={data} />
		</PageLayout>
	)
}