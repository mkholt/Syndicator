import { DependencyList } from "react"
import { useEffect, useState } from "react"
import { useToken } from "."

export const useApi = <TResult>(path: string, deps: DependencyList) => {
	const [ response, setResponse ] = useState<TResult>()
	const [ token ] = useToken()

	useEffect(() => {
		if (!token) return;

		(async () => {
			const response = await fetch(`/api/${path}`, {
				method: "GET",
				headers: {
					Authorization: `Bearer ${token}`,
					"Content-Type": "application/json"
				}
			})

			setResponse(await response.json() as TResult)
		})()
	}, [...deps, token])

	return response
}