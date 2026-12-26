import { welcome } from "./PageLayout.module.css"
import React from "react"
import { Button, Space } from "antd"
import { NewFeedForm } from "./feedEditor/NewFeedForm"
import { ImportExport } from "./feedEditor/ImportExport"

export default function Welcome({ onPreview }: { onPreview: (open: boolean) => void }) {
	const [adding, setAdding] = React.useState(false)
	return (
		<section className={welcome}>
			<h2>Welcome to Syndicator</h2>
			<p>Add your first RSS, Atom, or JSON Feed subscription, or bring your subscriptions from another reader.</p>
			<Space wrap>
				<Button type="primary" onClick={() => setAdding(true)}>
					Add feed
				</Button>
				<ImportExport onPreview={onPreview} />
			</Space>
			<NewFeedForm open={adding} onClose={() => setAdding(false)} />
		</section>
	)
}
