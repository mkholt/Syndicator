import { DependencyList } from "react"
import { useEffect, useState } from "react"
import { useToken } from "hooks"
import { apiRaw } from "lib"

export const useApi = <TResult>(path: string, deps: DependencyList) => {
	const [ response, setResponse ] = useState<TResult>()

	const resp = useApiRaw(path, deps, "application/json")

	useEffect(() => {
		if (!resp) {
			setResponse(undefined)
			return
		}

		(async () => setResponse(await resp.json() as TResult))()
	}, [resp])

	return response
}

export const useApiRaw = (path: string, deps: DependencyList, contentType?: string) => {
	const [ response, setResponse ] = useState<Response>()
	const [ token ] = useToken()

	useEffect(() => {
		if (!token || !path) return;

		(async () => setResponse(await apiRaw(path, token, contentType)))()
	}, [...deps, token])

	return response
}