import React from "react"
import { CheckCircleTwoTone } from "@ant-design/icons"
import { GlobalToken } from "antd"
import { BaseIcon } from "./BaseIcon"

export type SuccessProps = {
	message?: string
}

export const Success: React.FC<SuccessProps> = ({ message }) => {
	const onRenderIcon = (t: GlobalToken) => <CheckCircleTwoTone twoToneColor={t.colorSuccess} />

	return message
		? <BaseIcon message={message} messageType="success" onRenderIcon={onRenderIcon} />
		: <BaseIcon onRenderIcon={onRenderIcon} />
}