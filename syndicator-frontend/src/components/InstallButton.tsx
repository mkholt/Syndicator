import React, { useSyncExternalStore } from "react"
import { Button } from "antd"
import { DownloadOutlined } from "@ant-design/icons"

type InstallPrompt = Event & { prompt(): Promise<unknown> }
let pending: InstallPrompt | undefined
const listeners = new Set<() => void>()

function subscribe(listener: () => void) {
	listeners.add(listener)
	return () => listeners.delete(listener)
}

function setPrompt(event?: InstallPrompt) {
	pending = event
	listeners.forEach((listener) => listener())
}

// The browser can offer installation before the session loads or Settings opens.
window.addEventListener("beforeinstallprompt", (event) => {
	event.preventDefault()
	setPrompt(event as InstallPrompt)
})
window.addEventListener("appinstalled", () => setPrompt())

export function InstallButton() {
	const offer = useSyncExternalStore(
		subscribe,
		() => pending,
		() => undefined
	)
	if (!offer) return null

	function install() {
		if (!offer || offer !== pending) return
		setPrompt() // Each prompt can only be used once, even if dismissed.
		offer.prompt().catch((error) => console.warn("Installation unavailable", error))
	}

	return (
		<Button type="link" icon={<DownloadOutlined />} onClick={install}>
			Install Syndicator
		</Button>
	)
}
