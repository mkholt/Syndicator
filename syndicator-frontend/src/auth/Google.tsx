import React from "react"
import type { ProviderProps } from "lib/auth"

type GoogleIdentity = {
	initialize(options: { client_id: string; nonce: string; callback: (response: { credential: string }) => void }): void
	renderButton(element: HTMLElement, options: { type: "standard"; size: "large" }): void
}

let sdk: Promise<GoogleIdentity> | undefined
function loadGoogle() {
	return (sdk ??= new Promise<GoogleIdentity>((resolve, reject) => {
		const script = document.createElement("script")
		script.src = "https://accounts.google.com/gsi/client"
		script.onload = () => {
			const { google } = window as Window & { google?: { accounts: { id: GoogleIdentity } } }
			if (google) resolve(google.accounts.id)
			else reject()
		}
		script.onerror = reject
		document.head.append(script)
	}))
}

export function Google({ settings, nonce, link, complete, fail }: ProviderProps) {
	const container = React.useRef<HTMLDivElement>(null)
	React.useEffect(() => {
		let active = true
		const button = container.current!
		loadGoogle()
			.then((gis) => {
				if (!active) return
				gis.initialize({
					client_id: settings.clientId,
					nonce,
					callback: ({ credential }) => {
						if (active) complete({ idToken: credential })
					}
				})
				gis.renderButton(button, { type: "standard", size: "large" })
			})
			.catch(() => {
				if (active) fail()
			})
		return () => {
			active = false
			button.replaceChildren()
		}
	}, [settings, nonce, complete, fail])
	return (
		<>
			{link && <span>Link Google account:</span>}
			<div ref={container} />
		</>
	)
}
