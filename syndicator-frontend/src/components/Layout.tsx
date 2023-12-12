import React from "react"
import { Outlet } from "react-router-dom"
import { useIsAuthenticated } from "@azure/msal-react"
import { Navigation, SignInPage } from "components"
import { Layout as AntLayout, Spin, theme } from "antd"
import { useIsFetching } from "@tanstack/react-query"
import LogoUrl from "assets/logo.svg"

const { Sider } = AntLayout

export const Layout = () => {
	const isAuthenticated = useIsAuthenticated()
	const isFetching = useIsFetching()

	const {
		token: { colorTextHeading, colorBgElevated },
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
					<img src={LogoUrl} alt="Syndicator" style={{ width: "80%" }} />
					{isFetching
						? <>{" "}<Spin size="small" /></>
						: null
					}
				</div>
				<Navigation />
			</Sider>
			<Outlet />
		</AntLayout>
	)
}