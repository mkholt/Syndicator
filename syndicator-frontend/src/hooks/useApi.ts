import { DependencyList } from "react"
import { useEffect, useState } from "react"
import { useToken } from "hooks"
import { ApiOpts, apiRaw } from "lib"

export const useApi = (opts: Omit<ApiOpts, "token">, deps: DependencyList) => {
	const [ response, setResponse ] = useState<Response>()
	const [ token ] = useToken()

	useEffect(() => {
		if (!token) return;

		(async () => setResponse(await apiRaw({ ...opts, token })))()
	}, [...deps, token])

	return response
}