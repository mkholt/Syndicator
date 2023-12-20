import React from "react"
import { CloseCircleTwoTone } from "@ant-design/icons"
import { BaseIcon } from "./BaseIcon"
import { GlobalToken } from "antd"

export type ErrorProps = {
	message: string|null
	tooltip?: boolean
}

export const Error = ({ message, tooltip }: ErrorProps) => {
	const onRenderIcon = (t: GlobalToken) => <CloseCircleTwoTone twoToneColor={t.colorError} />

	const messageProps = message
		? { message, messageType: "danger", tooltip }
		: {}

	return <BaseIcon {...messageProps} onRenderIcon={onRenderIcon} />
}