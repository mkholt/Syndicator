import React from "react"
import { GlobalToken, Space, theme, Typography } from "antd"
import { TextProps } from "antd/es/typography/Text"

export type BaseIconProps = {
	onRenderIcon: (token: GlobalToken) => React.ReactNode
}

type MessageIconProps = { message: string, messageType: NonNullable<TextProps["type"]> } & BaseIconProps

export type IconProps = 
	| MessageIconProps
	| BaseIconProps

export const BaseIcon: React.FC<IconProps> = (props) => {
	const { token } = theme.useToken()

	return (
		<>
			<Space>
				{hasMessage(props) ? <Typography.Text type={props.messageType}>{props.message}</Typography.Text> : (<></>)}
				{props.onRenderIcon(token)}
			</Space>
		</>
	)
}

const hasMessage = (props: IconProps): props is MessageIconProps => !!(props as MessageIconProps)?.message