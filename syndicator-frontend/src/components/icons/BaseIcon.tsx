import React from "react"
import { GlobalToken, Space, theme, Tooltip, Typography } from "antd"
import { TextProps } from "antd/es/typography/Text"

export type BaseIconProps = {
	onRenderIcon: (token: GlobalToken) => React.ReactNode
}

type MessageIconProps = {
	message: string
	messageType: NonNullable<TextProps["type"]>
	tooltip?: boolean
} & BaseIconProps

export type IconProps = (MessageIconProps & BaseIconProps) | BaseIconProps

const { Text } = Typography

export const BaseIcon = ({ onRenderIcon, ...props }: IconProps) => {
	const { token } = theme.useToken()

	const icon = onRenderIcon(token)

	const [message, tooltip] = translate(props, icon)

	return (
		<>
			<Space>
				{message}
				{tooltip ?? icon}
			</Space>
		</>
	)
}

const hasMessage = (props: unknown): props is MessageIconProps => !!(props as MessageIconProps)?.message

const translate = (props: unknown, icon: React.ReactNode) => {
	if (!hasMessage(props)) return [undefined, undefined]

	return props.tooltip
		? [
				undefined,
				<Tooltip key="icon-tooltip" title={props.message}>
					{icon}
				</Tooltip>
			]
		: [
				<Text key="icon-message" type={props.messageType}>
					{props.message}
				</Text>,
				undefined
			]
}
