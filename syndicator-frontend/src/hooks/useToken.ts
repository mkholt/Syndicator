import { useEffect, useState } from "react"
import { useMsal } from "@azure/msal-react"
import { getToken } from "lib"

export const useToken = (): [string?, string?] => {
	const { instance, accounts } = useMsal()
	const [ accessToken, setAccessToken ] = useState<string>()

	useEffect(() => {
		(async () => {
			if (!accounts.length) return
			const token = await getToken(instance, accounts)
			setAccessToken(token)
		})()
	}, [instance, accounts])

	return [accessToken, accounts[0]?.name]
}