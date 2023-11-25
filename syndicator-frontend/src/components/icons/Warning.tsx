import { WarningTwoTone } from "@ant-design/icons"
import { GlobalToken } from "antd"
import React from "react"
import { BaseIcon } from "./BaseIcon"

export type WarningProps = {
	message?: string
}

export const Warning: React.FC<WarningProps> = ({ message }) => {
	const onRenderIcon = (t: GlobalToken) => <WarningTwoTone twoToneColor={t.colorWarning} />

	return message
		? <BaseIcon message={message} messageType="warning" onRenderIcon={onRenderIcon} />
		: <BaseIcon onRenderIcon={onRenderIcon} />
}