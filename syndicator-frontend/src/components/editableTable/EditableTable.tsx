import React from "react"
import { Button, Input, Popconfirm, Space, Table, Tag } from "antd"
import { BaseTag } from "models"

export type TagRow = { key: string; name: string; color: string } & (
	{ draft: true; id?: never } | { draft: false; id: number }
)
type Props = {
	data: BaseTag[]
	write: (change: { row: TagRow; remove?: boolean }) => Promise<unknown>
}

export function EditableTable({ data, write }: Props) {
	const [edits, setEdits] = React.useState<Record<string, TagRow>>({})
	const [states, setStates] = React.useState<Record<string, "busy" | "failed" | undefined>>({})
	function edit(row: TagRow) {
		setEdits((old) => ({ ...old, [row.key]: row }))
	}
	function cancel(key: string) {
		setEdits((old) => {
			const next = { ...old }
			delete next[key]
			return next
		})
		setStates((old) => ({ ...old, [key]: undefined }))
	}
	async function submit(row: TagRow, remove = false) {
		if (states[row.key] === "busy") return
		setStates((old) => ({ ...old, [row.key]: "busy" }))
		try {
			await write({ row, remove })
			cancel(row.key)
		} catch {
			setStates((old) => ({ ...old, [row.key]: "failed" }))
		}
	}
	function controls(row: TagRow) {
		if (!edits[row.key]) return <Button onClick={() => edit(row)}>Edit</Button>
		const busy = states[row.key] === "busy"
		return (
			<Space wrap>
				<Button loading={busy} disabled={!row.name.trim() || !row.color.trim()} onClick={() => submit(row)}>
					Save
				</Button>
				<Button disabled={busy} onClick={() => cancel(row.key)}>
					Cancel
				</Button>
				{!row.draft && (
					<Popconfirm title="Delete tag from all subscriptions?" onConfirm={() => submit(row, true)}>
						<Button danger disabled={busy}>
							Delete
						</Button>
					</Popconfirm>
				)}
				{states[row.key] === "failed" && <span role="alert">Change failed. Check the values and try again.</span>}
			</Space>
		)
	}
	const rows: TagRow[] = data.map((t) => edits[t.id] ?? { ...t, draft: false, key: String(t.id) })
	rows.push(...Object.values(edits).filter((t) => t.draft))
	return (
		<>
			<Button
				type="primary"
				onClick={() => edit({ draft: true, key: crypto.randomUUID(), name: "", color: "#1677ff" })}
			>
				Add tag
			</Button>
			<Table<TagRow>
				pagination={false}
				dataSource={rows}
				scroll={{ x: 560 }}
				columns={[
					...(["name", "color"] as const).map((field) => ({
						title: field === "name" ? "Name" : "Color",
						key: field,
						render: (_: unknown, row: TagRow) =>
							edits[row.key] ? (
								<Input
									disabled={states[row.key] === "busy"}
									aria-label={`Tag ${field}`}
									value={row[field]}
									onChange={(e) => edit({ ...row, [field]: e.target.value })}
								/>
							) : field === "color" ? (
								<Tag color={row.color}>{row.color}</Tag>
							) : (
								row.name
							)
					})),
					{ title: "Actions", render: (_, row) => controls(row) }
				]}
			/>
		</>
	)
}
