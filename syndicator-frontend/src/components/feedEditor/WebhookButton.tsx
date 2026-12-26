import { credentials } from "./FeedEditor.module.css"
import React from "react"
import { Button, Input, Modal, Radio, Space, Typography } from "antd"
import { useQueryClient } from "@tanstack/react-query"
import { useApi } from "lib"

type Issued = { id: number; key: string; secretUrl: boolean }
type Mode = "keep" | "url" | "header"

export function WebhookButton({ feedId }: { feedId?: number }) {
	const api = useApi()
	const client = useQueryClient()
	const [open, setOpen] = React.useState(false)
	const [name, setName] = React.useState("")
	const [busy, setBusy] = React.useState(false)
	const [failed, setFailed] = React.useState(false)
	const defaultMode = feedId ? "keep" : "url"
	const [mode, setMode] = React.useState<Mode>(defaultMode)
	const [issued, setIssued] = React.useState<Issued>()
	const label = feedId ? "Rotate webhook key" : "Add webhook"
	function close() {
		if (busy) return
		setOpen(false)
		setIssued(undefined)
		setFailed(false)
		setName("")
		setMode(defaultMode)
	}
	async function submit() {
		if (issued) return close()
		if (busy || (!feedId && !name.trim())) return
		setBusy(true)
		setFailed(false)
		try {
			const secretUrl = mode === "keep" ? undefined : mode === "url"
			const result = await api<Issued>({
				method: "POST",
				path: feedId ? `webhooks/${feedId}/rotate` : "webhooks",
				body: feedId ? { secretUrl } : { name: name.trim(), secretUrl }
			})
			setIssued(result)
			void client.invalidateQueries()
		} catch {
			setFailed(true)
		} finally {
			setBusy(false)
		}
	}
	return (
		<>
			<Button onClick={() => setOpen(true)}>{label}</Button>
			<Modal
				open={open}
				title={issued ? "Webhook ready" : label}
				onCancel={close}
				onOk={submit}
				confirmLoading={busy}
				okText={issued ? "Done" : feedId ? "Rotate key" : "Create"}
				okButtonProps={{ disabled: !issued && !feedId && !name.trim() }}
				cancelButtonProps={{ disabled: busy, hidden: !!issued }}
			>
				{issued ? (
					<Space direction="vertical" className={credentials}>
						{issued.secretUrl
							? "Copy this secret URL now. No authorization header is needed."
							: "Copy the endpoint and authorization header now."}
						The key won’t be shown again.
						<Typography.Text
							copyable
						>{`${window.location.origin}/api/webhooks/${issued.id}${issued.secretUrl ? `/${issued.key}` : ""}`}</Typography.Text>
						{!issued.secretUrl && <Typography.Text copyable>{`Authorization: Bearer ${issued.key}`}</Typography.Text>}
						<span>
							POST an Adaptive Card or JSON like <code>{'{"title":"Build","text":"Passed"}'}</code> with Content-Type:
							application/json.
						</span>
					</Space>
				) : (
					<>
						{feedId ? (
							<p>The current key will stop working immediately. Update your sender after rotating.</p>
						) : (
							<>
								<p>Receive JSON messages and read-only Adaptive Cards as unread articles.</p>
								<Input
									aria-label="Webhook name"
									placeholder="Webhook name"
									maxLength={200}
									value={name}
									disabled={busy}
									onChange={(e) => setName(e.target.value)}
									onPressEnter={submit}
								/>
							</>
						)}
						<p>Authentication</p>
						<Radio.Group
							aria-label="Authentication"
							value={mode}
							disabled={busy}
							onChange={(e) => setMode(e.target.value)}
						>
							<Space direction="vertical">
								{feedId && <Radio value="keep">Keep current method</Radio>}
								<Radio value="url">Secret URL — no custom header needed</Radio>
								<Radio value="header">Authorization header — keeps the key out of URLs</Radio>
							</Space>
						</Radio.Group>
						{mode === "url" && <p>Anyone with this URL can publish. Keep it out of proxy and sender logs.</p>}
					</>
				)}
				{failed && <p role="alert">Could not get a webhook key. Check your feeds before retrying.</p>}
			</Modal>
		</>
	)
}
