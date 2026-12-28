import React from "react"
import { TagTwoTone } from "@ant-design/icons"
import { Button, ColorPicker, Input, Popconfirm, Space } from "antd"
import { editor, list, summary, name, fields, actions, remove, panelBody, palette } from "./TagList.module.css"
import { BaseTag } from "models"

const themeColors = {
	Red: "#cf1322",
	Orange: "#d46b08",
	Gold: "#d4a017",
	Green: "#389e0d",
	Teal: "#08979c",
	Blue: "#1677ff",
	Indigo: "#2f54eb",
	Purple: "#722ed1",
	Pink: "#c41d7f",
	Slate: "#475569"
}

export type TagRow = { key: string; name: string; color: string } & (
	{ draft: true; id?: never } | { draft: false; id: number }
)
type Props = {
	data: BaseTag[]
	write: (change: { row: TagRow; remove?: boolean }) => Promise<unknown>
}

export function TagList({ data, write }: Props) {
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
	function renderRow(row: TagRow) {
		if (!edits[row.key])
			return (
				<div className={summary}>
					<TagTwoTone aria-hidden="true" twoToneColor={row.color} />
					<span className={name}>{row.name}</span>
					<Button onClick={() => edit(row)}>Edit</Button>
				</div>
			)
		const busy = states[row.key] === "busy"
		return (
			<form
				onSubmit={(event) => {
					event.preventDefault()
					void submit(row)
				}}
			>
				<div className={fields}>
					<label>
						Tag name
						<Input
							autoFocus
							size="large"
							disabled={busy}
							value={row.name}
							onChange={(e) => edit({ ...row, name: e.target.value })}
						/>
					</label>
					<div>
						Color
						<Space.Compact block size="large">
							<ColorPicker
								disabled={busy}
								disabledAlpha
								panelRender={(panel) => (
									<div className={panelBody}>
										{panel}
										<div className={palette} role="group" aria-label="Theme colors">
											<strong>Theme colors</strong>
											{Object.entries(themeColors).map(([label, color]) => (
												<button
													key={label}
													type="button"
													title={label}
													aria-label={label}
													aria-pressed={row.color.trim().toLowerCase() === color}
													disabled={busy}
													onClick={() => edit({ ...row, color })}
												>
													<svg viewBox="0 0 32 32" aria-hidden="true">
														<circle cx="16" cy="16" r="15" fill={color} />
													</svg>
												</button>
											))}
										</div>
									</div>
								)}
								value={row.color}
								onChange={(color) => edit({ ...row, color: color.toHexString() })}
							>
								<Button disabled={busy} icon={<TagTwoTone aria-hidden="true" twoToneColor={row.color} />}>
									Pick color
								</Button>
							</ColorPicker>
							<Input
								disabled={busy}
								aria-label="Tag color"
								value={row.color}
								onChange={(e) => edit({ ...row, color: e.target.value })}
							/>
						</Space.Compact>
					</div>
				</div>
				<div className={actions}>
					<Button type="primary" htmlType="submit" loading={busy} disabled={!row.name.trim() || !row.color.trim()}>
						Save
					</Button>
					<Button disabled={busy} onClick={() => cancel(row.key)}>
						Cancel
					</Button>
					{!row.draft && (
						<Popconfirm title="Delete tag from all subscriptions?" onConfirm={() => submit(row, true)}>
							<Button className={remove} type="text" danger disabled={busy}>
								Delete
							</Button>
						</Popconfirm>
					)}
				</div>
				{states[row.key] === "failed" && <span role="alert">Change failed. Check the values and try again.</span>}
			</form>
		)
	}
	const rows: TagRow[] = Object.values(edits).filter((t) => t.draft)
	for (const t of data) rows.push(edits[t.id] ?? { ...t, draft: false, key: String(t.id) })
	return (
		<div className={editor}>
			<Button
				type="primary"
				onClick={() => edit({ draft: true, key: crypto.randomUUID(), name: "", color: "#1677ff" })}
			>
				Add tag
			</Button>
			<ul className={list} aria-label="Tags">
				{rows.map((row) => (
					<li key={row.key}>{renderRow(row)}</li>
				))}
			</ul>
		</div>
	)
}
