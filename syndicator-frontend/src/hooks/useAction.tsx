import { useMutation } from "@tanstack/react-query"
import { message } from "antd"
import { BodyType, HttpMethod, useApi } from "lib"
import type { MessageInstance } from "antd/es/message/interface"

export type ActionProps = {
	path: string
	method: HttpMethod
	body?: BodyType
	onResult?: (result: unknown) => string | undefined
	messages: {
		success: string
		error: string
		loading?: string
	}
}

export type ContextHolder = ReturnType<typeof message.useMessage>[1]

export const useAction = (): [(props: ActionProps) => Promise<boolean>, ContextHolder, MessageInstance] => {
	const api = useApi()
	const [notification, contextHolder] = message.useMessage()

	const { mutateAsync: cb } = useMutation({
		mutationFn: async ({ path, method, body, messages, onResult }: ActionProps) => {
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
				const request = { path, method, body }
				if (onResult) {
					const error = onResult(await api(request))
					if (error !== undefined) {
						notification.error(`${messages.error}: ${error}`)
						return false
					}
				} else {
					await api(request)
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
		}
	})

	return [cb, contextHolder, notification]
}
