import { useEffect, useState } from "react"
import useToken from "./useToken"

const useApi = <TResult>(path: string, method?: string) => {
	const [ response, setResponse ] = useState<TResult>()
	const [ token ] = useToken()

	useEffect(() => {
		if (!token) return;

		(async () => {
			const response = await fetch(`api/${path}`, {
				method: method ?? "GET",
				headers: {
					Authorization: `Bearer ${token}`,
					"Content-Type": "application/json"
				}
			})

			setResponse(await response.json() as TResult)
		})()
	}, [token])

	return response
}

export default useApi