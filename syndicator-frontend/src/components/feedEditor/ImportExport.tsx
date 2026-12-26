import React from "react"
import { Button, Space, Upload, message } from "antd"
import { useMutation, useQueryClient } from "@tanstack/react-query"
import { useFeeds } from "hooks"
import { useApi } from "lib"
import { Entry, exportOpml, parseOpml, maxBytes } from "lib/opml"
import { OpmlPreview } from "./OpmlPreview"

export const ImportExport = ({ onPreview }: { onPreview?: (open: boolean) => void }) => {
	const api = useApi()
	const feeds = useFeeds()
	const client = useQueryClient()
	const [preview, setPreview] = React.useState<ReturnType<typeof parseOpml> & { filename: string }>()
	const [progress, setProgress] = React.useState(0)
	const [notification, holder] = message.useMessage()
	async function read(file: File) {
		try {
			if (file.size > maxBytes) throw Error("Maximum file size is 2 MiB")
			setPreview({ ...parseOpml(await file.text()), filename: file.name })
			onPreview?.(true)
		} catch (error) {
			notification.error(String(error))
		}
		return false as const
	}
	const active = React.useRef<AbortController | null>(null)
	React.useEffect(() => () => active.current?.abort(), [])
	const save = useMutation({
		mutationFn: async (entries: Entry[]) => {
			setProgress(0)
			const controller = new AbortController()
			active.current = controller
			for (let i = 0; !controller.signal.aborted && i < entries.length; i += 4) {
				const batch = await Promise.all(
					entries.slice(i, i + 4).map(async ({ name, url, tags }): Promise<Entry> => {
						const body = { name, url, tags }
						try {
							const { created } = await api<{ created: boolean }>({
								path: "feeds/import",
								method: "POST",
								body,
								signal: controller.signal
							})
							return { ...body, status: created ? "created" : "existing" }
						} catch {
							return { ...body, status: "failed" }
						}
					})
				)
				setProgress(Math.floor((100 * (i + batch.length)) / entries.length))
				setPreview((old) => old && { ...old, entries: old.entries.map((e) => batch.find((b) => b.url === e.url) ?? e) })
			}
		},
		onSettled: () => client.invalidateQueries()
	})
	function download() {
		const link = document.createElement("a")
		link.download = "subscriptions.opml"
		link.href = URL.createObjectURL(new Blob([exportOpml(feeds.data!)], { type: "text/xml;charset=utf-8" }))
		link.click()
		setTimeout(() => URL.revokeObjectURL(link.href), 1000)
	}
	return (
		<Space wrap>
			{holder}
			<Upload beforeUpload={read} accept=".xml,.opml" showUploadList={false}>
				<Button>{onPreview ? "Import OPML" : "Import feeds"}</Button>
			</Upload>
			{!onPreview && (
				<Button disabled={!feeds.data} onClick={download}>
					Export feeds
				</Button>
			)}
			<small>Subscriptions only, not articles or reading history.</small>
			{preview && (
				<OpmlPreview
					{...preview}
					saving={save.isPending}
					progress={progress}
					onImport={save.mutate}
					onClose={() => {
						setPreview(undefined)
						onPreview?.(false)
					}}
				/>
			)}
		</Space>
	)
}
