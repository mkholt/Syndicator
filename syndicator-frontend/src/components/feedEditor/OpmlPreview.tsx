import React from "react"
import { FileTextOutlined, SearchOutlined } from "@ant-design/icons"
import { Button, Flex, Input, Modal, Pagination, Progress, Tag, Typography, theme } from "antd"
import type { Entry } from "lib/opml"

const statuses = {
	ready: { label: "Ready", color: "blue" },
	created: { label: "Added", color: "green" },
	existing: { label: "Existing", color: "cyan" },
	failed: { label: "Failed", color: "red" },
	skipped: { label: "Skipped", color: "orange" }
}
type Status = keyof typeof statuses
type Row = Entry | { status: "skipped"; reason: string }
type Props = {
	filename: string
	entries: Entry[]
	skipped: string[]
	saving: boolean
	progress: number
	onImport: (entries: Entry[]) => void
	onClose: () => void
}
const pageSize = 25

export function OpmlPreview({ filename, entries, skipped, saving, progress, onImport, onClose }: Props) {
	const { token } = theme.useToken()
	const [filter, setFilter] = React.useState<Status | "all">("all")
	const [query, setQuery] = React.useState("")
	const [page, setPage] = React.useState(1)
	const rows: Row[] = [...entries, ...skipped.map((reason) => ({ status: "skipped" as const, reason }))]
	const counts = { ready: 0, created: 0, existing: 0, failed: 0, skipped: 0 }
	for (const row of rows) counts[row.status]++
	const pending = entries.filter((e) => e.status === "ready" || e.status === "failed")
	const title = saving
		? "Importing subscriptions"
		: counts.ready
			? "Review subscriptions"
			: counts.failed
				? "Some feeds failed to import"
				: entries.length
					? "Import complete"
					: "No feeds to import"
	const search = query.trim().toLowerCase()
	const matches = rows.filter((row) => {
		if (filter !== "all" && row.status !== filter) return false
		if (!search) return true
		const fields = row.status === "skipped" ? [row.reason] : [row.name, row.url, ...row.tags]
		return fields.some((field) => field.toLowerCase().includes(search))
	})
	const options = ["all", ...Object.keys(statuses)] as (Status | "all")[]
	return (
		<Modal
			open
			centered
			width={720}
			title={title}
			closable={!saving}
			onCancel={() => !saving && onClose()}
			cancelText={counts.ready ? "Cancel" : "Close"}
			cancelButtonProps={{ disabled: saving }}
			confirmLoading={saving}
			okText={counts.failed && !counts.ready ? "Retry failures" : "Confirm import"}
			okButtonProps={{ style: { display: !saving && !pending.length ? "none" : undefined } }}
			onOk={() => {
				setFilter("all")
				setQuery("")
				setPage(1)
				onImport(pending)
			}}
		>
			<Flex vertical gap={12} style={{ overflowWrap: "anywhere" }}>
				<Typography.Text type="secondary">
					<FileTextOutlined /> {filename} · {entries.length} unique {entries.length === 1 ? "feed" : "feeds"}
				</Typography.Text>
				{saving ? (
					<Progress percent={progress} status="active" />
				) : counts.ready > 0 ? (
					<div>Folders become tags. Matching URLs keep their names and merge tags. Articles download later.</div>
				) : counts.failed > 0 ? (
					<div>Retrying only affects failed feeds.</div>
				) : (
					!entries.length && <div>Check the skipped entries below, then choose another OPML file.</div>
				)}
				<Flex wrap gap={6} role="status" aria-label="Import summary">
					{options.map((status) => {
						const count = status === "all" ? rows.length : counts[status]
						if (!count) return null
						return (
							<Button
								key={status}
								type={filter === status ? "primary" : "default"}
								aria-pressed={filter === status}
								disabled={saving}
								onClick={() => {
									setFilter(status)
									setPage(1)
								}}
							>
								{status === "all" ? "All" : statuses[status].label} ({count})
							</Button>
						)
					})}
				</Flex>
				<Input
					prefix={<SearchOutlined />}
					allowClear
					aria-label="Search subscriptions"
					placeholder="Search names, URLs or tags"
					value={query}
					onChange={(event) => {
						setQuery(event.target.value)
						setPage(1)
					}}
				/>
				<ul
					key={`${filter}-${query}-${page}`}
					aria-label="Subscriptions"
					style={{
						listStyle: "none",
						margin: 0,
						padding: 0,
						maxHeight: "40dvh",
						overflow: "auto",
						borderBlock: `1px solid ${token.colorBorderSecondary}`
					}}
				>
					{!matches.length && (
						<li style={{ padding: 20, textAlign: "center" }}>No matches. Try another search or filter.</li>
					)}
					{matches.slice((page - 1) * pageSize, page * pageSize).map((row, index) => (
						<li
							key={row.status === "skipped" ? index : row.url}
							style={{ paddingBlock: 12, borderTop: index ? `1px solid ${token.colorBorderSecondary}` : undefined }}
						>
							<PreviewRow row={row} />
						</li>
					))}
				</ul>
				{matches.length > pageSize && (
					<Pagination
						simple
						showSizeChanger={false}
						current={page}
						pageSize={pageSize}
						total={matches.length}
						onChange={setPage}
					/>
				)}
				{!saving && pending.length > 0 && matches.length !== rows.length && (
					<Typography.Text type="secondary">
						{matches.length} of {rows.length} entries match. Filters don’t change which feeds are imported.
					</Typography.Text>
				)}
			</Flex>
		</Modal>
	)
}

function PreviewRow({ row }: { row: Row }) {
	return (
		<Flex align="start" justify="space-between" gap={8}>
			{row.status === "skipped" ? (
				<span>{row.reason}</span>
			) : (
				<Flex vertical gap={4}>
					<strong>{row.name}</strong>
					{row.name !== row.url && <Typography.Text type="secondary">{row.url}</Typography.Text>}
					{!!row.tags.length && (
						<Flex wrap gap={4}>
							{row.tags.map((tag) => (
								<Tag key={tag} style={{ whiteSpace: "normal" }}>
									{tag}
								</Tag>
							))}
						</Flex>
					)}
				</Flex>
			)}
			<Tag color={statuses[row.status].color}>{statuses[row.status].label}</Tag>
		</Flex>
	)
}
