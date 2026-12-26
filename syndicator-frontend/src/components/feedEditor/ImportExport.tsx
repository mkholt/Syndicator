import React from "react"
import { ImportOutlined, ExportOutlined } from "@ant-design/icons"
import { Button, message, Space, Upload } from "antd"
import { RcFile } from "antd/es/upload"

export const ImportExport = () => {
	const [ notification, contextHolder ] = message.useMessage()

	const onBeforeUpload = React.useCallback((file: RcFile) => {
		if (file.type !== "text/xml") {
			notification.error(`${file.name} is not an XML or OPML file`)
			return false
		}

		notification.loading("Processing file...")

		const reader = new FileReader()
		reader.readAsText(file)
		reader.onload = () => {
			const doc = new DOMParser().parseFromString(String(reader.result), "application/xml")
			notification.destroy()
			notification.info(`Found ${doc.querySelectorAll("outline[xmlUrl]").length} feeds`)
		}

		return false
	}, [])

	const onExportClick = React.useCallback(() => {
		notification.loading("Generating file...")

		notification.destroy()
	}, [])

	return (
		<Space>
			{contextHolder}
			<Upload beforeUpload={onBeforeUpload} accept={".xml,.opml"} maxCount={1} showUploadList={false}>
				<Button icon={<ImportOutlined />}>Import feeds</Button>
			</Upload>
			<Button icon={<ExportOutlined />} onClick={onExportClick}>Export feeds</Button>
		</Space>
	)
}