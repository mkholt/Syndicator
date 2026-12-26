import React from "react"
import { message } from "antd"
import { useToken } from "hooks"
import { BodyType, HttpMethod, api } from "lib"
import type { MessageInstance } from "antd/es/message/interface"

export type ActionProps = {
	path: string
	method: HttpMethod
	body?: BodyType
	onResult?: (result: unknown) => string|undefined
	messages: {
		success: string
		error: string
		loading?: string
	}
}

export type ContextHolder = ReturnType<typeof message.useMessage>[1]

export const useAction = (): [(props: ActionProps) => Promise<boolean>, ContextHolder, MessageInstance] => {
	const [token] = useToken()
	const [notification, contextHolder] = message.useMessage()

	const cb = React.useCallback(async ({path, method, body, messages, onResult}: ActionProps) => {
		if (!token) {
			notification.error("The authentication token was not set, please refresh and try again")
	
			return false
		}

		const loadingKey = `loading-${path}`

		if (messages.loading) {
			notification.open({
				type: "loading",
				content: messages.loading,
				duration: 0,
				key: loadingKey
			})
		}

		try {
			const request = { path, token, method, body }
			if (onResult) {
				const error = onResult(await api(request))
				if (error !== undefined) {
					notification.error(`${messages.error}: ${error}`)
					return false
				}
			} else {
				const [ok, statusCode, statusText] = await api(request, true)
				if (!ok) throw new Error(`${statusCode} ${statusText}`)
			}
			notification.success(messages.success)
			return true
		} catch (error) {
			console.error(error)
			notification.error(messages.error)
			return false
		} finally {
			if (messages.loading) notification.destroy(loadingKey)
		}
	}, [notification, token])

	return [cb, contextHolder, notification]
}