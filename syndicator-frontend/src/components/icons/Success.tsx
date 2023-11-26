import React from "react"
import { CheckCircleTwoTone } from "@ant-design/icons"
import { GlobalToken } from "antd"
import { BaseIcon } from "./BaseIcon"

export type SuccessProps = {
	message?: string
	tooltip?: boolean
}

export const Success: React.FC<SuccessProps> = ({ message, tooltip }) => {
	const onRenderIcon = (t: GlobalToken) => <CheckCircleTwoTone twoToneColor={t.colorSuccess} />

	const messageProps = message
		? { message, messageType: "success", tooltip }
		: {}

	return <BaseIcon {...messageProps} onRenderIcon={onRenderIcon} />
}