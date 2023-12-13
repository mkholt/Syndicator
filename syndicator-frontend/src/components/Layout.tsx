import React from "react"
import { Outlet } from "react-router-dom"
import { useIsAuthenticated } from "@azure/msal-react"
import { Navigation, SignInPage } from "components"
import { Layout as AntLayout, Space, Spin } from "antd"
import { useIsFetching } from "@tanstack/react-query"
import LogoUrl from "assets/logo.svg"

const { Sider } = AntLayout

export const Layout = () => {
	const isAuthenticated = useIsAuthenticated()
	const isFetching = useIsFetching()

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
				<div style={{ padding: 8, textAlign: "center" }}>
					<Space direction="vertical" align="center">
						<img src={LogoUrl} alt="Syndicator" style={{ width: "80%" }} />
						{isFetching
							? <Spin size="small" />
							: null
						}
					</Space>
				</div>
				<Navigation />
			</Sider>
			<Outlet />
		</AntLayout>
	)
}