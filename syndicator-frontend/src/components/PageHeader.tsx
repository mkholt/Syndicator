import { Flex, Space, Typography } from "antd"
import React from "react"

export type PageHeaderProps = {
	icon?: React.ReactNode
	children?: React.ReactNode
	extras?: React.ReactNode
}

const { Title } = Typography

export const PageHeader = ({ icon, children, extras }: PageHeaderProps) => (
	<Flex wrap gap="middle" align="center" justify="space-between" style={{ padding: "1em" }}>
		<Typography>
			<Flex align="end" gap="small">
				{children && typeof children !== "string" ? (
					<Space wrap>
						{icon}
						{children}
					</Space>
				) : (
					<Title level={3} style={{ margin: 0 }}>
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
