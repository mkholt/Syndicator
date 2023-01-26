import { useEffect, useState } from "react"
import { useMsal } from "@azure/msal-react"
import { loginRequest } from "../auth"

const useToken = (): [string?, string?] => {
	const { instance, accounts } = useMsal()
	const [ accessToken, setAccessToken ] = useState<string>()

	useEffect(() => {
		const request = {
			...loginRequest,
			account: accounts[0]
		}

		// Silently acquires an access token which is then attached to a request for Microsoft Graph data
		instance.acquireTokenSilent(request).then((response) => {
			setAccessToken(response.accessToken)
		}).catch(() => {
			instance.acquireTokenRedirect(request).then(() => {
				setAccessToken(undefined)
			})
		})
	})

	return [accessToken, accounts[0]?.name]
}

export default useToken