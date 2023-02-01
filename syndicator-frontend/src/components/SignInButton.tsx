import React from "react"
import { useMsal } from "@azure/msal-react"
import { loginRequest } from "lib/auth"
import { Button } from "antd"

export const SignInButton = () => {
	const { instance } = useMsal()

	const handleLogin = () => {
		instance.loginRedirect(loginRequest).catch(e => {
			console.log(e)
		})
	}
	return (
		<Button onClick={() => handleLogin()}>Sign in</Button>
	)
}