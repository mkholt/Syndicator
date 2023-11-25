export type HttpMethod = "GET" | "POST" | "PATCH" | "DELETE" | "PUT"
export type BodyType = typeof import("../models")

export interface ApiOpts {
	path: string
	token: string
	method?: HttpMethod
}

export interface ApiWithBodyOpts extends ApiOpts {
	method: HttpMethod
	body: BodyType
}

export async function api(opts: ApiOpts|ApiWithBodyOpts, noResponse: true): Promise<[boolean, number, string]>;
export async function api<TResult>(opts: ApiOpts|ApiWithBodyOpts, noResponse: false): Promise<TResult>;
export async function api<TResult>(opts: ApiOpts|ApiWithBodyOpts): Promise<TResult>;
export async function api<TResult>(opts: ApiOpts|ApiWithBodyOpts, noResponse?: boolean): Promise<TResult|[boolean, number, string]> {
	const response = await apiRaw(opts)

	if (noResponse) {
		return [response.ok, response.status, response.statusText]
	}

	return await response.json() as TResult
}

const hasBody = (opts: ApiOpts|ApiWithBodyOpts): opts is ApiWithBodyOpts => !!(opts as ApiWithBodyOpts)?.body

export async function apiRaw(opts: ApiOpts): Promise<Response>;
export async function apiRaw(opts: ApiWithBodyOpts): Promise<Response>;
export async function apiRaw(opts: ApiOpts|ApiWithBodyOpts): Promise<Response> {
	if (!opts.path) return new Response(undefined, { status: 400, statusText: "Bad Request" })

	const [method, body] = hasBody(opts)
		? [opts.method, JSON.stringify(opts.body)]
		: [opts.method ?? "GET", undefined]

	return await fetch(`/api/${opts.path}`, {
		method,
		body,
		headers: {
			Authorization: `Bearer ${opts.token}`,
			"Content-Type": "application/json"
		}
	})
}
