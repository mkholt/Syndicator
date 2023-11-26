import React from "react"
import { Layout, theme } from "antd"
import { PageHeader } from "./PageHeader"

const { Header, Content } = Layout

export type PageLayoutProps = {
	header?: React.ReactNode
	children: React.ReactNode
}

export const PageLayout = ({ header, children }: PageLayoutProps) => {
	const { token: { colorBgContainer } } = theme.useToken()

	return (
		<Layout>
			<Header style={{ padding: 0, background: colorBgContainer }}>
				{header ?? <PageHeader />}
			</Header>
			<Content>
				<div style={{ padding: "1em", minHeight: 360, background: colorBgContainer, height: "100vh" }}>
					{children}
				</div>
			</Content>
		</Layout>
	)
}