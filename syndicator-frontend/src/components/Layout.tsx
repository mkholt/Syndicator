import React from "react"
import { Outlet } from "react-router-dom"
import { useIsAuthenticated } from "@azure/msal-react"
import { Navigation, SignInButton } from "components"
import { Layout as AntLayout, theme } from "antd"

const { Content, Sider } = AntLayout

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
			<Content style={{ margin: "24px 16px 0" }}>
				<div style={{ padding: "1em", minHeight: 360, background: colorBgContainer }}>
					<Outlet />
				</div>
			</Content>
		</AntLayout>
	)
}