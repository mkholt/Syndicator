import { useMsal } from '@azure/msal-react'
import { getToken } from './auth'

export type HttpMethod = 'GET' | 'POST' | 'PATCH' | 'DELETE' | 'PUT'
export type BodyType = object
interface RequestOptions {
	path: string
	method?: HttpMethod
	body?: BodyType
	blob?: boolean
	signal?: AbortSignal
}

// Bind requests to the same account as the owning QueryClient. Resolve the token
// at request time so long reading sessions can use MSAL's silent renewal.
export function useApi() {
	const {instance, accounts} = useMsal()
	const account = instance.getActiveAccount() ?? accounts[0]
	return async function request<T>({path, method, body, blob, signal}: RequestOptions): Promise<T> {
		const token = account && await getToken(instance, account)
		if (!token) throw Error('Sign in to continue')
		const response = await fetch(`/api/${path}`, {
			method, signal, body: JSON.stringify(body),
			headers: {Authorization: `Bearer ${token}`, 'Content-Type': 'application/json'}
		})
		if (!response.ok) throw Error(`Request failed (${response.status})`)
		if (response.status === 204) return undefined as T
		return (blob ? await response.blob() : await response.json()) as T
	}
}
