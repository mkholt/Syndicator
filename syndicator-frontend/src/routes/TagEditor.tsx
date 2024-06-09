import React from "react"
import { useTags, useToken } from "hooks"
import { FeedEditorButtons, PageLayout, PageHeader, EditableTable, EditableColumnType } from "components"
import { TagsOutlined } from "@ant-design/icons"
import type { TagCreate } from "models"
import { Empty } from "antd"

type KeyedTag = TagCreate & { key: React.Key }

export const TagEditor: React.FC = () => {
	const [ token ] = useToken()
	const { status, data } = useTags(token)

	if (status == "pending") return (<Empty>Loading tags...</Empty>)

	// const items: CollapseProps["items"] = data?.map(t => ({
	// 	label: <TagHeader tag={t} />,
	// 	children: <TagForm tag={t} />
	// }))

	const columns: EditableColumnType<TagCreate>[] = [
		{
			title: "Name",
			dataIndex: "name",
			width: "30%",
			editable: true
		},
		{
			title: "Color",
			dataIndex: "color",
			editable: true
		}
	]
	
	return (
		<PageLayout header={<PageHeader icon={<TagsOutlined />}>Edit Tags</PageHeader>}>
			<EditableTable<KeyedTag>
				columns={columns}
				data={data?.map(d => ({...d, key: d.id})) ?? []}
			/>
			<FeedEditorButtons />
		</PageLayout>
	)
}