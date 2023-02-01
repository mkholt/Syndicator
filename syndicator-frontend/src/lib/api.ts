export const api = async <TResult>(path: string, token: string) => {
	const response = await apiRaw(path, token, "application/json")
	return await response.json() as TResult
}

export const apiRaw = async (path: string, token: string, contentType?: string) => {
	return await fetch(`/api/${path}`, {
		method: "GET",
		headers: {
			Authorization: `Bearer ${token}`,
			...(contentType ? {
				"Content-Type": "application/json"
			} : {})
		}
	})
}
