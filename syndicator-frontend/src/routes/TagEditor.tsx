import React from "react"
import { ActionProps, useAction, useTags, useToken } from "hooks"
import { FeedEditorButtons, PageLayout, PageHeader, EditableTable, EditableColumnType } from "components"
import { TagsOutlined } from "@ant-design/icons"
import type { BaseTag } from "models"
import { Empty } from "antd"

type KeyedTag = BaseTag & { key: React.Key, isNew?: boolean }

export const TagEditor: React.FC = () => {
	const [ token ] = useToken()
	const { status, data } = useTags(token)
	const maxId = React.useMemo(() => Math.max(...(data?.map(d => d.id) ?? [0])), [data])
	const [ action, contextHolder ] = useAction()

	const onSave = async (itm: KeyedTag) => {
		const { isNew, ...tag } = itm

		const actionProps: ActionProps = {
			method: isNew ? "POST" : "PATCH",
			path: isNew ? "tags" : `tags/${itm.id}`,
			body: tag,
			messages: {
				success: "Tag saved",
				error: "An error occurred saving the tag",
				loading: "Saving tag"
			}
		}

		await action(actionProps)
	}

	if (status == "pending") return (<Empty>Loading tags...</Empty>)

	// const items: CollapseProps["items"] = data?.map(t => ({
	// 	label: <TagHeader tag={t} />,
	// 	children: <TagForm tag={t} />
	// }))

	const columns: EditableColumnType<KeyedTag>[] = [
		{
			title: "Name",
			dataIndex: "name",
			width: "30%",
			editable: true
		},
		{
			title: "Color",
			dataIndex: "color",
			editable: true,
			dataType: "color"
		}
	]
	
	return (
		<PageLayout header={<PageHeader icon={<TagsOutlined />}>Edit Tags</PageHeader>}>
			{contextHolder}
			<EditableTable<KeyedTag>
				columns={columns}
				data={data?.map(d => ({...d, key: d.id})) ?? []}
				empty={() => ({ id: maxId + 1, key: maxId + 1, name: "New Tag", color: "#000" })}
				onSave={onSave}
			/>
			<FeedEditorButtons />
		</PageLayout>
	)
}