import React from "react"
import { SettingOutlined } from "@ant-design/icons"
import { Button } from "antd"
import { useLocation, useNavigate } from "react-router-dom"
import { PageHeader, PageLayout } from "components"
import { Settings } from "components/Settings"

export function SettingsPage() {
	const navigate = useNavigate()
	const { state } = useLocation()
	function done() {
		if (state?.fromSidebar) navigate(-1)
		else navigate("/unread", { replace: true })
	}
	return (
		<PageLayout
			header={
				<PageHeader
					icon={<SettingOutlined />}
					extras={
						<Button type="primary" onClick={done}>
							Done
						</Button>
					}
				>
					Settings
				</PageHeader>
			}
		>
			<Settings />
		</PageLayout>
	)
}
