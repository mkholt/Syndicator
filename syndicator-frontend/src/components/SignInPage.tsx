import { InstallButton } from "./InstallButton"
import { signIn, panel } from "./SignInPage.module.css"
import React from "react"
import { SignInButton } from "components"
import { Flex, Typography } from "antd"
import logo from "assets/logo.svg"

export const SignInPage = () => {
	return (
		<Flex justify="center" align="center" className={signIn}>
			<Flex align="center" justify="center" vertical className={panel}>
				<img src={logo} alt="Syndicator logo" />
				<Typography>
					<Typography.Title>Syndicator</Typography.Title>
				</Typography>
				<SignInButton />
				<InstallButton />
			</Flex>
		</Flex>
	)
}
