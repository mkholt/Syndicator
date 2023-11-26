import React from "react"
import { Outlet } from "react-router-dom"
import { useIsAuthenticated } from "@azure/msal-react"
import { Navigation, PageHeader, SignInPage } from "components"
import { Layout as AntLayout, Spin, theme } from "antd"
import { useIsFetching } from "@tanstack/react-query"

const { Content, Sider, Header } = AntLayout

export const Layout = () => {
	const isAuthenticated = useIsAuthenticated()
	const isFetching = useIsFetching()
	const [ header, setHeader ] = React.useState(<PageHeader />)

	const {
		token: { colorBgContainer, colorTextHeading, colorBgElevated },
	} = theme.useToken()

	if (!isAuthenticated) {
		return <SignInPage />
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
					{isFetching
						? <>{" "}<Spin size="small" /></>
						: null
					}
				</div>
				<Navigation />
			</Sider>
			<AntLayout>
				<Header style={{ padding: 0, background: colorBgContainer }}>
					{header}
				</Header>
				<Content>
					<div style={{ padding: "1em", minHeight: 360, background: colorBgContainer, height: "100vh" }}>
						<Outlet context={{ header, setHeader }} />
					</div>
				</Content>
			</AntLayout>
		</AntLayout>
	)
}