import React from "react"
import { CloseCircleTwoTone } from "@ant-design/icons"
import { BaseIcon } from "./BaseIcon"
import { GlobalToken } from "antd"

export type ErrorProps = {
	message?: string
}

export const Error: React.FC<ErrorProps> = ({ message }) => {
	const onRenderIcon = (t: GlobalToken) => <CloseCircleTwoTone twoToneColor={t.colorError} />

	return message
		? <BaseIcon message={message} messageType="danger" onRenderIcon={onRenderIcon} />
		: <BaseIcon onRenderIcon={onRenderIcon} />
}