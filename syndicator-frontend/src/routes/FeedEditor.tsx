import React from "react"
import { Collapse, CollapseProps, Empty, Button, Checkbox } from "antd"
import { useFeeds } from "hooks"
import { FeedActions, FeedHeader, FeedEditorButtons, EditFeedForm, ImportExport } from "components/feedEditor"
import { PageLayout, PageHeader } from "components"
import { EditOutlined } from "@ant-design/icons"

export const FeedEditor: React.FC = () => {
	const [showDisabled, setShowDisabled] = React.useState(false)
	const { status, data, refetch } = useFeeds()

	if (status == "pending") return (<Empty>Loading feeds...</Empty>)

	if (!data) return <Button onClick={() => refetch()}>Retry loading subscriptions</Button>

	const items: CollapseProps["items"] = data.filter(f => showDisabled || !f.disabled).map(f => ({
		key: String(f.id),
		label: <FeedHeader feed={f} />,
		extra: <FeedActions feed={f} />,
		children: <EditFeedForm feed={f} />
	}))
	
	return (
		<PageLayout header={<PageHeader icon={<EditOutlined />} extras={<ImportExport />}>Edit feeds</PageHeader>}>
			<Checkbox checked={showDisabled} onChange={e => setShowDisabled(e.target.checked)}>
				Show disabled feeds ({data.filter(f => f.disabled).length})
			</Checkbox>
			{items.length > 0 && <Collapse items={items} />}
			<FeedEditorButtons />
		</PageLayout>
	)
}