import { DependencyList } from "react"
import { useEffect, useState } from "react"
import { useToken } from "hooks"
import { ApiOpts, apiRaw } from "lib"

export const useApi = <TResult>(opts: Omit<ApiOpts, "token">, deps: DependencyList) => {
	const [ response, setResponse ] = useState<TResult>()

	const resp = useApiRaw(opts, deps)

	useEffect(() => {
		if (!resp) {
			setResponse(undefined)
			return
		}

		(async () => setResponse(await resp.json() as TResult))()
	}, [resp])

	return response
}

export const useApiRaw = (opts: Omit<ApiOpts, "token">, deps: DependencyList) => {
	const [ response, setResponse ] = useState<Response>()
	const [ token ] = useToken()

	useEffect(() => {
		if (!token) return;

		(async () => setResponse(await apiRaw({ ...opts, token })))()
	}, [...deps, token])

	return response
}