import { NotificationFilled, StarFilled } from "@ant-design/icons"
import { ItemView, PageHeader, PageLayout } from "components"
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

	const headerText = `All ${variant}`
	const icon = variant == "unread" ? <NotificationFilled /> : <StarFilled />

	return  (
		<PageLayout header={<PageHeader icon={icon}>{headerText}</PageHeader>}>
			<ItemView key={`itmlist-items-${variant}`} status={status} error={error} items={data} />
		</PageLayout>
	)
}