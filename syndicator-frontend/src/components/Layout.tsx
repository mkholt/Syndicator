import React from "react"
import { Outlet } from "react-router-dom"
import { useIsAuthenticated } from "@azure/msal-react"
import { Navigation, PageHeader, SignInButton } from "components"
import { Layout as AntLayout, theme } from "antd"

const { Content, Sider, Header } = AntLayout

export const Layout = () => {
	const isAuthenticated = useIsAuthenticated()

	const {
		token: { colorBgContainer, colorTextHeading, colorBgElevated },
	} = theme.useToken()

	if (!isAuthenticated) {
		return (<SignInButton />)
	}

	return (
		<AntLayout>
			<Sider
				breakpoint="lg"
				collapsible
				collapsedWidth="30"
				theme="light"
				style={{ height: "100vh" }}>
				<div style={{ padding: 8, background: colorBgElevated, color: colorTextHeading, fontSize: "1.5em", fontWeight: "bold", textAlign: "center" }}>
					Syndicator
				</div>
				<Navigation />
			</Sider>
			<AntLayout>
				<Header style={{ padding: 0, background: colorBgContainer }}>
					<PageHeader />
				</Header>
				<Content>
					<div style={{ padding: "1em", minHeight: 360, background: colorBgContainer, height: "100vh" }}>
						<Outlet />
					</div>
				</Content>
			</AntLayout>
		</AntLayout>
	)
}