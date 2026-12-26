import React from "react"
import { SignInButton } from "components"
import { Flex, Typography } from "antd"
import logo from "assets/logo.svg"

export const SignInPage = () => {
	return (
		<Flex justify="center" align="center" style={{ minHeight: "100dvh", padding: 16, boxSizing: "border-box" }}>
			<Flex align="center" justify="center" vertical style={{ maxWidth: "100%" }}>
				<img style={{ width: "min(100%, 42dvh, 320px)" }} src={logo} alt="Syndicator logo" />
				<Typography>
					<Typography.Title>Syndicator</Typography.Title>
				</Typography>
				<SignInButton />
			</Flex>
		</Flex>
	)
}
