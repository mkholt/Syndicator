import { useHeaderMenu } from "hooks"
import { bar, mobileHeader, identity, headerName } from "./PageLayout.module.css"
import { Flex, Space, Typography } from "antd"
import React from "react"

export type PageHeaderProps = {
	icon?: React.ReactNode
	children?: React.ReactNode
	extras?: React.ReactNode
}

const { Title } = Typography

export const PageHeader = ({ icon, children, extras }: PageHeaderProps) => {
	const menu = useHeaderMenu()
	if (menu) {
		return (
			<div className={mobileHeader}>
				{menu}
				<div className={identity}>
					{children != null && typeof children !== "string" ? (
						children
					) : (
						<Title level={3}>
							{icon}
							<span className={headerName} title={children ?? undefined}>
								{children ?? "Syndicator"}
							</span>
						</Title>
					)}
				</div>
				{extras}
			</div>
		)
	}
	return (
		<Flex wrap gap="middle" align="center" justify="space-between" className={bar}>
			<Typography>
				<Flex align="end" gap="small">
					{children != null && typeof children !== "string" ? (
						<Space wrap>
							{icon}
							{children}
						</Space>
					) : (
						<Title level={3}>
							<Space wrap>
								{icon}
								{children ?? "Syndicator"}
							</Space>
						</Title>
					)}
				</Flex>
			</Typography>
			{Array.isArray(extras) ? <Space wrap>{[...extras]}</Space> : extras}
		</Flex>
	)
}
