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
			<Header style={{ height: "auto", lineHeight: "normal", padding: 0, background: colorBgContainer }}>
				{header ?? <PageHeader />}
			</Header>
			<Content style={{overflow: "auto"}}>
				<div style={{ padding: "1em", background: colorBgContainer, height: "100%", display:"flex", flexDirection:"column" }}>
					{children}
				</div>
			</Content>
		</Layout>
	)
}