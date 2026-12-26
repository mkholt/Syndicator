import React from 'react'
import { Button, Modal, Space, Upload, message } from 'antd'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { useFeeds } from 'hooks'
import { useApi } from 'lib'
import { Entry, exportOpml, parseOpml, maxBytes } from 'lib/opml'

export const ImportExport = ({onPreview}: {onPreview?: (open: boolean) => void}) => {
	const api = useApi()
	const feeds = useFeeds()
	const client = useQueryClient()
	const [preview, setPreview] = React.useState<ReturnType<typeof parseOpml>>()
	const [notification, holder] = message.useMessage()
	async function read(file: File) {
		try {
			if (file.size > maxBytes) throw Error('Maximum file size is 2 MiB')
			setPreview(parseOpml(await file.text()))
			onPreview?.(true)
		} catch (error) { notification.error(String(error)) }
		return false as const
	}
	const active = React.useRef<AbortController | null>(null)
	React.useEffect(() => () => active.current?.abort(), [])
	const save = useMutation({
		mutationFn: async (entries: Entry[]) => {
			const controller = new AbortController()
			active.current = controller
			for (let i = 0; !controller.signal.aborted && i < entries.length; i += 4) {
				const batch = await Promise.all(entries.slice(i, i + 4).map(async ({name, url, tags}): Promise<Entry> => {
					const body = {name, url, tags}
					try {
						const {created} = await api<{created: boolean}>({path: 'feeds/import', method: 'POST', body, signal: controller.signal})
						return {...body, status: created ? 'created' : 'existing'}
					} catch { return {...body, status: 'failed'} }
				}))
				setPreview(old => old && ({...old, entries: old.entries.map(e => batch.find(b => b.url === e.url) ?? e)}))
			}
		},
		onSettled: () => client.invalidateQueries()
	})
	function download() {
		const link = document.createElement('a')
		link.download = 'subscriptions.opml'
		link.href = URL.createObjectURL(new Blob([exportOpml(feeds.data!)], {type: 'text/xml;charset=utf-8'}))
		link.click()
		setTimeout(() => URL.revokeObjectURL(link.href), 1000)
	}
	const pending = preview?.entries.filter(e => e.status === 'ready' || e.status === 'failed') ?? []
	return <Space wrap>
		{holder}
		<Upload beforeUpload={read} accept=".xml,.opml" showUploadList={false}>
			<Button>{onPreview ? 'Import OPML' : 'Import feeds'}</Button>
		</Upload>
		{!onPreview && <Button disabled={!feeds.data} onClick={download}>Export feeds</Button>}
		<small>Subscriptions only, not articles or reading history.</small>
		<Modal title="OPML subscriptions" open={!!preview} confirmLoading={save.isPending}
			okText={pending.some(e => e.status === 'failed') ? 'Retry failures' : 'Confirm import'}
			okButtonProps={{disabled: !pending.length}} onOk={() => save.mutate(pending)}
			cancelButtonProps={{disabled: save.isPending}}
			cancelText={pending.some(e => e.status === 'ready') ? 'Cancel' : 'Close'}
			onCancel={() => {
				if (save.isPending) return
				setPreview(undefined)
				onPreview?.(false)
			}}>
			Folders become tags. Matching URLs merge tags and keep existing names. Downloads run later.
			<div role="status">{['ready','created','existing','failed'].map(s => `${s}: ${preview?.entries.filter(e => e.status === s).length}`).join(' · ')} · skipped: {preview?.skipped.length}</div>
			<ul style={{maxHeight: '50vh', overflow: 'auto', overflowWrap: 'anywhere'}}>
				{preview?.entries.map(e => <li key={e.url}>{e.status}: {e.name} — {e.url} ({e.tags.join(', ')})</li>)}
				{preview?.skipped.map((s,i) => <li key={i}>Skipped: {s}</li>)}
			</ul>
		</Modal>
	</Space>
}
