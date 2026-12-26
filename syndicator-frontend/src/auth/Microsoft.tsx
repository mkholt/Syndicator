import React from "react"
import { Button } from "antd"
import type { ProviderProps } from "lib/auth"
import type { PublicClientApplication } from "@azure/msal-browser"

export function Microsoft({ settings, nonce, link, complete, fail }: ProviderProps) {
	const [client, setClient] = React.useState<PublicClientApplication>()
	const [busy, setBusy] = React.useState(false)
	React.useEffect(() => {
		let active = true
		import("@azure/msal-browser")
			.then(async ({ PublicClientApplication }) => {
				if (!active) return
				const app = new PublicClientApplication({
					auth: {
						clientId: settings.clientId,
						authority: `https://login.microsoftonline.com/${settings.tenantId}`,
						redirectUri: `${location.origin}/microsoft.html`
					},
					cache: { cacheLocation: "memoryStorage" }
				})
				await app.initialize()
				if (active) setClient(app)
			})
			.catch(() => {
				if (active) fail()
			})
		return () => {
			active = false
		}
	}, [settings, fail])

	async function signIn() {
		if (!client || busy) return
		setBusy(true)
		try {
			const { idToken, accessToken } = await client.loginPopup({
				scopes: [settings.scope],
				prompt: "select_account",
				nonce
			})
			complete({ idToken, accessToken })
		} catch {
			setBusy(false)
			fail()
		}
	}
	return (
		<Button size="large" disabled={!client} loading={busy} onClick={signIn}>
			{link ? "Link" : "Sign in with"} Microsoft
		</Button>
	)
}
