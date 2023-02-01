import { useEffect, useState } from "react"
import { useMsal } from "@azure/msal-react"
import { getToken } from "lib"

export const useToken = (): [string?, string?] => {
	const { instance, accounts } = useMsal()
	const [ accessToken, setAccessToken ] = useState<string>()

	useEffect(() => {
		(async () => {
			const token = await getToken(instance, accounts)
			setAccessToken(token)
		})()
	})

	return [accessToken, accounts[0]?.name]
}