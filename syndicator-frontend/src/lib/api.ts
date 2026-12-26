import { useContext } from "react"
import { SessionContext } from "./auth"

export type HttpMethod = "GET" | "POST" | "PATCH" | "DELETE" | "PUT"
export type BodyType = object
interface RequestOptions {
	path: string
	method?: HttpMethod
	body?: BodyType
	blob?: boolean
	signal?: AbortSignal
}

export function useApi() {
	const { csrf, userId } = useContext(SessionContext)
	return async function request<T>({ path, method, body, blob, signal }: RequestOptions): Promise<T> {
		const response = await fetch(`/api/${path}`, {
			method,
			signal,
			body: JSON.stringify(body),
			headers: { "X-CSRF": csrf, "X-Reader": userId ?? "", "Content-Type": "application/json" }
		})
		if (response.status === 401) window.location.reload()
		if (!response.ok) throw Error(`Request failed (${response.status})`)
		if (response.status === 204) return undefined as T
		return (blob ? await response.blob() : await response.json()) as T
	}
}
