import { useTags, useToken } from "hooks"
import React from "react"
import { useParams } from "react-router-dom"
import { useTagItems } from "hooks"
import { ItemView, PageHeader, PageLayout } from "components"
import { TagTwoTone } from "@ant-design/icons"

export const Tag: React.FC = () => {
	const { id } = useParams()
	const [ token ] = useToken()

	const { status, data: items, error } = useTagItems(id, token)
	const { data: tags } = useTags(token)

	const tag = React.useMemo(() => tags?.find(t => t.id === parseInt(id ?? "")), [tags, id])

	return (
		<PageLayout header={<PageHeader icon={tag ? <TagTwoTone twoToneColor={tag.color} /> : <></>}>{tag?.name}</PageHeader>}>
			<ItemView key={`itmlist-tag-${id}`} items={items} status={status} error={error} />
		</PageLayout>
	)
}