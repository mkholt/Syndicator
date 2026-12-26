import { group } from "./KeyboardShortcuts.module.css"
import React from "react"
import { Modal, Typography } from "antd"

const groups = {
	Navigation: [
		["Next article", "J", "→"],
		["Previous article", "K", "←"],
		["Refresh results", "R"]
	],
	"Article actions": [
		["Throw · Mark read and move to next", "T"],
		["Mark read and move to previous", "Shift + T"],
		["Toggle read status", "M"],
		["Star or unstar", "S"],
		["Open original in a new tab", "V"]
	],
	Help: [
		["Show keyboard shortcuts", "?"],
		["Close this window", "Esc"]
	]
}

export function KeyboardShortcuts({ open, onClose }: { open: boolean; onClose: () => void }) {
	return (
		<Modal title="Keyboard shortcuts" open={open} onCancel={onClose} footer={null} centered>
			{Object.entries(groups).map(([title, bindings]) => (
				<section className={group} key={title}>
					<Typography.Text type="secondary" strong>
						{title}
					</Typography.Text>
					<dl>
						{bindings.map(([label, key, alternative]) => (
							<div key={label}>
								<dt>{label}</dt>
								<dd>
									<Typography.Text keyboard>{key}</Typography.Text>
									{alternative && (
										<>
											<Typography.Text type="secondary">or</Typography.Text>
											<Typography.Text keyboard>{alternative}</Typography.Text>
										</>
									)}
								</dd>
							</div>
						))}
					</dl>
				</section>
			))}
		</Modal>
	)
}
