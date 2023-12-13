import React from "react"
import { Collapse, CollapseProps, Empty } from "antd"
import { useFeeds, useToken } from "hooks"
import { FeedActions, FeedHeader, FeedEditorButtons, EditFeedForm, PageLayout, PageHeader, ImportExport } from "components"
import { EditOutlined } from "@ant-design/icons"

export const FeedEditor: React.FC = () => {
	const [ token ] = useToken()
	const { status, data } = useFeeds(token)

	if (status == "pending") return (<Empty>Loading feeds...</Empty>)

	const items: CollapseProps["items"] = data?.map(f => ({
		label: <FeedHeader feed={f} />,
		extra: <FeedActions feed={f} />,
		children: <EditFeedForm feed={f} />
	}))
	
	return (
		<PageLayout header={<PageHeader icon={<EditOutlined />} extras={<ImportExport />}>Edit feeds</PageHeader>}>
			<Collapse items={items} />
			<FeedEditorButtons />
		</PageLayout>
	)
}