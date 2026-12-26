import React from "react"
import { Collapse, CollapseProps, Empty, Button } from "antd"
import { useFeeds } from "hooks"
import { FeedActions, FeedHeader, FeedEditorButtons, EditFeedForm, ImportExport } from "components/feedEditor"
import { PageLayout, PageHeader } from "components"
import { EditOutlined } from "@ant-design/icons"

export const FeedEditor: React.FC = () => {
	const { status, data, refetch } = useFeeds()

	if (status == "pending") return (<Empty>Loading feeds...</Empty>)

	if (!data) return <Button onClick={() => refetch()}>Retry loading subscriptions</Button>

	const items: CollapseProps["items"] = data?.map(f => ({
		key: String(f.id),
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