import { WarningTwoTone } from "@ant-design/icons"
import { GlobalToken } from "antd"
import React from "react"
import { BaseIcon } from "./BaseIcon"

export type WarningProps = {
	message?: string
	tooltip?: boolean
}

export const Warning: React.FC<WarningProps> = ({ message, tooltip }) => {
	const onRenderIcon = (t: GlobalToken) => <WarningTwoTone twoToneColor={t.colorWarning} />

	const messageProps = message
		? { message, messageType: "warning", tooltip }
		: {}

	return <BaseIcon {...messageProps} onRenderIcon={onRenderIcon} />
}