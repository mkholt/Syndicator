import React from "react"
import { useMsal } from "@azure/msal-react"
import { loginRequest } from "lib/auth"
import { Button } from "antd"

export const SignInButton = () => {
	const { instance } = useMsal()

	const handleLogin = React.useCallback(async () => {
		try {
			await instance.loginPopup(loginRequest)
		} catch (e) {
			console.error(e)
		}
	}, [instance])

	return (
		<Button size="large" onClick={() => handleLogin()}>Sign in</Button>
	)
}
