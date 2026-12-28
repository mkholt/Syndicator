import { editor, panelTitle, toolbar } from "../components/feedEditor/FeedEditor.module.css"
import { WebhookButton } from "components/feedEditor/WebhookButton"
import React from "react"
import { Collapse, CollapseProps, Empty, Button, Checkbox, Flex } from "antd"
import { useFeeds, useHeaderMenu } from "hooks"
import { FeedActions, FeedHeader, FeedEditorButtons, EditFeedForm, ImportExport } from "components/feedEditor"
import { PageLayout, PageHeader } from "components"
import { EditOutlined, MoreOutlined } from "@ant-design/icons"

const filters = ["All", "Successful", "Failed"] as const

export const FeedEditor: React.FC = () => {
	const { status, data, refetch } = useFeeds()
	const compact = !!useHeaderMenu()
	const [moreOpen, setMoreOpen] = React.useState(false)
	const [showDisabled, setShowDisabled] = React.useState(false)
	const [filter, setFilter] = React.useState<(typeof filters)[number]>("All")

	if (!data)
		return (
			<PageLayout header={<PageHeader>Edit feeds</PageHeader>}>
				{status === "pending" ? (
					<Empty>Loading feeds...</Empty>
				) : (
					<Button onClick={() => refetch()}>Retry loading subscriptions</Button>
				)}
			</PageLayout>
		)

	const visible = data.filter(
		(f) => (showDisabled || !f.disabled) && (filter === "All" || f.status?.status === (filter === "Successful"))
	)
	const items: CollapseProps["items"] = visible.map((f) => ({
		key: String(f.id),
		label: <FeedHeader feed={f} />,
		extra: <FeedActions feed={f} />,
		children: <EditFeedForm feed={f} />
	}))

	const tools = [<WebhookButton key="webhook" />, <ImportExport key="opml" />]
	const buttons = <FeedEditorButtons compact={compact} />
	return (
		<PageLayout
			header={
				<PageHeader
					icon={!compact && <EditOutlined />}
					extras={
						compact ? (
							<>
								{buttons}
								<Button
									aria-label="More feed actions"
									title="More feed actions"
									aria-expanded={moreOpen}
									aria-controls="feed-tools"
									icon={<MoreOutlined />}
									onClick={() => setMoreOpen(!moreOpen)}
								/>
							</>
						) : (
							tools
						)
					}
				>
					Edit feeds
				</PageHeader>
			}
		>
			{compact ? (
				<div id="feed-tools" hidden={!moreOpen} className={toolbar}>
					<Flex gap="small" wrap>
						{tools}
					</Flex>
				</div>
			) : (
				buttons
			)}
			<Flex role="group" aria-label="Latest sync result" gap="small" wrap className={toolbar}>
				{filters.map((option) => (
					<Button
						key={option}
						aria-pressed={filter === option}
						type={filter === option ? "primary" : "default"}
						onClick={() => setFilter(option)}
					>
						{option}
					</Button>
				))}
				<Checkbox checked={showDisabled} onChange={(e) => setShowDisabled(e.target.checked)}>
					Show disabled feeds ({data.filter((f) => f.disabled).length})
				</Checkbox>
			</Flex>
			{items.length ? (
				<Collapse className={editor} classNames={{ title: panelTitle }} items={items} />
			) : (
				<Empty description="No matching feeds" />
			)}
		</PageLayout>
	)
}
