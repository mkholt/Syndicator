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

		if (!onResult) {
			const [ok, statusCode, statusText] = await api({
				path,
				token,
				method,
				body
			}, true)

			if (messages.loading) {
				notification.destroy(loadingKey)
			}

			if (ok) {
				notification.success(messages.success)
	
				return true
			} else {
				notification.error(messages.error)
				console.error("Status:", statusCode, statusText)
				return false
			}
		}
		else {
			const res = onResult(await api({ path, token, method, body }))

			if (messages.loading) {
				notification.destroy(loadingKey)
			}

			if (!res) {
				notification.success(messages.success)
				return true
			} else {
				notification.error(messages.error + ": " + res)
				return false
			}
		}
	}, [notification, token])

	return [cb, contextHolder, notification]
}