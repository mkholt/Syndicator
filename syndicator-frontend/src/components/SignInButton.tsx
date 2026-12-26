import React from "react"
import { SessionContext, type Provider, type ProviderProps } from "lib/auth"
import { Flex, Input } from "antd"
import { Google } from "auth/Google"
import { Microsoft } from "auth/Microsoft"

const adapters = new Map<string, React.ComponentType<ProviderProps>>([
	["Google", Google],
	["Microsoft", Microsoft]
])

function ProviderButton({ provider, code }: { provider: Provider; code: React.RefObject<string> }) {
	const { csrf, userId } = React.useContext(SessionContext)
	const [nonce, setNonce] = React.useState("")
	const [failed, setFailed] = React.useState(false)
	const fail = React.useCallback(() => setFailed(true), [])
	const Adapter = adapters.get(provider.id)
	const post = React.useCallback(
		async (action: string, body?: object) => {
			const response = await fetch(`/api/auth/${action}/${encodeURIComponent(provider.id)}`, {
				method: "POST",
				headers: { "X-CSRF": csrf, "Content-Type": "application/json" },
				body: JSON.stringify(body)
			})
			if (!response.ok) throw Error("Sign-in failed")
			return response.json()
		},
		[csrf, provider.id]
	)
	React.useEffect(() => {
		let active = true
		post("challenge")
			.then((result) => {
				if (active) setNonce(result.nonce)
			})
			.catch(() => {
				if (active) fail()
			})
		return () => {
			active = false
		}
	}, [post, fail])
	const complete = React.useCallback<ProviderProps["complete"]>(
		(credentials) => {
			post(userId ? "link" : "login", { credentials, nonce, code: code.current })
				.then(({ error }) => location.replace(error ? `/?auth=${encodeURIComponent(error)}` : "/"))
				.catch(fail)
		},
		[post, userId, nonce, code, fail]
	)
	if (failed || !Adapter)
		return (
			<span role="alert">
				{provider.id} unavailable. <button onClick={() => location.reload()}>Reload to retry</button>
			</span>
		)
	return nonce ? (
		<Adapter settings={provider.settings} nonce={nonce} link={!!userId} complete={complete} fail={fail} />
	) : (
		<span>Preparing {provider.id}…</span>
	)
}

export const SignInButton = () => {
	const { providers, userId } = React.useContext(SessionContext)
	const code = React.useRef("")
	if (!providers.length) return <p>Sign in is unavailable. No providers configured.</p>
	return (
		<Flex vertical gap="small">
			{!userId && (
				<Input
					type="password"
					autoComplete="off"
					aria-label="Invitation or setup code"
					onChange={(e) => {
						code.current = e.target.value
					}}
					placeholder="Invitation or setup code (optional)"
				/>
			)}
			{providers.map((provider) => (
				<ProviderButton key={provider.id} provider={provider} code={code} />
			))}
		</Flex>
	)
}
