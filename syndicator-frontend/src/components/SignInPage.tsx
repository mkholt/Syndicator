import React from "react"
import { SignInButton } from "components"
import { Flex, Typography } from "antd"
import logo from "assets/logo.svg"

export const SignInPage = () => {
	return (
		<Flex justify="center" align="center" style={{ position: "absolute", height: "100%", width: "100%" }}>
			<Flex align="center" justify="center" vertical>
				<img src={logo} alt="Syndicator logo" />
				<Typography>
					<Typography.Title>Syndicator</Typography.Title>
				</Typography>
				<SignInButton />
			</Flex>
		</Flex>
	)
}
