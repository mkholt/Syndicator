import { useTags, useToken } from "hooks"
import React from "react"
import { useParams } from "react-router-dom"
import { useTagItems } from "hooks"
import { ItemView, PageHeader, PageLayout, UnreadToggle } from "components"
import { TagTwoTone } from "@ant-design/icons"
import MarkAsReadButton from "components/MarkAsReadButton"
import { useQueryClient } from "@tanstack/react-query"

export const Tag: React.FC = () => {
	const { id } = useParams()
	const [ token ] = useToken()
	const queryClient = useQueryClient()

	const { status, data: items, error } = useTagItems(id, token)
	const { data: tags } = useTags(token)

	const tag = React.useMemo(() => tags?.find(t => t.id === parseInt(id ?? "")), [tags, id])

	const extras = [
		<UnreadToggle key="show-unread" />,
		<MarkAsReadButton key="mark-all-read" itemIds={items?.filter(i => i.unread).map(i => i.itemId) ?? []} onMarked={() => queryClient.invalidateQueries({ queryKey: ["tag", id, "items"] })} />
	]

	return (
		<PageLayout header={<PageHeader icon={tag ? <TagTwoTone twoToneColor={tag.color} /> : <></>} extras={extras} >{tag?.name}</PageHeader>}>
			<ItemView key={`itmlist-tag-${id}`} items={items} status={status} error={error} />
		</PageLayout>
	)
}